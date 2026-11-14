using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

/// <summary>
/// 联机回合管理器 —— 房主权威，Room Properties 同步状态
/// 
/// Room CustomProperties 格式：
///   "roundOwner"   byte:  1=房主回合, 2=玩家2回合
///   "ballState"    byte:  0=等待发射, 1=飞行中, 2=已落地等待下一发射/回合
///   "eatenCount"   byte:  已吃了几个 feature_tool (0/1/2)
///   "gamePhase"    byte:  0=房主第一次发射, 1=房主二次发射, 2=玩家2第一次发射, 3=玩家2二次发射
///   "selectedLevel" string: 房主选的关卡名 (房主点关卡按钮时设, 两边 LoadLevel)
/// </summary>
public class PhotonTurnManager : MonoBehaviourPunCallbacks
{
    public static PhotonTurnManager Instance { get; private set; }

    // Property keys
    public const string PropRoundOwner = "roundOwner";
    public const string PropBallState = "ballState";
    public const string PropEatenCount = "eatenCount";
    public const string PropGamePhase = "gamePhase";
    public const string PropSelectedLevel = "selectedLevel";

    // BallState 常量
    public const byte BallWaitLaunch = 0;
    public const byte BallFlying = 1;
    public const byte BallLanded = 2;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ✅ 运行时自动创建 —— 和 PhotonTeamManager 同款机制
    // 之前这个组件既没挂到任何场景、也没有自动创建，导致 Instance 永远是 null，
    // 房主点关卡按钮时 UI 里 `PhotonTurnManager.Instance?.HostSelectLevel(...)` 静默失败！
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreateManager()
    {
        if (Instance == null)
        {
            var go = new GameObject("PhotonTurnManager_Auto");
            go.AddComponent<PhotonTurnManager>();
        }
    }

    // ========= 房间属性 getter/setter =========

    public byte RoundOwner { get { return GetByte(PropRoundOwner, 1); } }
    public byte BallState  { get { return GetByte(PropBallState, 0); } }
    public byte EatenCount { get { return GetByte(PropEatenCount, 0); } }
    public byte GamePhase  { get { return GetByte(PropGamePhase, 0); } }
    public string SelectedLevel { get { return GetString(PropSelectedLevel); } }

    public bool IsMyTurn
    {
        get
        {
            byte owner = RoundOwner;
            if (owner == 1 && PhotonNetwork.IsMasterClient) return true;
            if (owner == 2 && !PhotonNetwork.IsMasterClient) return true;
            return false;
        }
    }

    byte GetByte(string key, byte def)
    {
        if (PhotonNetwork.CurrentRoom == null) return def;
        object v;
        if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out v))
        {
            // ✅ 拆箱必须精确匹配类型：boxed byte 转 (int) 会抛 InvalidCastException
            if (v is byte b) return b;
            if (v is int i) return (byte)i;
            if (v is long l) return (byte)l;
            return def;
        }
        return def;
    }
    string GetString(string key)
    {
        if (PhotonNetwork.CurrentRoom == null) return "";
        object v;
        if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out v))
            return (string)v;
        return "";
    }

    // ========= 房主写入属性 =========

    void SetRoomProp(string key, object value)
    {
        if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
        var ht = new Hashtable { { key, value } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
    }

    void SetRoomProps(params object[] kvPairs)
    {
        if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
        var ht = new Hashtable();
        for (int i = 0; i < kvPairs.Length; i += 2)
            ht.Add(kvPairs[i].ToString(), kvPairs[i + 1]);
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
    }

    // ========= 游戏流程（只有房主能调） =========

    /// <summary>房主选关卡 → 设 SelectedLevel → Photon AutomaticallySyncScene 自动同步 LoadLevel</summary>
    public void HostSelectLevel(string levelName)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (PhotonNetwork.CurrentRoom == null) return;

        SetRoomProps(
            PropSelectedLevel, levelName,
            PropRoundOwner, (byte)1,
            PropBallState, (byte)BallWaitLaunch,
            PropRaceStart, PhotonNetwork.ServerTimestamp
        );
        Debug.Log($"[TurnMgr] 🏠 房主选关卡 {levelName}, 竞速开始（计时起点 {PhotonNetwork.ServerTimestamp}ms）");
        // ✅ 重赛重置：本对象 DDOL 常驻，上一局的返回标记必须清掉，
        // 否则第二局结算后不会再触发返回大厅
        _returnToLobbyStarted = false;
        PhotonNetwork.LoadLevel(levelName);
    }

    /// <summary>一次发射刚完成 → 设 BallState=Flying</summary>
    public void OnBallLaunched()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        SetRoomProp(PropBallState, (byte)BallFlying);
        Debug.Log($"[TurnMgr] 🚀 发射完成 → BallState=Flying");
    }

    /// <summary>球落地了 → 立刻换回合，球原地稳住，锚点更新到球当前位置</summary>
    public void OnBallLanded()
    {
        if (!PhotonNetwork.IsMasterClient) return;

        byte current = RoundOwner;
        byte next = (current == 1) ? (byte)2 : (byte)1;

        SetRoomProps(
            PropRoundOwner, next,
            PropBallState, (byte)BallWaitLaunch
        );

        Debug.Log($"[TurnMgr] 🔄 回合切换 {current}→{next}，球原地稳住");
        // ✅ 稳球不再走 RPC（SlingShot 不在 Ball 上，RPC 找不到方法）：
        // 属性同步 → 两端 OnRoomPropertiesUpdate → 各自本地稳球
    }

    /// <summary>吃了 feature_tool → 房主加计数</summary>
    public void OnEatFeatureTool()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        byte newCount = (byte)(EatenCount + 1);
        SetRoomProp(PropEatenCount, newCount);
        Debug.Log($"[TurnMgr] ⭐ 吃了工具！已吃 {newCount}/2");

        // 如果 phase 0 或 2（一次发射中），吃满了 2 个 → 房主球还在飞？等落地再推进
        // 这里只负责 +1，落地时 OnBallLanded 再整体判断
    }

    // ========= Photon 回调：Room 属性变化时所有客户端都收到 =========

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        Debug.Log($"[TurnMgr] 📡 Room 属性变了: {propertiesThatChanged}");

        // ===== 竞速模式：房主收齐双方结果 → 判定 → 广播 raceResult =====
        // ✅ 必须在 sling 判空之前 —— 结算/返回不依赖弹弓是否存在
        TryJudgeRace(propertiesThatChanged);

        // ===== 竞速判定结果广播 → 两端显示胜负/平局文字 + 3 秒后回大厅 =====
        if (propertiesThatChanged.ContainsKey(PropRaceResult))
        {
            byte rr = GetByte(PropRaceResult, 0);
            if (rr != 0 && !_returnToLobbyStarted)
            {
                _returnToLobbyStarted = true;
                // ✅ 返回大厅由 TurnManager 负责（不依赖 UI 存活），
                // UI 只是负责显示文字 —— UI 被销毁也不影响返回流程
                StartCoroutine(ReturnToLobbyRoutine());
                // ✅ 两端都要设置 pendingPanel（此前只有房主的协程设置了它）：
                //    玩家2 回到 MainMenu 后 OnSceneLoaded 才会走"切分组页 + LeaveRoom"，
                //    否则玩家2 永远留在比赛已结束的残局房间里，
                //    之后点单人模式会被残留的 raceResult 锁住拖拽
                UI.SetPendingPanel(PanelType.ModeSelect);
                RaceTimerHUD.ShowRaceResult(rr);
            }
        }

        // ===== 回合切换 → 稳球（仅回合制用；弹弓不在才跳过） =====
        if (propertiesThatChanged.ContainsKey(PropRoundOwner))
        {
            var sling = FindObjectOfType<SlingShot>();
            if (sling != null) sling.OnTurnStateChanged();
        }
    }

    bool _returnToLobbyStarted;

    System.Collections.IEnumerator ReturnToLobbyRoutine()
    {
        Debug.Log("[TurnMgr] 🏁 3 秒后返回分组选择页（Image_bg_02_fenzu）...");
        yield return new WaitForSeconds(3f); // ✅ 结算面板展示 3 秒
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
        {
            UI.SetPendingPanel(PanelType.ModeSelect); // ✅ 回分组选择页（Image_bg_02_fenzu），不再回房间等待大厅
            PhotonNetwork.LoadLevel("MainMenu");      // AutomaticallySyncScene 带上玩家2
        }
    }

    // ========= 竞速模式（各自独立玩，比通关时间） =========

    public const string PropRaceStart = "raceStart";   // int: 比赛开始的 ServerTimestamp (ms)
    public const string PropRaceResult = "raceResult"; // byte: 0=未出, 1=房主胜, 2=玩家2胜, 3=平局

    /// <summary>比赛是否已出结果（true 后锁定球操作，等待返回大厅）</summary>
    public bool RaceOver { get { return GetByte(PropRaceResult, 0) != 0; } }

    /// <summary>当前是否处于竞速模式（raceStart 属性已写入 = 竞速），
    /// 用于让失败检测等系统跳过回合制专属的守卫</summary>
    /// <summary>比赛开始的服务器时间戳（RaceTimerHUD 计时用，两端时钟一致）</summary>
    public int RaceStartTimestamp => GetInt(PropRaceStart);

    public bool IsRaceMode
    {
        get
        {
            return PhotonNetwork.CurrentRoom != null
                && PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PropRaceStart);
        }
    }

    string ResKey(int actorNr) { return "res_" + actorNr; }

    /// <summary>房主选关开始比赛时记录开始时间戳</summary>
    public void MarkRaceStart()
    {
        if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
        SetRoomProp(PropRaceStart, PhotonNetwork.ServerTimestamp);
    }

    /// <summary>每人独立的计时起点属性键：start_1 / start_2（谁发射谁写入，双方时钟都来自服务器）</summary>
    public static string StartKey(int actor) => $"start_{actor}";

    /// <summary>本机玩家第一次发射 → 记录自己的计时起点。
    /// ✅ 公平性：各自从自己的第一次发射开始计时，等待/加载时间不计算在内。</summary>
    /// <summary>是否已记录自己的首次发射时间点（按属性是否存在判断 —— ServerTimestamp 可能为负，不能用值判断）</summary>
    public bool HasOwnStartTimestamp()
    {
        return PhotonNetwork.InRoom
            && PhotonNetwork.CurrentRoom != null
            && PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(StartKey(PhotonNetwork.LocalPlayer.ActorNumber));
    }

    public void NotifyFirstLaunch()
    {
        bool inRoom = PhotonNetwork.InRoom;
        bool race = IsRaceMode;
        Debug.Log($"[TurnMgr] ⏱️ NotifyFirstLaunch 进入: InRoom={inRoom}, IsRaceMode={race}");
        if (!inRoom || !race) return;
        int actor = PhotonNetwork.LocalPlayer.ActorNumber;
        string key = StartKey(actor);
        if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key)) return; // 已记录，重复发射不覆盖
        int ts = PhotonNetwork.ServerTimestamp;
        var ht = new ExitGames.Client.Photon.Hashtable { { key, ts } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
        Debug.Log($"[TurnMgr] ⏱️ 玩家{actor} 第一次发射 → 写入 {key}={ts}ms");
    }

    /// <summary>本机玩家的计时起点（0 = 还没发射过）</summary>
    public int GetOwnStartTimestamp()
    {
        if (PhotonNetwork.CurrentRoom == null) return 0;
        return GetInt(StartKey(PhotonNetwork.LocalPlayer.ActorNumber));
    }

    /// <summary>本机玩家上报自己的结果：won=通关（自动带用时），false=失败</summary>
    public void ReportRaceResult(bool won)
    {
        if (PhotonNetwork.CurrentRoom == null) return;
        int actor = PhotonNetwork.LocalPlayer.ActorNumber;
        // ✅ 用时 = 结束时刻 - 自己第一次发射的时刻（不再共用房主选关的起点）
        //    ⚠️ ServerTimestamp 可为负，"是否记录过"用属性存在性判断，不能用值判断
        int myStart = GetOwnStartTimestamp();
        if (!HasOwnStartTimestamp()) myStart = GetInt(PropRaceStart); // 兜底：理论上通关前必然发射过
        int elapsedMs = Mathf.Max(0, PhotonNetwork.ServerTimestamp - myStart);
        string value = won ? "win:" + elapsedMs : "lose";
        var ht = new ExitGames.Client.Photon.Hashtable { { ResKey(actor), value } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
        Debug.Log($"[TurnMgr] 🏁 玩家{actor} 上报结果: {value}");

        // ✅ 计时器 HUD：自己通关 → 原地定格显示精确用时；失败 → 计时停止
        if (won) RaceTimerHUD.NotifySelfFinished(elapsedMs / 1000f);
        else RaceTimerHUD.NotifySelfFailed();

        // ✅ 单机式即时反馈：自己的对局一结束，能确定的结果立刻显示面板，
        //    不用干等对方打完（最终判定广播与此一致，UI 有防重复显示守卫）
        //    - 我通关 → 我必胜（先通关=用时必更短；对方失败=我胜）：
        //        对方已通关（比我快）→ 我输；否则 → 我赢
        //    - 我失败 → 对方已通关=我输；对方也失败=平局；
        //        对方还没结果 → 无法确定（平局或失败），等判定广播
        int other = actor == 1 ? 2 : 1;
        string otherRes = GetString(ResKey(other));
        byte immediate;
        if (won)
            immediate = otherRes.StartsWith("win") ? (byte)other : (byte)actor;
        else if (!string.IsNullOrEmpty(otherRes))
            immediate = otherRes.StartsWith("win") ? (byte)other : (byte)3;
        else return;

        Debug.Log($"[TurnMgr] ⚡ 即时反馈: 玩家{actor} → 显示结果 {immediate}");
        RaceTimerHUD.ShowRaceResult(immediate);
    }

    /// <summary>房主：双方结果齐了 → 判定 → 写 raceResult（两端 UI 收到后显示）</summary>
    void TryJudgeRace(Hashtable changed)
    {
        if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
        // raceResult 已出就不重复判定
        if (GetByte(PropRaceResult, 0) != 0) return;

        // 只在某个 res_ 属性变化时尝试判定
        if (!changed.ContainsKey(ResKey(1)) && !changed.ContainsKey(ResKey(2))) return;

        string r1 = GetString(ResKey(1));
        string r2 = GetString(ResKey(2));
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return; // 还没齐

        byte result;
        bool w1 = r1.StartsWith("win");
        bool w2 = r2.StartsWith("win");

        if (w1 && w2)
        {
            // 都通关 → 比时间（短者胜）
            int t1 = ParseWinTime(r1), t2 = ParseWinTime(r2);
            result = t1 <= t2 ? (byte)1 : (byte)2;
            Debug.Log($"[TurnMgr] 🏆 双方都通关: 房主{t1}ms vs 玩家2 {t2}ms → 玩家{result} 胜");
        }
        else if (w1) { result = 1; Debug.Log("[TurnMgr] 🏆 房主通关、玩家2 失败 → 房主胜"); }
        else if (w2) { result = 2; Debug.Log("[TurnMgr] 🏆 玩家2 通关、房主失败 → 玩家2 胜"); }
        else { result = 3; Debug.Log("[TurnMgr] 🤝 双方都失败 → 平局"); }

        SetRoomProp(PropRaceResult, result);
    }

    int ParseWinTime(string s)
    {
        int idx = s.IndexOf(':');
        return idx >= 0 && int.TryParse(s.Substring(idx + 1), out int t) ? t : int.MaxValue;
    }

    /// <summary>✅ 竞速中途对方掉线/退出：房主记对方为失败，走正常判定流程，
    /// 剩下的玩家不会卡在关卡里永远等不到结果</summary>
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (!PhotonNetwork.InRoom) return;

        // ✅ 比赛已出结果：如果离开的是房主（掉线/退出），剩下的玩家2
        //    自己本地回分组页 + 退出残局房间，不会被困在死房间里
        if (GetByte(PropRaceResult, 0) != 0)
        {
            if (!PhotonNetwork.IsMasterClient && otherPlayer.IsMasterClient)
            {
                Debug.Log("[TurnMgr] 🏁 比赛已结束且房主离开 → 本地返回分组页并退出房间");
                UI.SetPendingPanel(PanelType.ModeSelect);
                PhotonNetwork.LeaveRoom();
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            }
            return;
        }

        if (!IsRaceMode) return;
        if (GetByte(PropRaceResult, 0) != 0) return; // 已出结果
        if (!PhotonNetwork.IsMasterClient) return;

        var ht = new ExitGames.Client.Photon.Hashtable {
            { ResKey(otherPlayer.ActorNumber), "lose" }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
        Debug.Log($"[TurnMgr] 🚪 玩家{otherPlayer.ActorNumber} 中途离开 → 记为失败，走正常判定");
        TryJudgeRace(ht); // 直接触发判定（属性回调也可能触发，但有 raceResult 守卫不会重复）
    }

    int GetInt(string key)
    {
        if (PhotonNetwork.CurrentRoom == null) return 0;
        object v;
        if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out v))
        {
            if (v is int i) return i;
            if (v is byte b) return b;
            if (v is long l) return (int)l;
        }
        return 0;
    }

    /// <summary>房主重赛时清空结果属性</summary>
    public void ResetRace()
    {
        if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
        var ht = new ExitGames.Client.Photon.Hashtable {
            { ResKey(1), null }, { ResKey(2), null }, { PropRaceResult, (byte)0 },
            // ✅ 每人独立计时起点也要清掉，否则重赛会用上一局的发射时间算用时
            { StartKey(1), null }, { StartKey(2), null }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(ht);
        Debug.Log("[TurnMgr] 🔄 竞速结果已清空，可重新开始");
    }
}
