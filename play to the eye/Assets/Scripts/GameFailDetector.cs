using UnityEngine;
using Photon.Pun;

/// <summary>
/// 游戏失败检测器 —— 房主权威 + PunRPC 通知所有人
/// 
/// 为什么只有房主检测？
///   - 玩家2 的 Ball 永远是 isKinematic=true（被 BallSync 同步）
///   - 原代码判断 !ballRb.isKinematic 才开始 watching → 玩家2 永远不 watching
///   - 所以只有房主那边的物理能真实触发失败
///   - 房主触发后 PunRPC 广播给所有人弹 UI
/// </summary>
public class GameFailDetector : MonoBehaviour
{
    static bool _triggered; // 全局防重复
    public float timeLimit = 8f;
    public float idleTimeLimit = 5f;
    public float stopThreshold = 0.05f;
    public float minWatchTime = 0.5f;

    GameObject ball;
    Rigidbody2D ballRb;
    BallSync ballSync;
    SlingShot sling;
    float timer;
    float idleTimer;
    bool watching;
    bool idle;
    bool failed;

    void Start()
    {
        TryFindBall();
        // ✅ SlingShot 挂在 Slingshot.prefab（弹弓）上，不在 Ball 上！
        // 用 ball.GetComponent 永远是 null → HasLaunched 永远 false → 失败永不触发
        sling = FindObjectOfType<SlingShot>();
    }

    /// <summary>惰性找球：竞速模式下自己的球由 SlingShot.Start 动态 Instantiate，
    /// 本组件的 Start 可能先跑（Start 顺序不定）→ 找不到。每帧补找直到成功。</summary>
    void TryFindBall()
    {
        ball = GameObject.FindGameObjectWithTag("Ball");
        if (ball != null)
        {
            ballRb = ball.GetComponent<Rigidbody2D>();
            ballSync = ball.GetComponent<BallSync>();
        }
    }

    public void ResetTimer()
    {
        watching = false;
        idle = false;
        timer = 0;
        idleTimer = 0;
    }

    public void OnPlayerInteract()
    {
        idle = false;
        idleTimer = 0;
    }

    public void StopDetector()
    {
        failed = true;
    }

    /// <summary>外部强制触发失败（如球掉出屏幕）—— 只触发一次</summary>
    public void ForceFail()
    {
        if (_triggered || failed) return;
        TriggerGameOver();
    }

    void Update()
    {
        if (failed || _triggered) return;

        // ✅ 惰性找球（竞速模式：球是动态 Instantiate 的，Start 时序不保证）
        if (ball == null)
        {
            TryFindBall();
            if (ball == null) return;
        }

        // Offline 和 Host 都检测（都做物理），只有 Client 不检测（对方的球已被隐藏）
        if (ballSync != null && ballSync.Mode == BallSync.NetMode.Client) return;

        // ✅ 只要球发射过一次就开始计时。
        // 旧条件 (!ballRb.isKinematic && ballRb.gravityScale > 0) 有死区：
        // boostMode（二次发射待命）冻结球并清零重力 → 条件永远不成立 → 失败永不触发
        if (!watching && sling != null && sling.HasLaunched)
        {
            watching = true;
            timer = 0;
            // ✅ 诊断日志：确认检测器真的开始计时了（玩家2 端排查用）
            Debug.Log($"[GameFailDetector] ⏱️ 失败检测开始计时 (ballMode={ballSync?.Mode})");
        }

        if (!watching) return;

        // ✅ 回合制联机：等对方回合时不计时。
        // ⚠️ 竞速模式必须跳过这个守卫 —— roundOwner 不流转，
        // 玩家2 的 IsMyTurn 永远 false → 之前玩家2 的失败检测被这条完全卡死！
        if (PhotonNetwork.InRoom && PhotonTurnManager.Instance != null
            && !PhotonTurnManager.Instance.IsRaceMode
            && !PhotonTurnManager.Instance.IsMyTurn)
        {
            timer = 0;
            idle = false;
            idleTimer = 0;
            return;
        }

        timer += Time.deltaTime;

        if (timer >= timeLimit)
        {
            TriggerGameOver();
            return;
        }

        if (timer > minWatchTime && ballRb.velocity.magnitude < stopThreshold)
        {
            if (!idle)
            {
                idle = true;
                idleTimer = 0;
            }
            idleTimer += Time.deltaTime;

            if (idleTimer >= idleTimeLimit)
            {
                TriggerGameOver();
            }
        }
        else
        {
            idle = false;
            idleTimer = 0;
        }
    }

    void TriggerGameOver()
    {
        _triggered = true;
        failed = true;

        Debug.Log($"[GameFailDetector] 💀 TriggerGameOver! UI.Instance 存在={UI.Instance != null}");

        // ✅ 竞速模式：上报失败结果，等对方出结果 → 房主判定 → 两端显示胜负/平局
        if (PhotonNetwork.InRoom && PhotonTurnManager.Instance != null)
        {
            PhotonTurnManager.Instance.ReportRaceResult(false);
            Debug.Log("[GameFailDetector] 🏁 已上报失败结果，等待对方出结果");
            return;
        }

        // ✅ UI 不存在（直接从关卡场景启动 Play，MainMenu 没加载）
        // → Additive 加载 MainMenu 拿 UI，失败面板叠加在游戏场景上（不清空场景！）
        // UI.Start 补弹面板后会自动卸载 Additive 进来的 MainMenu 场景
        if (UI.Instance == null)
        {
            Debug.LogWarning("[GameFailDetector] ⚠️ UI 不存在 → Additive 加载 MainMenu，失败面板叠加在游戏上");
            UI.PendingGameOver = true;
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenu", UnityEngine.SceneManagement.LoadSceneMode.Additive);
            return;
        }

        UI.Instance.ShowGameOver();
        Debug.Log("[GameFailDetector] 💀 失败面板已显示（联机竞速路径在上游 ReportRaceResult 已提前返回）");
    }

    void OnEnable()
    {
        _triggered = false;
    }
}
