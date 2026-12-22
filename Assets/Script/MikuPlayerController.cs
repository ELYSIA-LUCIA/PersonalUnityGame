using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// 玩家控制脚本：只负责米库的移动、转身、计分、胜负判定和动画参数。
/// 所有组件（Rigidbody / CapsuleCollider / Animator / Input / 相机 / 材质 / 骨骼映射）
/// 都需要在 Inspector 里手动配好，本脚本不会自动创建或修改任何东西。
/// </summary>
public class MikuPlayerController : MonoBehaviour
{
    [Header("移动参数")]
    public float moveSpeed = 6f;          // 水平移动速度
    public float turnSpeed = 12f;         // 转身平滑速度
    public float maxSpeed = 10f;          // 水平速度上限

    [Header("计分与 UI")]
    public int count;
    public TextMeshProUGUI countText;     // 手动拖入场景里的 Count 文本
    public int winCount = 13;             // 收集 13 个 PickUp 通关

    [Header("场地边界（与原版小球一致）")]
    public Vector3 arenaMin = new Vector3(-10.8f, -2f, -10.8f);
    public Vector3 arenaMax = new Vector3(10.8f, 5f, 10.8f);

    [Header("动画参数名")]
    public string speedParam = "Speed";   // Animator 中 Float 参数的名字

    private Rigidbody rb;
    private Animator anim;
    private Vector2 moveInput;

    void Start()
    {
        // 只读取已有组件，不会自动添加；没配就会在 Console 报错提示
        rb = GetComponent<Rigidbody>();
        anim = GetComponent<Animator>();
        count = 0;
        SetCountText();
    }

    // 输入系统回调：复用项目里原有的 Move Action（和小球同一套按键）
    void OnMove(InputValue movementValue)
    {
        moveInput = Vector2.ClampMagnitude(movementValue.Get<Vector2>(), 1f);
    }

    void SetCountText()
    {
        if (countText != null) countText.text = "Count: " + count.ToString();
        if (count >= winCount) MenuController.Instance?.GameOver(true);
    }

    private void FixedUpdate()
    {
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        // 直接设定水平速度：角色直立跑动，不会像球一样被推着滚
        Vector3 move = new Vector3(moveInput.x, 0f, moveInput.y);
        Vector3 horizontal = move * moveSpeed;
        if (horizontal.sqrMagnitude > maxSpeed * maxSpeed)
            horizontal = horizontal.normalized * maxSpeed;
        rb.velocity = new Vector3(horizontal.x, rb.velocity.y, horizontal.z);

        // 出界判负（规则与原版小球一致）
        Vector3 p = rb.position;
        if (p.x < arenaMin.x || p.x > arenaMax.x ||
            p.y < arenaMin.y || p.y > arenaMax.y ||
            p.z < arenaMin.z || p.z > arenaMax.z)
        {
            MenuController.Instance?.GameOver(false);
        }
    }

    private void Update()
    {
        // 有输入时平滑转向移动方向
        Vector3 move = new Vector3(moveInput.x, 0f, moveInput.y);
        if (move.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(move.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        // 把水平速度换算成 0~1 喂给 Animator 的 Speed 参数（驱动 Idle/Walk 切换）
        if (anim != null)
        {
            float speedRatio = new Vector3(rb.velocity.x, 0f, rb.velocity.z).magnitude / moveSpeed;
            anim.SetFloat(speedParam, Mathf.Clamp01(speedRatio));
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
        if (!collision.gameObject.CompareTag("Enemy")) return;
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;
        MenuController.Instance?.GameOver(false);
    }
}
