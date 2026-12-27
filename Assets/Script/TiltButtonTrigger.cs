using UnityEngine;

/// <summary>
/// 倾斜按钮（业务层 · 触发）：挂在按钮根物体上，带一个 Trigger 碰撞体。
/// 玩家（带 MikuPlayerController 的刚体）踩进来时 → 通过 GameEvents.RaiseTiltButtonStepped(mapRoot) 发出事件，
/// 不直接调用 MapTiltController（低层不访问高层，同层用事件通信）。
/// 按钮外观/呼吸动画在 TiltButtonPulse（表现层）；倾斜逻辑在 MapTiltController（业务层）。
/// </summary>
[RequireComponent(typeof(Collider))]
public class TiltButtonTrigger : MonoBehaviour
{
    [Header("要倾斜的地图根节点（拖 Level3Root）")]
    public Transform mapRoot;

    [Header("连续触发的最小间隔（秒）：防止一个刚体的多个碰撞体重复触发")]
    public float cooldown = 1.2f;

    private float lastTriggerTime = -999f;

    void Reset()
    {
        // 加脚本时自动把碰撞体设成触发器
        var c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (Time.time - lastTriggerTime < cooldown) return;

        // 只认玩家：米库的碰撞体挂在本体或子物体上，用父级查找更稳
        if (other.GetComponentInParent<MikuPlayerController>() == null) return;

        lastTriggerTime = Time.time;
        Transform target = mapRoot != null ? mapRoot : transform.root;
        GameEvents.RaiseTiltButtonStepped(target);
    }

    void OnDisable()
    {
        lastTriggerTime = -999f;
    }
}
