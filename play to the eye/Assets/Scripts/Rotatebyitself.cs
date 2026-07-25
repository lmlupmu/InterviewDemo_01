using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Rotatebyitself : MonoBehaviour
{

    public float speed = 100f; // 旋转速度，Inspector 里调

    void Update()
    {
        transform.Rotate(0, 0, speed * Time.deltaTime);
    }
}
