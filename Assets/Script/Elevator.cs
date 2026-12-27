using UnityEngine;

/// <summary>
/// 电梯 / 平移平台脚本：挂在带 BoxCollider + Rigidbody 的平台上。
/// 不需要额外摆端点空物体：平台在场景里摆好的位置就是起点，终点 = 起点 + moveOffset。
///   平移：moveOffset = (8, 0, 0) 表示向右平移 8（负值反向）
///   垂直：moveOffset = (0, 6, 0)
///   斜线也可以，(x, y, z) 任意组合。
/// 默认摆渡模式(autoLoop)：到端点停 waitTime 秒自动返回；
/// 关掉 autoLoop：玩家站上平台才启动，到终点返回后停在起点等人。
/// 玩家站在平台上时，脚本会把平台的位移同步加到玩家刚体上，不会滑下去。
/// </summary>
public class Elevator : MonoBehaviour
{
    [Header("运动设置")]
    [Tooltip("从起点到终点的位移（世界坐标单位）。平移填 (X, 0, Z)，垂直填 (0, Y, 0)，负值反向")]
    public Vector3 moveOffset = new Vector3(8f, 0f, 0f);
    public float speed = 3f;            // 沿路径的移动速度（米/秒）
    public float waitTime = 2f;         // 到端点后停留时间（秒）
    [Tooltip("勾上：不管有没有人，到端点停 waitTime 秒后自动返回（摆渡模式）；不勾：有人在平台上才启动")]
    public bool autoLoop = true;

    [Header("玩家")]
    public Transform player;

    [Header("钥匙解锁")]
    [Tooltip("电梯启动所需的钥匙 ID（对应 KeyPickup.keyId）；未拾取前电梯完全静止在起点")]
    public string requiredKeyId = "ElevatorKey";

    private bool keyUnlocked = false;   // 拾取到对应钥匙后由 GameEvents.KeyPickedUp 置 true

    private enum State { AtStart, Going, AtEnd, GoingBack }
    private State state = State.AtStart;

    private Rigidbody rb;
    private Rigidbody playerRb;
    private BoxCollider box;
    private Vector3 startCenter;
    private Vector3 endCenter;
    private float waitTimer;

    void OnEnable()
    {
        GameEvents.KeyPickedUp += OnKeyPickedUp;
    }

    void OnDisable()
    {
        GameEvents.KeyPickedUp -= OnKeyPickedUp;
    }

    // 只有 ID 匹配的钥匙被拾取才解锁电梯；不直接访问钥匙物体，解耦靠事件
    void OnKeyPickedUp(string keyId)
    {
        if (keyId == requiredKeyId) keyUnlocked = true;
    }

    void Start()
    {
        if (string.IsNullOrEmpty(requiredKeyId)) keyUnlocked = true;
        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        if (rb == null || box == null)
        {
            Debug.LogError("Elevator 需要 Rigidbody 和 BoxCollider");
            enabled = false;
            return;
        }

        if (player == null)
        {
            MikuPlayerController pc = FindObjectOfType<MikuPlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (player != null) playerRb = player.GetComponent<Rigidbody>();

        // 运动学刚体：只按脚本移动，不受重力影响
        rb.isKinematic = true;
        rb.useGravity = false;

        // 平台当前摆放位置 = 起点，终点 = 起点 + moveOffset
        startCenter = transform.position;
        endCenter = startCenter + moveOffset;

        state = State.AtStart;
        waitTimer = 0f;
    }

    void FixedUpdate()
    {
        // 菜单 / 暂停 / 结算时不移动
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        // 未拾取到电梯钥匙时，电梯停在原地不动
        if (!keyUnlocked) return;

        bool onBoard = PlayerOnBoard();

        switch (state)
        {
            case State.AtStart:
                // 停在起点；摆渡模式或平台上有人时出发
                if (waitTimer > 0f) { waitTimer -= Time.fixedDeltaTime; break; }
                if (autoLoop || onBoard) state = State.Going;
                break;

            case State.Going:
                if (MoveToward(endCenter, onBoard))
                {
                    state = State.AtEnd;
                    waitTimer = waitTime;
                }
                break;

            case State.AtEnd:
                if (waitTimer > 0f) { waitTimer -= Time.fixedDeltaTime; break; }
                state = State.GoingBack;
                break;

            case State.GoingBack:
                if (MoveToward(startCenter, onBoard))
                {
                    state = State.AtStart;
                    waitTimer = autoLoop ? waitTime : 0f;
                }
                break;
        }
    }

    // 朝目标中心点匀速移动；到达返回 true。玩家在平台上时同步带着走
    bool MoveToward(Vector3 target, bool onBoard)
    {
        Vector3 cur = rb.position;
        Vector3 next = Vector3.MoveTowards(cur, target, speed * Time.fixedDeltaTime);
        Vector3 delta = next - cur;

        rb.MovePosition(next);

        // 玩家脚本每帧都会把水平速度写成输入值，光靠摩擦带不动，
        // 所以这里把平台的位移直接加到玩家刚体位置上
        if (onBoard && playerRb != null)
        {
            playerRb.position += delta;
        }

        return (next - target).sqrMagnitude < 0.0001f;
    }

    // 玩家是否站在平台上：水平在平台范围内，高度贴近平台顶面
    bool PlayerOnBoard()
    {
        if (player == null) return false;
        Bounds b = box.bounds;
        Vector3 p = player.position;
        bool inXZ = p.x > b.min.x - 0.2f && p.x < b.max.x + 0.2f &&
                    p.z > b.min.z - 0.2f && p.z < b.max.z + 0.2f;
        bool nearTop = p.y > b.max.y - 0.5f && p.y < b.max.y + 1.5f;
        return inXZ && nearTop;
    }
}
