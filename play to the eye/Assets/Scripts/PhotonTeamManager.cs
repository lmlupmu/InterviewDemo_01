using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

/// <summary>
/// M2 真实联机核心：用 Photon PUN 2 管理房间创建 / 加入 / 退出 / 切关卡。
/// M3 合作玩法：共享世界、同时操作、物理同步。
/// 
/// 玩法规则：
///   - 两边看到完全相同的物理世界（房主权威物理 + BallSync 同步给所有人）
///   - 谁都能拉弓发射，没有轮流限制
///   - 玩家2 发射 → PunRPC 告诉房主施加力 → 房主物理模拟 → BallSync 同步位置
///   - 胜利/失败两边同时检测（静态防重复 flag）
/// </summary>
public class PhotonTeamManager : MonoBehaviourPunCallbacks
{
    public static PhotonTeamManager Instance { get; private set; }

    const int MaxPlayersPerRoom = 2;

    string _pendingJoinCode;
    string _pendingCreateRoomName;
    bool _hasStartedGame;
    string _lastRoomName; // ✅ 本机最后所在房间名：断线重连后自动加回（重赛等待）
    bool _intentionalDisconnect; // 主动退出标记 → OnDisconnected 不自动重连
    bool _isReconnecting;        // 防止重连协程重复启动

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreateManager()
    {
        if (Instance == null)
        {
            var go = new GameObject("PhotonTeamManager_Auto");
            go.AddComponent<PhotonTeamManager>();
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        PhotonNetwork.AutomaticallySyncScene = true;
        PhotonNetwork.NickName = $"玩家_{Random.Range(1000, 9999)}";

        // ✅ 修复失焦断线（TimeoutDisconnect / AppOutOfFocus）：
        // 双开测试时焦点切到另一个窗口（如 exe），Unity 被后台化，
        // 默认会节流 + 停止 PUN 心跳 → 连接握手超时断线。
        Application.runInBackground = true;           // 允许后台继续运行
        PhotonNetwork.KeepAliveInBackground = 60000;  // 失焦后保持心跳 60 秒（毫秒）

        // ✅ 固定连接亚洲区域：默认 Best Region 要 ping 一圈区域才选定，
        // 失焦节流时探测慢 → ConnectingToNameServer 阶段握手超时。
        // 固定后直接连目标区，握手窗口最短。
        PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = "asia";

        // ✅ UDP → TCP：ns.photonengine.io:5058 的 UDP 高端口在国内网络
        // 丢包率高（SCS 握手超时 TimeoutDisconnect / SocketError:0），
        // TCP (4533) 在国内通常稳定得多。
        PhotonNetwork.PhotonServerSettings.AppSettings.Protocol =
            ExitGames.Client.Photon.ConnectionProtocol.Tcp;
    }

    // ============ UI 调用入口 ============

    public void CreateRoom()
    {
        _pendingCreateRoomName = Random.Range(100000, 999999).ToString();
        _pendingJoinCode = "";

        var state = PhotonNetwork.NetworkClientState;
        Debug.Log($"[Photon] 🖱️ CreateRoom()  State={state}");

        if (state == ClientState.ConnectedToMasterServer) DoCreateRoom();
        else if (state == ClientState.Disconnected || state == ClientState.PeerCreated)
        {
            Debug.Log("[Photon] 发起 ConnectUsingSettings()...");
            PhotonNetwork.ConnectUsingSettings();
        }
        else Debug.Log($"[Photon] 连接进行中({state})，等回调自动创建房间");
    }

    public void JoinRoom(string roomCode)
    {
        _pendingJoinCode = roomCode;
        _pendingCreateRoomName = "";

        var state = PhotonNetwork.NetworkClientState;
        Debug.Log($"[Photon] 🖱️ JoinRoom('{roomCode}')  State={state}");

        if (state == ClientState.ConnectedToMasterServer) DoJoinRoom(roomCode);
        else if (state == ClientState.Disconnected || state == ClientState.PeerCreated)
        {
            Debug.Log("[Photon] 发起 ConnectUsingSettings()...");
            PhotonNetwork.ConnectUsingSettings();
        }
        else Debug.Log($"[Photon] 连接进行中({state})，等回调自动加入");
    }

    public void LeaveRoom()
    {
        _intentionalDisconnect = true; // 主动退出 → OnDisconnected 不自动重连
        _lastRoomName = "";            // 主动退出不重入
        if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom();
        if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
        Debug.Log("[Photon] 已退出房间");
    }

    public void StartTeamGame()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom) return;

        // ✅ 玩家2 必须回到房间才能开始（人数不足禁止开始，防止单方面开局）
        if (PhotonNetwork.CurrentRoom.PlayerCount < MaxPlayersPerRoom)
        {
            Debug.LogWarning("[Photon] ⛔ 人数不足 2，不能开始游戏（等待玩家2回到房间）");
            var uiErr = FindObjectOfType<UI>();
            if (uiErr != null && uiErr.player2StatusText != null)
                // ✅ 用字控制在等待面板字体图集范围内（fonts/mim.txt），避免出现方块字
                uiErr.player2StatusText.text = "请等待玩家2";
            return;
        }

        _hasStartedGame = true; // ✅ 允许反复开始（重赛）

        // ✅ 竞速重赛：清空上一局的 res_1/res_2/raceResult，重新计时
        PhotonTurnManager.Instance?.ResetRace();

        // 房主点"开始游戏" → 切到关卡选择面板（Image_bg_04）
        // 房主选关卡时再调 PhotonTurnManager.HostSelectLevel() → 两边同步 LoadLevel
        var ui = FindObjectOfType<UI>();
        if (ui != null) ui.OnTeamGameStart(); // UI 切关卡选择面板
        Debug.Log("[Photon] ✅ 房主开始游戏 → 切到关卡选择，等房主选关");
    }

    // ============ Photon 内部 ============

    void DoCreateRoom()
    {
        var roomOptions = new RoomOptions { MaxPlayers = MaxPlayersPerRoom, IsVisible = true, IsOpen = true };
        Debug.Log($"[Photon] 正在创建房间: {_pendingCreateRoomName}");
        PhotonNetwork.CreateRoom(_pendingCreateRoomName, roomOptions);
    }

    void DoJoinRoom(string roomCode)
    {
        Debug.Log($"[Photon] 正在加入房间: {roomCode}");
        PhotonNetwork.JoinRoom(roomCode);
    }

    // ============ Photon 回调 ============

    public override void OnConnectedToMaster()
    {
        Debug.Log("[Photon] ✅ 已连接到 Photon Cloud");
        if (!string.IsNullOrEmpty(_pendingCreateRoomName)) DoCreateRoom();
        else if (!string.IsNullOrEmpty(_pendingJoinCode)) DoJoinRoom(_pendingJoinCode);
    }

    public override void OnJoinedRoom()
    {
        string roomName = PhotonNetwork.CurrentRoom.Name;
        int playerCount = PhotonNetwork.CurrentRoom.PlayerCount;
        _lastRoomName = roomName; // ✅ 记住房间名，断线重连后自动加回
        Debug.Log($"[Photon] ✅ 已加入房间: {roomName}, 当前人数: {playerCount}");
        FindObjectOfType<UI>()?.OnPhotonJoinedRoom(roomName, PhotonNetwork.IsMasterClient);
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"[Photon] ❌ 创建房间失败 code={returnCode}: {message}");
        _pendingCreateRoomName = "";
        FindObjectOfType<UI>()?.OnPhotonCreateRoomFailed(message);
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"[Photon] ❌ 加入房间失败 code={returnCode}: {message}");
        _pendingJoinCode = "";

        string friendly = returnCode == 32762 ? "邀请码不存在或已过期" :
                          returnCode == 32765 ? "房间已满" : $"加入失败: {message}";
        FindObjectOfType<UI>()?.OnPhotonJoinRoomFailed(friendly);
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log($"[Photon] 🎮 玩家 {newPlayer.NickName} 加入！当前人数: {PhotonNetwork.CurrentRoom.PlayerCount}");
        FindObjectOfType<UI>()?.OnRemotePlayerConnected();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"[Photon] 🚪 玩家 {otherPlayer.NickName} 离开了");
        FindObjectOfType<UI>()?.OnRemotePlayerDisconnected();
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        Debug.Log($"[Photon] 已断开连接: {cause}");

        // 主动退出（点了退出房间按钮）→ 不自动重连
        if (cause == DisconnectCause.DisconnectByClientLogic || _intentionalDisconnect)
        {
            _intentionalDisconnect = false;
            return;
        }

        // 意外断线（TimeoutDisconnect / AppOutOfFocus 等）→ 3 秒后自动重连
        // ✅ 断线前在房间里 → 挂起原房间码，重连成功后自动加回原房间
        //    （房主的房间一直保留着，玩家2 重回后房主才能点开始）
        if (!string.IsNullOrEmpty(_lastRoomName)
            && string.IsNullOrEmpty(_pendingJoinCode) && string.IsNullOrEmpty(_pendingCreateRoomName))
        {
            _pendingJoinCode = _lastRoomName;
            Debug.Log($"[Photon] 🔁 将在重连后自动回到原房间: {_lastRoomName}");
        }

        if (_isReconnecting) return;
        _isReconnecting = true;
        Debug.LogWarning($"[Photon] ⚠️ 意外断线({cause})，3秒后自动重连...");
        StartCoroutine(ReconnectRoutine());
    }

    System.Collections.IEnumerator ReconnectRoutine()
    {
        yield return new WaitForSeconds(3f);
        _isReconnecting = false;

        var state = PhotonNetwork.NetworkClientState;
        if (state != ClientState.Disconnected && state != ClientState.PeerCreated)
        {
            Debug.Log($"[Photon] 已在连接中({state})，跳过重连");
            yield break;
        }
        Debug.Log("[Photon] 🔄 正在重新连接 Photon Cloud...");
        PhotonNetwork.ConnectUsingSettings();
    }
}
