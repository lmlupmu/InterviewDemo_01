using UnityEngine;
using Photon.Pun;

/// <summary>
/// 胜利触发器 —— Host/Offline 触发 + PunRPC 广播给所有人
/// 
/// 为什么不在两边各自检测？
///   - 玩家2（Client）的 Ball 永远是 isKinematic=true（被同步）
///   - OnTriggerEnter2D 在 Client 那边可能因为同步帧精度漏触发
///   - 所以只有 Host/Offline 触发 → PunRPC 广播给 Client
/// </summary>
public class WinTrigger : MonoBehaviour
{
    static bool _triggered; // 全局防重复

    // ✅ 每次场景加载（触发器重新 Enable）必须重置！
    // 否则第一局通关后 _triggered 卡在 true，第二局永远弹不出胜利面板
    void OnEnable()
    {
        _triggered = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;
        if (_triggered) return;

        _triggered = true;
        Destroy(gameObject);
        FindObjectOfType<GameFailDetector>()?.StopDetector();

        BallSync bs = other.GetComponent<BallSync>();
        // 只有 Host 或 Offline 才触发（Client 不自己检测）
        if (bs == null || bs.Mode != BallSync.NetMode.Client)
        {
            // ✅ 竞速模式：各自独立玩，谁的球碰到终点谁通关 → 上报结果
            // 房主收齐双方结果后判定 raceResult → 两端 UI 显示胜负/平局
            if (PhotonNetwork.InRoom && PhotonTurnManager.Instance != null)
            {
                PhotonTurnManager.Instance.ReportRaceResult(true);
                Debug.Log("[WinTrigger] 🏁 已上报通关结果，等待对方出结果");
                return;
            }

            // ✅ UI 不存在（直接从关卡场景启动 Play）→ Additive 加载 MainMenu 补弹胜利面板
            // 不清空游戏场景；UI.Start 补弹后会自动卸载 Additive 的 MainMenu 场景
            if (UI.Instance == null)
            {
                Debug.LogWarning("[WinTrigger] ⚠️ UI 不存在 → Additive 加载 MainMenu 补弹胜利面板");
                UI.PendingVictory = true;
                UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenu", UnityEngine.SceneManagement.LoadSceneMode.Additive);
                return;
            }
            UI.Instance.ShowVictory();
        }
    }
}
