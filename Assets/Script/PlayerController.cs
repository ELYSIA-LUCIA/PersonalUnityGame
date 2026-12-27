using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerController : MonoBehaviour
{
    public float speed = 0;
    private Rigidbody rb;

    // 缓存输入向量，先做长度限制，避免斜向输入变成根号 2 倍速度
    private Vector2 moveInput;

    private int count;
    public TextMeshProUGUI countText;

    [Header("边界与速度")]
    // 水平方向最大速度，防止无限加速后撞穿墙
    public float maxSpeed = 10f;

    // 场地允许的最小坐标为10.8f，球穿墙或翻墙后能及时判负
    public Vector3 arenaMin = new Vector3(-10.8f, -2f, -10.8f);
    public Vector3 arenaMax = new Vector3(10.8f, 5f, 10.8f);


    void Start()
    {
        rb = GetComponent<Rigidbody>();

        // 连续碰撞检测：高速移动时也能检测到薄墙，避免穿墙出界
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // 插值：让物理位置在渲染帧之间过渡，画面跟随更平滑
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // 线性阻力：松开按键后小球能自然减速，不会一直滑
        rb.drag = 0.6f;

        count = 0;
        SetCountText();
    }

    void OnMove(InputValue movementValue)
    {
        Vector2 raw = movementValue.Get<Vector2>();

        // 把输入长度限制在 1 以内，避免斜向移动更快
        moveInput = Vector2.ClampMagnitude(raw, 1f);
    }

    void SetCountText()
    {
        countText.text = "Count: " + count.ToString();
        if (count >= 13)
        {
            MenuController.Instance.GameOver(true);
        }
    }

    private void FixedUpdate()
    {
        // 菜单、暂停、结算阶段不施力，避免小球乱动
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        Vector3 movement = new Vector3(moveInput.x, 0.0f, moveInput.y);

        // 用加速度模式施力，受力与质量无关，油门响应更一致
        rb.AddForce(movement * speed, ForceMode.Acceleration);

        // 只取水平速度，Y 方向留给重力，不参与限速判断
        Vector3 horizontalVelocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);

        // 超过最大速度时按比例压回，防止越跑越快撞穿墙
        if (horizontalVelocity.sqrMagnitude > maxSpeed * maxSpeed)
        {
            horizontalVelocity = horizontalVelocity.normalized * maxSpeed;
            rb.velocity = new Vector3(horizontalVelocity.x, rb.velocity.y, horizontalVelocity.z);
        }

        Vector3 p = rb.position;

        // 球心跑出场地范围就直接判负，解决“出界但不失败”，也覆盖翻墙出去的情况
        if (p.x < arenaMin.x || p.x > arenaMax.x ||
            p.y < arenaMin.y || p.y > arenaMax.y ||
            p.z < arenaMin.z || p.z > arenaMax.z)
        {
            Debug.LogWarning($"LOSE_BY_OLD_PLAYER_BOUNDS {name} pos={p} arenaMin={arenaMin} arenaMax={arenaMax}");
            MenuController.Instance?.GameOver(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PickUp"))
        {
            other.gameObject.SetActive(false);
            count += 1;
            SetCountText();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        // 只处理标记为 Enemy 的碰撞体（实际是子物体 enemyBody）
        if (!collision.gameObject.CompareTag("Enemy")) return;

        // 只有在游戏进行中才判负，避免菜单/结算阶段误触发
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        MenuController.Instance?.GameOver(false);
    }

    // Update is called once per frame
    void Update()
    {

    }
}
