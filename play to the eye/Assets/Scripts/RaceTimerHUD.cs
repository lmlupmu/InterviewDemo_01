using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using TMPro;

/// <summary>
/// 组队竞速计时器 HUD —— 代码自动生成，无需在场景里摆任何 UI。
/// 运行时创建 Overlay Canvas + TMP 文本（屏幕顶部居中），DontDestroyOnLoad。
///
/// 显示规则：
///   - 联机竞速进行中：从自己第一次发射开始计时（每人独立、服务器时钟）
///   - 单人模式：同样"发射后开始计时"，本地计时，胜利/失败面板弹出时定格
///   - 自己通关：显示"通关！用时 X.X 秒"（等对方打完）
///   - 双方结果齐（raceResult 广播）：恭喜你获胜了！/ 可惜了兄弟 / 平局！
///   - 主菜单 / 非游戏场景：自动隐藏
/// </summary>
public class RaceTimerHUD : MonoBehaviour
{
    public static RaceTimerHUD Instance { get; private set; }

    TMP_Text label;
    int lastSceneHandle = -1;

    bool selfFinished;          // 自己已通关（定格最终用时）
    float selfFinishSeconds;
    bool selfDone;              // 自己已失败（计时停止）
    bool resultShown;           // 双方结果已出，显示结算文字
    string resultText;
    // 单人模式本地计时
    bool singleOver;            // 胜利/失败面板已弹出 → 定格
    float singleStart = -1f;    // 第一次发射的时刻（Time.time）
    float singleFinal;          // 结束时的定格用时
    SlingShot cachedSling;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (Instance == null)
        {
            var go = new GameObject("RaceTimerHUD_Auto");
            go.AddComponent<RaceTimerHUD>();
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildCanvas();
    }

    void BuildCanvas()
    {
        var canvasGO = new GameObject("RaceTimerCanvas");
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // 盖在游戏画面上
        canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        canvasGO.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        var textGO = new GameObject("RaceTimerText");
        textGO.transform.SetParent(canvasGO.transform, false);
        label = textGO.AddComponent<TextMeshProUGUI>();

        // ✅ 中文支持：默认 LiberationSans SDF 没有中文字形（显示成方块+刷警告）。
        // 从 Resources 里的 TTF 运行时创建"动态"字体资源 —— 任何汉字都能渲染，
        // 不需要手动烘焙字体图集。TTF 缺失时退回 TMP 默认字体。
        var srcFont = Resources.Load<Font>("FZJINCTJF_CU");
        if (srcFont != null)
        {
            var dyn = TMP_FontAsset.CreateFontAsset(srcFont);
            if (dyn != null) label.font = dyn;
            Debug.Log($"[RaceTimerHUD] 中文字体动态加载: {(dyn != null ? "成功" : "失败")}");
        }
        if (label.font == null && TMP_Settings.defaultFontAsset != null)
            label.font = TMP_Settings.defaultFontAsset;

        var rt = label.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -25f);
        rt.sizeDelta = new Vector2(700f, 70f);

        label.fontSize = 36;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.12f, 0.12f, 0.15f); // 深色字，关卡浅色背景上清晰
        label.raycastTarget = false;                   // 不挡点击
        label.enabled = false;
    }

    void Update()
    {
        if (label == null) return;

        // 换场景 → 复位一局状态（重赛/新局）
        var scene = SceneManager.GetActiveScene();
        if (scene.handle != lastSceneHandle)
        {
            lastSceneHandle = scene.handle;
            selfFinished = false;
            selfDone = false;
            resultShown = false;
            resultText = null;
            singleOver = false;
            singleStart = -1f;
            cachedSling = null;
        }

        bool isLevel = scene.name.StartsWith("Level");
        bool onlineRace = PhotonNetwork.InRoom
            && PhotonTurnManager.Instance != null
            && PhotonTurnManager.Instance.IsRaceMode;
        bool singlePlay = !PhotonNetwork.InRoom && isLevel; // 单机（不在房间里）也显示计时

        if ((onlineRace && isLevel) == false && singlePlay == false)
        {
            if (label.enabled) label.enabled = false;
            return;
        }

        label.enabled = true;

        if (resultShown)
        {
            label.text = resultText;
            return;
        }

        if (selfFinished)
        {
            label.text = $"通关！用时 {selfFinishSeconds:F1} 秒（等待对方）";
            return;
        }

        if (selfDone)
        {
            label.text = "本轮已结束";
            return;
        }

        // ===== 单人模式：本地计时（发射后开始，胜利/失败面板弹出时定格） =====
        if (singlePlay)
        {
            if (singleOver)
            {
                label.text = singleStart >= 0f ? $"用时 {singleFinal:F1} 秒" : "本轮已结束";
                return;
            }
            if (cachedSling == null) cachedSling = FindObjectOfType<SlingShot>();
            if (cachedSling == null || !cachedSling.HasLaunched)
            {
                label.text = "发射后开始计时";
                return;
            }
            if (singleStart < 0f) singleStart = Time.time; // 第一次发射的那一帧开始计时
            label.text = $"用时 {Time.time - singleStart:F1} 秒";
            return;
        }

        // ✅ 公平计时：从自己第一次发射开始计时。
        //    ⚠️ "是否已开始"必须按属性是否存在判断，不能用值 <=0 判断：
        //    PhotonNetwork.ServerTimestamp 底层是 TickCount，开机不足 24.9 天时为负数！
        if (!PhotonTurnManager.Instance.HasOwnStartTimestamp())
        {
            label.text = "发射后开始计时";
            return;
        }
        int myStart = PhotonTurnManager.Instance.GetOwnStartTimestamp();
        float elapsed = (PhotonNetwork.ServerTimestamp - myStart) / 1000f;
        label.text = $"用时 {elapsed:F1} 秒";
    }

    /// <summary>单人模式：胜利/失败面板已弹出（UI.ShowVictory/ShowGameOver 调用）→ 计时定格</summary>
    public static void NotifySingleOver()
    {
        if (Instance == null) return;
        if (Instance.singleStart >= 0f) Instance.singleFinal = Time.time - Instance.singleStart;
        Instance.singleOver = true;
        Debug.Log($"[RaceTimerHUD] 🛑 单人本局结束 → 定格 {Instance.singleFinal:F1} 秒");
    }

    /// <summary>自己通关了（TurnManager.ReportRaceResult 调用，带精确用时）</summary>
    public static void NotifySelfFinished(float seconds)
    {
        if (Instance == null) return;
        Instance.selfFinished = true;
        Instance.selfFinishSeconds = seconds;
        Debug.Log($"[RaceTimerHUD] 🏁 自己通关，计时定格 {seconds:F1} 秒");
    }

    /// <summary>自己失败了（TurnManager.ReportRaceResult 调用）→ 计时停止，不再跳动</summary>
    public static void NotifySelfFailed()
    {
        if (Instance == null) return;
        Instance.selfDone = true;
        Debug.Log("[RaceTimerHUD] 🛑 自己对局结束（失败）→ 计时停止");
    }

    /// <summary>双方结果已出（TurnManager.OnRoomPropertiesUpdate 广播调用）</summary>
    public static void ShowRaceResult(byte rr)
    {
        if (Instance == null || rr == 0) return;
        int my = PhotonNetwork.LocalPlayer.ActorNumber;
        Instance.resultShown = true;
        Instance.resultText = rr == 3 ? "平局！"
                            : rr == my ? "恭喜你获胜了！"
                            : "可惜了兄弟";
        Debug.Log($"[RaceTimerHUD] 🏁 结算 result={rr}, 我(actor {my}) → {Instance.resultText}");
    }
}
