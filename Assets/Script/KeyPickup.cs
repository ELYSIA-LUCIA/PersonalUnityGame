using UnityEngine;

/// <summary>
/// 独立可拾取钥匙（与 PickUp 金币完全分离）：
/// - 拾取前以固定速率绕世界 Y 轴匀速旋转（保持物体原本的摆放朝向）
/// - 玩家碰到触发器后立刻隐藏（拾取后即消失），并广播 GameEvents.KeyPickedUp(keyId)
/// - 具体解锁什么由订阅方（Elevator / LevelManager）决定，本脚本不直接操作其他模块
/// </summary>
public class KeyPickup : MonoBehaviour
{
    [Header("钥匙标识")]
    [Tooltip("ElevatorKey = 解锁地图2电梯；PortalKey = 第2关传送门开启条件之一")]
    public string keyId = "ElevatorKey";

    [Header("旋转表现")]
    [Tooltip("绕世界 Y 轴自转速度（度/秒），与金币自转类似")]
    public float spinSpeed = 120f;

    void Update()
    {
        // 只绕世界 Y 轴转，不改物体原本的朝向/倾斜
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!gameObject.activeSelf) return;
        // 只认带 MikuPlayerController 的玩家，避免场景里其他触发器误拾取
        if (other.GetComponentInParent<MikuPlayerController>() == null) return;

        // 拾取日志：Console 输出 KEY_PICKED_UP PortalKey / KEY_PICKED_UP ElevatorKey，便于确认是哪把钥匙被拿走
        Debug.Log("KEY_PICKED_UP " + keyId);
        gameObject.SetActive(false);
        GameEvents.RaiseKeyPickedUp(keyId);
    }
}
