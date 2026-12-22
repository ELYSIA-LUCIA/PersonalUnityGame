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

    void Start()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();

        // 从父物体往下找到 enemyBody 上的碰撞体
        enemyCollider = GetComponentInChildren<Collider>();

        if (player != null)
        {
            playerCollider = player.GetComponent<Collider>();
        }
    }

    // Update is called once per frame
    void Update()
    {
        if(player != null)
            {
            navMeshAgent.SetDestination(player.position);

            // 只有两个碰撞体的世界包围盒真正重叠时才判负，差一点点没碰到不会触发
            if (enemyCollider != null && playerCollider != null &&
                enemyCollider.bounds.Intersects(playerCollider.bounds))
            {
                MenuController.Instance?.GameOver(false);
            }
            }
    }
}
