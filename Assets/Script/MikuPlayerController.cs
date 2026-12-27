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

    [Header("双米库同步（第3关草稿，关闭时保持原有单米库逻辑）")]
    [Tooltip("开启后：主控广播移动速度与金币拾取，计数由 LevelManager 汇总")]
    public bool dualMode = false;
    [Tooltip("true = 右侧同步米库，不读输入，订阅主控的移动速度并复现")]
    public bool isMirror = false;

    private Rigidbody rb;
    private Animator anim;
    private Vector2 moveInput;
    private Vector3 syncedVelocity;       // 同步米库收到的期望水平速度
    private float airLaunchTimer;         // 弹板飞行剩余时间
    private Vector3 airLaunchVelocity;    // 弹板赋予的水平飞行速度

    // 第四关道具增益状态（由 ItemBuffController 统一设置，默认无增益，不影响前 3 关）
    private float speedMultiplier = 1f;
    private bool shieldActive = false;
    private float magnetRadius = 0f;

    /// <summary>护盾是否生效（供 EnemyMovement 在接触时判断是否免死）</summary>
    public bool ShieldActive => shieldActive;

    /// <summary>由 ItemBuffController 设置道具增益：速度倍率 / 护盾 / 磁铁半径</summary>
    public void ApplyBuffState(float speedMul, bool shield, float magnet)
    {
        speedMultiplier = speedMul;
        shieldActive = shield;
        magnetRadius = magnet;
    }

    /// <summary>由弹板机关调用：给米库一次向上弹跳 + 水平冲量，短时间内忽略同步输入</summary>
    public void ApplyLaunch(Vector3 impulse, float duration)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb == null) return;
        airLaunchTimer = duration;
        airLaunchVelocity = new Vector3(impulse.x, 0f, impulse.z);
        rb.velocity = impulse;
    }

    // 双米库逻辑只在指定关生效：即使场景里主控的 dualMode 勾着，第1/2/4关也自动走原单米库计分逻辑
    bool DualActive => dualMode && LevelManager.Instance != null &&
                       LevelManager.Instance.CurrentLevel == LevelManager.Instance.dualLevelIndex;

    void OnEnable()
    {
        // 事件订阅按 OnEnable 绑定 / OnDisable 解绑，避免场景重载后静态事件残留
        GameEvents.MoveVelocity += OnMoveVelocity;
    }

    void OnDisable()
    {
        GameEvents.MoveVelocity -= OnMoveVelocity;
    }

    // 只接收速度，不直接改 Rigidbody：真正施力统一放在 FixedUpdate 里，保持物理时序一致
    void OnMoveVelocity(Vector3 velocity)
    {
        if (DualActive && isMirror) syncedVelocity = velocity;
    }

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

    public void SetCountText()
    {
        // 所有关卡统一显示「当前 / 目标」格式，与第三关 DualCountHud 一致
        if (countText != null) countText.text = "Count: " + count + " / " + winCount;
        if (count >= winCount)
        {
            // 有 LevelManager 就交给它处理（第一关开传送门，最后一关才结算）
            if (LevelManager.Instance != null) LevelManager.Instance.OnLevelCleared();
            else MenuController.Instance?.GameOver(true);
        }
    }

    /// <summary>切换关卡时由 LevelManager 调用：清空计数并设置新目标</summary>
    public void ResetLevel(int targetCount)
    {
        count = 0;
        winCount = targetCount;
        // 双米库关的 HUD 由 DualCountHud 订阅汇总事件刷新，这里不再写 Text
        if (!DualActive) SetCountText();
    }

    private void FixedUpdate()
    {
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb == null) return;

        bool dualHere = DualActive;

        // 直接设定水平速度：角色直立跑动，不会像球一样被推着滚
        Vector3 horizontal;
        if (dualHere && isMirror)
        {
            // 同步米库：复现主控米库的输入速度，Y 方向留给重力；
            // 各自受各自地图碰撞约束，允许靠撞墙错位分头到达不同位置
            horizontal = syncedVelocity;
        }
        else
        {
            Vector3 move = new Vector3(moveInput.x, 0f, moveInput.y);
            horizontal = move * moveSpeed * speedMultiplier;
            if (horizontal.sqrMagnitude > maxSpeed * maxSpeed)
                horizontal = horizontal.normalized * maxSpeed;
            if (dualHere)
                GameEvents.RaiseMoveVelocity(horizontal);   // 主控广播期望水平速度给同步米库
        }

        // 弹板飞行期间强制保持冲量水平速度（Y 由重力自然变化），结束后恢复同步/输入控制
        if (airLaunchTimer > 0f)
        {
            airLaunchTimer -= Time.fixedDeltaTime;
            horizontal = airLaunchVelocity;
        }

        rb.velocity = new Vector3(horizontal.x, rb.velocity.y, horizontal.z);

        // 出界判负（规则与原版小球一致）
        Vector3 p = rb.position;
        if (DualActive && isMirror)
        {
            // 右侧同步米库只判 y 掉出地板下限：其 arena 的 x/z 仅覆盖右半区中部，
            // 开放水平判负会误杀在南北两端合法活动的米库；水平范围由右区实体墙与分界墙约束
            if (p.y < arenaMin.y)
            {
                Debug.LogWarning($"LOSE_BY_MIRROR_FALL {name} pos={p} minY={arenaMin.y}");
                MenuController.Instance?.GameOver(false);
            }
        }
        else if (p.x < arenaMin.x || p.x > arenaMax.x ||
                 p.y < arenaMin.y || p.y > arenaMax.y ||
                 p.z < arenaMin.z || p.z > arenaMax.z)
        {
            Debug.LogWarning($"LOSE_BY_OUT_OF_BOUNDS {name} pos={p} arenaMin={arenaMin} arenaMax={arenaMax}");
            MenuController.Instance?.GameOver(false);
        }
    }

    private void Update()
    {
        // 有输入时平滑转向移动方向：同步米库按复现的速度转向，其余按自身输入转向
        Vector3 move = (DualActive && isMirror)
            ? new Vector3(syncedVelocity.x, 0f, syncedVelocity.z)
            : new Vector3(moveInput.x, 0f, moveInput.y);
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

        // 磁铁道具：吸附半径内的金币并直接计入本关收集数
        if (magnetRadius > 0f && !DualActive)
        {
            GameObject[] coins = GameObject.FindGameObjectsWithTag("PickUp");
            float r2 = magnetRadius * magnetRadius;
            for (int i = 0; i < coins.Length; i++)
            {
                GameObject coin = coins[i];
                if (!coin.activeSelf) continue;
                Vector3 d = coin.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > r2) continue;
                coin.SetActive(false);
                count += 1;
                SetCountText();
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PickUp"))
        {
            other.gameObject.SetActive(false);
            // 所有关卡拾取金币都广播事件，供表现层播放拾取音效；
            // LevelManager 只在双米库关汇总计数，普通关不会受影响
            GameEvents.RaiseCoinPickedUp();
            if (!DualActive)
            {
                // 普通关：沿用原有单米库计分与通关判定
                count += 1;
                SetCountText();
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!collision.gameObject.CompareTag("Enemy")) return;
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;
        // 护盾生效时碰到敌人不判负，改由 EnemyMovement 把敌人弹开
        if (shieldActive)
        {
            Debug.Log("SHIELD_BLOCK_ENEMY " + collision.gameObject.name);
            return;
        }
        MenuController.Instance?.GameOver(false);
    }
}
