using System.Collections;
using UnityEngine;

public class SlingShot : MonoBehaviour
{
    GameObject ball;
    Rigidbody2D m_ballRb;
    Camera cam;
    LineRenderer line;  // 新增

    public float maxStretch = 5f;  //最大拉伸长度
    public float launchForce = 10f;         //发射力
    public float minLaunchDistance = 0.5f;  //最小拉伸长度
    public int trajectoryPoints = 30;      // 弹道点数
    public float trajectoryTimeStep = 0.1f; // 每个点的时间间隔

    bool launched;

    void Start()
    {
        cam = Camera.main;
        line = GetComponent<LineRenderer>();  // 新增
        line.positionCount = trajectoryPoints; // 新增
        line.enabled = false;                  // 新增：初始隐藏

        ball = GameObject.FindGameObjectWithTag("Ball");
        if (ball != null)
        {
            m_ballRb = ball.GetComponent<Rigidbody2D>();
            m_ballRb.isKinematic = true;
            ball.transform.position = transform.position;
        }
    }

    void DrawTrajectory(Vector2 pullDirection)
    {
        if (pullDirection.magnitude < minLaunchDistance)
        {
            line.enabled = false;
            return;
        }

        line.enabled = true;

        Vector2 startPos = ball.transform.position;
        Vector2 velocity = pullDirection.normalized * pullDirection.magnitude * launchForce / m_ballRb.mass;

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * trajectoryTimeStep;
            Vector2 pos = startPos + velocity * t + 0.5f * Physics2D.gravity * t * t;
            line.SetPosition(i, pos);
        }
    }

    IEnumerator DragBall()
    {
        m_ballRb.isKinematic = true;

        while (Input.GetMouseButton(0))
        {
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 direction = mousePos - (Vector2)transform.position;

            if (direction.magnitude > maxStretch)
                direction = direction.normalized * maxStretch;

            m_ballRb.MovePosition((Vector2)transform.position + direction);

            // 画弹道线
            Vector2 pullDir = (Vector2)transform.position - (Vector2)ball.transform.position;
            DrawTrajectory(pullDir);

            yield return null;
        }

        line.enabled = false;  // 松手隐藏线

        Vector2 pullDirection = (Vector2)transform.position - (Vector2)ball.transform.position;

        if (pullDirection.magnitude < minLaunchDistance)
        {
            m_ballRb.MovePosition(transform.position);
        }
        else
        {
            m_ballRb.isKinematic = false;
            m_ballRb.velocity = Vector2.zero;
            m_ballRb.AddForce(pullDirection.normalized * pullDirection.magnitude * launchForce, ForceMode2D.Impulse);
            launched = true;
        }
    }

    void Update()
    {
        if (launched) return;

        if (Input.GetMouseButtonDown(0))
        {
            Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition);
            Collider2D hit = Physics2D.OverlapPoint(mousePos);

            if (hit != null && hit.gameObject == ball)
                StartCoroutine(DragBall());
        }
    }
}