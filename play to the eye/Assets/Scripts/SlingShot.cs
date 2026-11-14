using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 弹弓 —— 还原原始单机玩法 + 联机回合制
/// 
/// 原始单机玩法（还原自 second change / third day 版本）：
///   1. 第一次发射：鼠标点球 → 从弹弓位置拉出 → 抛物线 → 松手
///      力度 = 拉伸距离 × launchForce → launched=true 锁定，不能立刻再拉
///   2. 吃到星星（PowerUpReset → EnableSecondLaunch）→ starCredits+1（吃几颗加几次）
///   3. 球几乎停稳（velocity < 0.05）→ boostMode=true, launched=false 解锁 → ResetTimer
///   4. 二次发射：鼠标点球 → 球原地冻结（FreezeAll），鼠标只选方向画抛物线
///      → 松手，固定力度 launchForce 发射
///   5. 失败：GameFailDetector（8秒总超时 / 停稳后5秒没操作）
///   6. 胜利：Wintrigger 碰到 feature_tool_03
/// 
/// 联机模式：房主权威物理 + 回合制轮流发射（PhotonTurnManager）
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class SlingShot : MonoBehaviour
{
    GameObject ball;
    Rigidbody2D ballRb;
    BallSync ballSync;
    Camera cam;
    LineRenderer line;
    PhotonView pv;

    public float maxStretch = 5f;
    public float launchForce = 10f;
    public float minLaunchDistance = 0.5f;
    public int trajectoryPoints = 30;
    public float trajectoryTimeStep = 0.1f;
    public float slowThreshold = 0.05f;   // 原版：球慢于此速度视为停稳

    Vector2 launchPoint;
    bool isDragging;

    // ===== 原始单机状态机（还原） =====
    bool launched;        // 发射后锁定，不能立刻再拉（状态机标志，进入 boostMode 会复位）
    bool everLaunched;    // ✅ 本局是否发射过至少一次（永不复位，失败检测专用）
    /// <summary>球是否已发射过至少一次（GameFailDetector 判定失败用）</summary>
    public bool HasLaunched => everLaunched;
    int starCredits;      // ✅ 星星发射券：吃几颗星就多几次发射，每发射一次 -1，归零后只能等待游戏判定
    bool boostMode;       // 二次发射：方向选择模式（球冻结）

    /// <summary>是否真的在联机模式（连上 Photon 且在有效对局中）。
    /// ✅ 残局防御：如果还在上一局"比赛已结束"的房间里（raceResult 残留），
    /// 按单机处理 —— 否则玩家2 回大厅后点单人模式会被残局 raceResult
    /// 锁住 CanOperateBall，拖动完全没反应</summary>
    bool IsOnlineMultiplayer
    {
        get
        {
            if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom) return false;
            var tm = PhotonTurnManager.Instance;
            return tm == null || !tm.RaceOver; // 比赛已结束的房间 → 单机
        }
    }

    /// <summary>操作权限
    /// 单机：原始门控 —— 发射过就锁定，boostMode 解锁后可再操作
    /// 联机竞速：各自独立玩自己的球，无回合限制；比赛出结果后锁定</summary>
    bool CanOperateBall
    {
        get
        {
            if (!IsOnlineMultiplayer) return !launched; // 原始单机门控
            var tm = PhotonTurnManager.Instance;
            if (tm != null && tm.RaceOver) return false; // 比赛已结束
            return !launched;
        }
    }

    /// <summary>PowerUpReset 吃到 feature_tool 时调用。
    /// ✅ 计数制：吃几颗星就 +几次发射机会（单机/联机竞速统一）</summary>
    public void EnableSecondLaunch()
    {
        starCredits++;
        Debug.Log($"[SlingShot] ⭐ 吃到星星 → 发射次数 +1（当前剩余 {starCredits} 次）");
    }

    /// <summary>兼容别名</summary>
    public void OnAteFeatureTool() => EnableSecondLaunch();

    void Start()
    {
        pv = GetComponent<PhotonView>();
        cam = Camera.main;
        line = GetComponent<LineRenderer>();
        line.positionCount = trajectoryPoints;
        line.enabled = false;

        // ✅ ① 无条件删除场景预置的旧回合制球（Hierarchy 里那个 "Player" prefab 实例），
        //    竞速模式下每人只保留自己生成的那一颗球。
        //    GameObject.Find("Player") 精确匹配，不会误删 "Player(Clone)"。
        var legacyBall = GameObject.Find("Player");
        if (legacyBall != null)
        {
            Debug.Log("[SlingShot] 🧹 删除场景预置旧球: " + legacyBall.name);
            Destroy(legacyBall);
        }

        // ✅ ② 生成自己的球 —— 单机和联机统一，保证永远有球可玩
        if (IsOnlineMultiplayer)
        {
            // 联机：网络实例（PhotonView 所有权归本机）
            ball = PhotonNetwork.Instantiate("Player", transform.position, Quaternion.identity);
            ballRb = ball.GetComponent<Rigidbody2D>();
            ballSync = ball.GetComponent<BallSync>();
            Debug.Log("[SlingShot] 🏁 竞速模式：已生成自己的球");
        }
        else
        {
            // 单机 / 掉线兜底：本地实例。
            // 之前掉线的玩家2 走到这里只找场景球（tag 不对找不到）→ 没球没日志，
            // 现在统一生成本地 Player.prefab，退化成单机也能正常玩。
            var prefab = Resources.Load<GameObject>("Player");
            if (prefab != null)
            {
                ball = Instantiate(prefab, transform.position, Quaternion.identity);
                ballRb = ball.GetComponent<Rigidbody2D>();
                ballSync = ball.GetComponent<BallSync>();
                Debug.Log("[SlingShot] 🎮 单机模式：已生成本地球");
            }
            else
            {
                Debug.LogError("[SlingShot] ❌ Resources/Player.prefab 加载失败！");
            }
        }

        if (ball != null)
        {
            ballRb.isKinematic = true; // 锁在弹弓位等拉弓
            ballRb.velocity = Vector2.zero;
            ball.transform.position = transform.position;
        }

        launchPoint = transform.position;
    }

    /// <summary>画抛物线 —— 直接收"实际发射初速度"，保证预览与实际飞行轨迹一致</summary>
    void DrawTrajectory(Vector2 initialVelocity)
    {
        line.enabled = true;
        Vector2 startPos = ball.transform.position;

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * trajectoryTimeStep;
            Vector2 pos = startPos + initialVelocity * t + 0.5f * Physics2D.gravity * t * t;
            line.SetPosition(i, pos);
        }
    }

    IEnumerator DragBall()
    {
        isDragging = true;

        // ✅ 竞速模式与单机统一：自己的球本地操作
        if (boostMode)
        {
            // 方向选择模式：球冻结原地，不切 kinematic
            ballRb.gravityScale = 0;
            ballRb.constraints = RigidbodyConstraints2D.FreezeAll;
        }
        else
        {
            ballRb.isKinematic = true;
        }

        while (Input.GetMouseButton(0))
        {
            // ✅ 竞速模式与单机统一：自己的球本地随便拖，无回合打断
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);

            if (boostMode)
            {
                // ===== 原始 boost 模式：球不动，只画从球出发的方向抛物线 =====
                // 实际发射初速度 = dir.normalized * launchForce / mass（固定力度）
                Vector2 dir = mousePos - (Vector2)ball.transform.position;
                if (dir.magnitude > maxStretch)
                    dir = dir.normalized * maxStretch;
                DrawTrajectory(dir.normalized * launchForce / ballRb.mass);
            }
            else
            {
                // ===== 弹弓拉弓模式（单机第一次 + 联机） =====
                // 实际发射初速度 = pullDir * launchForce / mass（拉伸距离越远力度越大）
                Vector2 direction = mousePos - launchPoint;
                if (direction.magnitude > maxStretch)
                    direction = direction.normalized * maxStretch;
                ballRb.MovePosition(launchPoint + direction);

                Vector2 pullDir = launchPoint - (Vector2)ball.transform.position;
                if (pullDir.magnitude >= minLaunchDistance)
                    DrawTrajectory(pullDir * launchForce / ballRb.mass);
                else
                    line.enabled = false;
            }

            yield return null;
        }

        line.enabled = false;
        isDragging = false;

        // ✅ 竞速模式与单机统一：本地模拟自己的球（各自球互不干扰，不再走 RPC 房主代发）
        if (boostMode)
        {
            Vector2 launchDir = (Vector2)(cam.ScreenToWorldPoint(Input.mousePosition)) - (Vector2)ball.transform.position;
            if (launchDir.magnitude > maxStretch)
                launchDir = launchDir.normalized * maxStretch;

            ballRb.gravityScale = 1;
            ballRb.constraints = RigidbodyConstraints2D.None;
            ballRb.velocity = Vector2.zero;
            ballRb.AddForce(launchDir.normalized * launchForce, ForceMode2D.Impulse);
            launched = true;
            everLaunched = true;
            boostMode = false;
            starCredits--; // ✅ 消耗一次星星发射券；券尽则本次为最后一次发射，之后等待游戏判定
            PhotonTurnManager.Instance?.NotifyFirstLaunch(); // ✅ 第一次发射 → 开始自己的计时
            Debug.Log($"[SlingShot] 🚀 星星发射（固定力度）dir={launchDir.normalized}，剩余发射次数 {starCredits}");
        }
        else
        {
            Vector2 pullDirection = launchPoint - (Vector2)ball.transform.position;

            if (pullDirection.magnitude < minLaunchDistance)
            {
                ballRb.MovePosition(launchPoint);
                yield break;
            }

            ballRb.isKinematic = false;
            ballRb.gravityScale = 1; // 显式恢复重力（原版靠 Inspector 默认值，现在必须显式设）
            ballRb.velocity = Vector2.zero;
            ballRb.AddForce(pullDirection.normalized * pullDirection.magnitude * launchForce, ForceMode2D.Impulse);
            launched = true;
            everLaunched = true;
            PhotonTurnManager.Instance?.NotifyFirstLaunch(); // ✅ 第一次发射 → 开始自己的计时
            Debug.Log($"[SlingShot] 🚀 第一次发射（拉伸力度）force={pullDirection.normalized * pullDirection.magnitude * launchForce}");
        }
    }

    /// <summary>回合切换/属性变化时稳球 —— 由 OnTurnStateChanged 在本地直接调用（旧 RPC 方案已废弃）</summary>
    public void NetUnlockBallAtCurrentPos()
    {
        StopAllCoroutines(); isDragging = false;

        if (IsOnlineMultiplayer)
            launchPoint = ball.transform.position;

        ballRb.gravityScale = 0;
        ballRb.isKinematic = true;
        ballRb.velocity = Vector2.zero;
        line.enabled = false;
        Debug.Log($"[SlingShot] 📡 原地解锁 — 锚点={launchPoint}");
    }

    public void OnTurnStateChanged()
    {
        // ✅ 回合切换（roundOwner 属性变化）→ 两端各自本地稳球。
        // 原实现通过 Ball 的 PhotonView 发 RPC，但 SlingShot 挂在弹弓上、
        // 不在 Ball 上 → PUN 找不到 RPC 方法报错。改为属性同步驱动本地调用。
        NetUnlockBallAtCurrentPos();
    }

    void Update()
    {
        // ✅ 兜底：每 30 帧扫描一次，强制隐藏对方的球（竞速模式各自玩各自）。
        // BallSync.Start 的隐藏依赖 Start 时序，万一失效（Instantiation 事件
        // 到达时机特殊、对象被重新激活等）这里无条件盖住。
        if (IsOnlineMultiplayer && Time.frameCount % 30 == 0)
        {
            foreach (var b in GameObject.FindGameObjectsWithTag("Ball"))
            {
                if (b == ball) continue;
                var bpv = b.GetComponent<PhotonView>();
                if (bpv != null && !bpv.IsMine && b.activeSelf)
                    b.SetActive(false);
            }
        }

        if (ball == null) return;

        // ===== 还有星星发射券 + 球几乎停稳 → 解锁下一次发射（单机/竞速统一） =====
        // ✅ !boostMode 一次性门槛：解锁一次后就不再重复进入，
        //    否则每帧 ResetTimer 会让失败检测永远无法超时（999+ 刷屏的根因）
        if (starCredits > 0 && !boostMode && !ballRb.isKinematic
            && ballRb.velocity.magnitude < slowThreshold)
        {
            boostMode = true;
            launched = false;
            FindObjectOfType<GameFailDetector>()?.ResetTimer(); // 通知失败检测器重置计时
            Debug.Log($"[SlingShot] ⭐ 球停稳 → 可再发射（剩余 {starCredits} 次，点球选方向）");
        }

        // ===== 回合门控 + 鼠标点球 =====
        if (Input.GetMouseButtonDown(0) && !isDragging && CanOperateBall)
        {
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);
            Collider2D hit = Physics2D.OverlapPoint(mousePos);

            if (hit != null && hit.gameObject == ball)
            {
                FindObjectOfType<GameFailDetector>()?.OnPlayerInteract();
                AudioManager.Instance?.PlayPull();
                StartCoroutine(DragBall());
            }
        }

        // ===== 掉出屏幕 → 失败（游戏要有结束，不能复位重来） =====
        if (!isDragging && !ballRb.isKinematic
            && ball.transform.position.y < launchPoint.y - 10f)
        {
            Debug.Log("[SlingShot] 💀 球掉出屏幕 → 游戏失败");
            FindObjectOfType<GameFailDetector>()?.ForceFail();
        }

        // ✅ 竞速模式：各自玩各自的球，无回合推进（roundOwner 不再变化）
        // 旧的"房主检测停稳→换回合"逻辑已随竞速玩法移除
    }
}
