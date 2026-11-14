using UnityEngine;
using Photon.Pun;

/// <summary>
/// 竞速模式 —— 各自主权物理
/// 
/// 每个玩家 Instantiate 自己的球（PhotonView 所有权归创建者）：
///   - IsMine  → Host 语义：本地模拟（发射/重力/碰撞），流式发送位置给对方
///   - !IsMine → Client 语义：观看对方球的进度（isKinematic，接收位置）
/// 场景预置的共享球由 SlingShot 在竞速模式下禁用（OwnerActorNr==0）。
/// 单机 fallback（Photon 没连）：本地模拟。
/// </summary>
[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Rigidbody2D))]
public class BallSync : MonoBehaviour, IPunObservable
{
    public enum NetMode { Offline, Host, Client } // Host=我的球, Client=对方的球
    public NetMode Mode { get; private set; } = NetMode.Offline;

    Rigidbody2D rb;
    PhotonView pv;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        pv = GetComponent<PhotonView>();

        // ===== 初始安全状态 =====
        // isKinematic=true 就足够稳住球（kinematic 刚体不受重力影响）。
        // 不能在这里设 gravityScale=0！单机模式依赖 Inspector 里的 gravityScale（=1），
        // 清零会导致发射后球失去重力直线飘走。
        rb.isKinematic = true;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0;
    }

    void Start()
    {
        // Start 比 Awake 晚一帧，让 Photon 状态（Instantiated 所有权）稳定
        if (PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InRoom)
        {
            if (pv.IsMine)
            {
                Mode = NetMode.Host;
                Debug.Log($"[BallSync] 🏁 这是我的球 (pvId={pv.ViewID})，本地模拟");
            }
            else
            {
                Mode = NetMode.Client;
                // ✅ 各自玩各自的游戏：对方的球直接隐藏（不显示、不参与本地物理）
                // 各端只看到自己的一颗球，画面和单机完全一致
                Debug.Log($"[BallSync] 🙈 对方的球 (pvId={pv.ViewID}) → 隐藏");
                gameObject.SetActive(false);
            }
        }
        else
        {
            Mode = NetMode.Offline;
            Debug.Log("[BallSync] 🎮 单机模式 — 本地模拟");
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // ✅ 各自主权：球的所有者写（对方球已隐藏不读，无副作用）
        if (stream.IsWriting)
        {
            if (!pv.IsMine) return;
            stream.SendNext((Vector2)transform.position);
            stream.SendNext(rb.velocity);
            stream.SendNext(rb.angularVelocity);
            stream.SendNext(rb.isKinematic);
        }
        else
        {
            // 隐藏的对方球不读取（SetActive(false) 后本回调不会被调用）
            if (pv.IsMine) return;
            stream.ReceiveNext();
            stream.ReceiveNext();
            stream.ReceiveNext();
            stream.ReceiveNext();
        }
    }
}
