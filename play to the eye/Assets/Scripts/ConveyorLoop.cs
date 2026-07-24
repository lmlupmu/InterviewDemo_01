using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ConveyorBackForth : MonoBehaviour
{
    [Header("子方块对象")]
    public Transform targetCube;
    [Header("传送带两端局部坐标")]
    public Vector2 localStart;  // 左端起点
    public Vector2 localEnd;    // 右端终点
    [Header("移动速度")]
    public float moveSpeed = 2f;

    // 标记当前移动方向 true=向终点，false=向起点
    private bool moveTowardEnd = true;

    void Update()
    {
        Vector2 targetPoint = moveTowardEnd ? localEnd : localStart;
        Vector2 currentLocal = targetCube.localPosition;
        // 距离越近速度越慢，顺滑掉头
        float distance = Vector2.Distance(currentLocal, targetPoint);
        float smoothSpeed = moveSpeed * distance;
        Vector2 newLocalPos = Vector2.MoveTowards(currentLocal, targetPoint, smoothSpeed * Time.deltaTime);
        targetCube.localPosition = newLocalPos;

        if (distance < 0.02f)
        {
            moveTowardEnd = !moveTowardEnd;
        }
    }
}