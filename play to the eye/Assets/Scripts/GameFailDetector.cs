using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameFailDetector : MonoBehaviour
{
    public float timeLimit = 8f;           // 总超时
    public float idleTimeLimit = 5f;       // 球停下后等待玩家操作的秒数
    public float stopThreshold = 0.05f;    // 速度低于此视为停止
    public float minWatchTime = 0.5f;      // 最少等待时间，避免刚发射就误判

    GameObject ball;
    Rigidbody2D ballRb;
    float timer;
    float idleTimer;
    bool watching;
    bool idle;
    bool failed;

    void Start()
    {
        ball = GameObject.FindGameObjectWithTag("Ball");
        if (ball != null) ballRb = ball.GetComponent<Rigidbody2D>();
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
        failed = true; // 标记为已结束，不再触发任何失败判定
    }

    void Update()
    {
        if (failed || ball == null) return;

        // 开始检测：球已发射
        if (!watching && !ballRb.isKinematic && ballRb.gravityScale > 0)
        {
            watching = true;
            timer = 0;
        }

        if (!watching) return;

        timer += Time.deltaTime;

        // 总超时
        if (timer >= timeLimit)
        {
            failed = true;
            UI.Instance?.ShowGameOver();
            return;
        }

        // 球还在动 → 不判定
        if (timer > minWatchTime && ballRb.velocity.magnitude < stopThreshold)
        {
            // 球停下了，进入空闲等待
            if (!idle)
            {
                idle = true;
                idleTimer = 0;
            }

            idleTimer += Time.deltaTime;

            if (idleTimer >= idleTimeLimit)
            {
                failed = true;
                UI.Instance?.ShowGameOver();
            }
        }
        else
        {
            // 球还在动，取消空闲状态
            idle = false;
            idleTimer = 0;
        }
    }
}