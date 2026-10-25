using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
public class PowerUpReset : MonoBehaviour
{
    public SlingShot slingShot;
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Ball")) return;

        AudioManager.Instance?.PlayStarPickup();

        slingShot.EnableSecondLaunch();

        Destroy(gameObject);
    }
}