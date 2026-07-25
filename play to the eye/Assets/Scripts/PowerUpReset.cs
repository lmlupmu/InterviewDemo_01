using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PowerUpReset : MonoBehaviour
{
    public SlingShot slingShot;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;
        slingShot.EnableSecondLaunch();
        Destroy(gameObject);
    }
}