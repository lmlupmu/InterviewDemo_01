using UnityEngine;

/// <summary>
/// 拾取道具
/// 
/// 单机：吃到 feature_tool → 通知 SlingShot 解锁再发射（从停稳位置）
/// 联机：房主吃到 → 通知 PhotonTurnManager 计数（回合由"发射→停稳→换人"驱动）
/// 
/// feature_tool_03 = 通关触发器（Wintrigger 处理，不经过这里）
/// </summary>
public class PowerUpReset : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;

        AudioManager.Instance?.PlayStarPickup();
        Destroy(gameObject);

        // 单机：解锁二次发射（原始逻辑：EnableSecondLaunch）
        var sling = FindObjectOfType<SlingShot>();
        if (sling != null) sling.EnableSecondLaunch();

        // 联机竞速：每人玩自己的球，星星计数在各自 SlingShot 本地（上面已处理），
        // 只有旧回合制联机才需要房主计数
        var tm = PhotonTurnManager.Instance;
        if (tm != null && Photon.Pun.PhotonNetwork.IsMasterClient && !tm.IsRaceMode)
            tm.OnEatFeatureTool();
    }
}
