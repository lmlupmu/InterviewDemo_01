using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Wintrigger : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;
        Debug.Log("胜利！");
        // 重载当前关卡
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}