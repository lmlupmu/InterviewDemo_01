using System.Collections;
using System.Collections.Generic;



using UnityEngine;

public class SlingShot : MonoBehaviour
{
    GameObject ball;
    Rigidbody2D ballRb;
    Camera cam;
    LineRenderer line;

    public float maxStretch = 5f;
    public float launchForce = 10f;
    public float minLaunchDistance = 0.5f;
    public int trajectoryPoints = 30;
    public float trajectoryTimeStep = 0.1f;

    bool launched;
    Vector2 launchPoint;

    bool pendingBoost;
    bool boostMode;
    public float slowThreshold = 0.5f;

    void Start()
    {
        cam = Camera.main;
        line = GetComponent<LineRenderer>();
        line.positionCount = trajectoryPoints;
        line.enabled = false;

        ball = GameObject.FindGameObjectWithTag("Ball");
        if (ball != null)
        {
            ballRb = ball.GetComponent<Rigidbody2D>();
            ballRb.isKinematic = true;
            ball.transform.position = transform.position;
        }

        launchPoint = transform.position;
    }

    public void EnableSecondLaunch()
    {
        pendingBoost = true;
    }

    void DrawTrajectory(Vector2 dir)
    {
        if (dir.magnitude < minLaunchDistance)
        {
            line.enabled = false;
            return;
        }

        line.enabled = true;
        Vector2 startPos = ball.transform.position;
        Vector2 velocity = dir.normalized * launchForce / ballRb.mass;

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * trajectoryTimeStep;
            Vector2 pos = startPos + velocity * t + 0.5f * Physics2D.gravity * t * t;
            line.SetPosition(i, pos);
        }
    }

    IEnumerator DragBall()
    {
        if (boostMode)
        {
            // 方向选择模式：冻结球位，不切 kinematic
            ballRb.gravityScale = 0;
            ballRb.constraints = RigidbodyConstraints2D.FreezeAll;
        }
        else
        {
            ballRb.isKinematic = true;
        }

        while (Input.GetMouseButton(0))
        {
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);

            if (boostMode)
            {
                Vector2 dir = mousePos - (Vector2)ball.transform.position;
                if (dir.magnitude > maxStretch)
                    dir = dir.normalized * maxStretch;
                DrawTrajectory(dir);
            }
            else
            {
                Vector2 direction = mousePos - launchPoint;
                if (direction.magnitude > maxStretch)
                    direction = direction.normalized * maxStretch;
                ballRb.MovePosition(launchPoint + direction);

                Vector2 pullDir = launchPoint - (Vector2)ball.transform.position;
                DrawTrajectory(pullDir);
            }

            yield return null;
        }

        line.enabled = false;

        if (boostMode)
        {
            Vector2 launchDir = (Vector2)(cam.ScreenToWorldPoint(Input.mousePosition)) - (Vector2)ball.transform.position;
            if (launchDir.magnitude > maxStretch)
                launchDir = launchDir.normalized * maxStretch;

            ballRb.gravityScale = 1;
            ballRb.constraints = RigidbodyConstraints2D.None;
            ballRb.velocity = Vector2.zero;
            ballRb.AddForce(launchDir.normalized * launchForce, ForceMode2D.Impulse);
            launched = true;
            boostMode = false;
        }
        else
        {
            Vector2 pullDirection = launchPoint - (Vector2)ball.transform.position;

            if (pullDirection.magnitude < minLaunchDistance)
            {
                ballRb.MovePosition(launchPoint);
            }
            else
            {
                ballRb.isKinematic = false;
                ballRb.velocity = Vector2.zero;
                ballRb.AddForce(pullDirection.normalized * pullDirection.magnitude * launchForce, ForceMode2D.Impulse);
                launched = true;
            }
        }
    }

    void Update()
    {
        if (pendingBoost && ballRb.velocity.magnitude < 0.05f)
        {
            pendingBoost = false;
            boostMode = true;
            launched = false;
            FindObjectOfType<GameFailDetector>()?.ResetTimer(); // 通知失败检测器重置计时
        }

        if (launched) return;

        if (Input.GetMouseButtonDown(0))
        {
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);
            Collider2D hit = Physics2D.OverlapPoint(mousePos);

            if (hit != null && hit.gameObject == ball)
            {
                FindObjectOfType<GameFailDetector>()?.OnPlayerInteract();
                AudioManager.Instance?.PlayPull();
                StartCoroutine(DragBall());
            }
        }
    }
}