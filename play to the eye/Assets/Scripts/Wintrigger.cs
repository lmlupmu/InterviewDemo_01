using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;



public class WinTrigger : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;
        Destroy(gameObject); // 销毁触发器，防止重复触发
        FindObjectOfType<GameFailDetector>()?.StopDetector(); // 停止失败检测
        UI.Instance?.ShowVictory();
    }
}