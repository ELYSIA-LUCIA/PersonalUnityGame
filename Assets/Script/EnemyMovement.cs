using UnityEngine.AI;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    // Start is called before the first frame update
    public Transform player;
    private NavMeshAgent navMeshAgent;

    // 敌人碰撞体实际在子物体 enemyBody 上，这里取下来做接触判定
    private Collider enemyCollider;

    // 玩家碰撞体在 Player 物体上，取下来和敌人碰撞体做重叠判断
    private Collider playerCollider;

    // 猫猫视觉支点（enemyBody/CatPivot）：只用来做上下起伏和左右摇摆的动画，不参与移动与碰撞判定
    private Transform visualPivot;
    private Vector3 visualBasePos;
    private float bobTimer;

    // 目的地更新节流：不再每帧 SetDestination（每帧重规划会让转向突兀、像向前蹿一步），
    // 改为每隔 0.2 秒更新一次，转向平滑且省性能。初值给大，保证进游戏后第一次 Update 立即追人。
    private float destinationTimer = 999f;
    private const float DestinationInterval = 0.2f;

    // 冰冻道具状态：由 ItemBuffController 通过 GameEvents.EnemyFreezeChanged 统一设置
    private bool frozen = false;

    /// <summary>冰冻 / 恢复敌人追击；冰冻时停止寻路并跳过接触判负</summary>
    public void SetFrozen(bool value)
    {
        frozen = value;
        if (navMeshAgent != null)
            navMeshAgent.isStopped = value;
    }

    void OnEnable()
    {
        GameEvents.EnemyFreezeChanged += OnEnemyFreezeChanged;
    }

    void OnDisable()
    {
        GameEvents.EnemyFreezeChanged -= OnEnemyFreezeChanged;
    }

    void OnEnemyFreezeChanged(bool value)
    {
        SetFrozen(value);
    }

    void Start()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();

        // 从父物体往下找到 enemyBody 上的碰撞体
        enemyCollider = GetComponentInChildren<Collider>();

        if (player != null)
        {
            playerCollider = player.GetComponent<Collider>();
        }

        // 找到猫的视觉支点并记下它静止时的本地位置（没有猫模型时为空，跳过动画）
        visualPivot = transform.Find("enemyBody/CatPivot");
        if (visualPivot != null) visualBasePos = visualPivot.localPosition;

        // 兜底：如果 agent 启动时没贴到 NavMesh（比如场景加载顺序或位置有偏差），
        // 就在附近 5m 内采样最近的 NavMesh 点，把 agent Warp 上去，否则它不会追人
        if (navMeshAgent != null && !navMeshAgent.isOnNavMesh)
        {
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, 5f, NavMesh.AllAreas))
            {
                navMeshAgent.Warp(hit.position);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (frozen) return;

        // 猫猫奔跑动画：上下弹跳 + 左右摇摆 + 轻微点头（只动视觉支点，enemyBody 的 BoxCollider 不受影响）
        if (visualPivot != null)
        {
            bobTimer += Time.deltaTime * 8f;                             // 步频（放慢一点更明显）
            float bob = Mathf.Abs(Mathf.Sin(bobTimer)) * 0.16f;         // 上下：每一步弹起最多 0.16
            float roll = Mathf.Sin(bobTimer * 0.5f) * 12f;               // 左右：绕前进轴左右摇 ±12°
            float pitch = Mathf.Sin(bobTimer) * 5f;                      // 前后：轻微点头 ±5°
            visualPivot.localPosition = visualBasePos + new Vector3(0f, bob, 0f);
            visualPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        if(player != null)
            {
            // 只有 agent 真正站在 NavMesh 上才设目的地；没烘 NavMesh 的关卡（第三、四关）不再每帧报错，动画照常
            // 每 0.2 秒才更新一次目的地（每帧重规划会导致转向时速度方向突变）；目的地先钳制进本关活动范围，
            // 防止敌人追人时把半个身子压进边界墙（边界墙不在烘焙范围内，NavMesh 挡不住它）
            if (navMeshAgent != null && navMeshAgent.isOnNavMesh)
            {
                destinationTimer += Time.deltaTime;
                if (destinationTimer >= DestinationInterval)
                {
                    destinationTimer = 0f;
                    navMeshAgent.SetDestination(ClampToArena(player.position));
                }
            }

            // 只有两个碰撞体的世界包围盒真正重叠时才判负，差一点点没碰到不会触发
            if (enemyCollider != null && playerCollider != null &&
                enemyCollider.bounds.Intersects(playerCollider.bounds))
            {
                // 玩家护盾生效：不判负，把敌人沿远离玩家方向弹开一点
                MikuPlayerController pc = player.GetComponent<MikuPlayerController>();
                if (pc != null && pc.ShieldActive)
                {
                    Vector3 away = (transform.position - player.position).normalized;
                    Vector3 pushed = transform.position + away * 1.5f;
                    if (navMeshAgent != null && navMeshAgent.isOnNavMesh)
                        navMeshAgent.Warp(pushed);
                    else
                        transform.position = pushed;
                    Debug.Log("SHIELD_PUSH_ENEMY " + name);
                    return;
                }
                Debug.LogWarning($"LOSE_BY_ENEMY enemy={name} player={player.name}");
                MenuController.Instance?.GameOver(false);
            }
            }
    }

    // 把追击目的地钳制进当前关卡的活动范围（四周内缩 0.6m，约敌人半个身位）。
    // arena 尚未配置的关卡（min/max 还是 0，如第三、四关）不钳制，直接原样返回。
    private Vector3 ClampToArena(Vector3 target)
    {
        var lm = LevelManager.Instance;
        if (lm == null || lm.levels == null) return target;
        int lvl = lm.CurrentLevel;
        if (lvl < 0 || lvl >= lm.levels.Length) return target;

        Vector3 min = lm.levels[lvl].arenaMin;
        Vector3 max = lm.levels[lvl].arenaMax;
        if (max.x - min.x < 1f || max.z - min.z < 1f) return target;   // 未配置的关卡跳过

        return new Vector3(
            Mathf.Clamp(target.x, min.x + 0.6f, max.x - 0.6f),
            target.y,
            Mathf.Clamp(target.z, min.z + 0.6f, max.z - 0.6f));
    }
}
