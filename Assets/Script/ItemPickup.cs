using UnityEngine;

/// <summary>
/// 第四关道具箱（业务层 · 触发）：复用 KeyPickup 的「自转 + 拾取消失 + 发事件」范式。
/// 只广播 GameEvents.ItemPickedUp(itemId)，具体增益由 ItemBuffController 处理。
/// </summary>
public class ItemPickup : MonoBehaviour
{
    [Header("道具标识")]
    [Tooltip("Boost = 加速；Shield = 护盾；Freeze = 冰冻敌人；Magnet = 磁铁吸金币")]
    public string itemId = "Boost";

    [Header("旋转表现")]
    public float spinSpeed = 120f;

    void Update()
    {
        // 只绕世界 Y 轴转，保持道具箱原本的摆放朝向
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!gameObject.activeSelf) return;
        // 只认带 MikuPlayerController 的玩家
        if (other.GetComponentInParent<MikuPlayerController>() == null) return;

        Debug.Log("ITEM_PICKED_UP " + itemId);
        gameObject.SetActive(false);
        GameEvents.RaiseItemPickedUp(itemId);
    }
}
