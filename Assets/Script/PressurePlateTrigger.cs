using UnityEngine;

/// <summary>
/// 双米库联动压板（业务层 · 触发）：挂在压板根物体上，带 Trigger 碰撞体。
/// 只认对应侧的米库（plateId 以 L 开头 = 左主控，以 R 开头 = 右同步），
/// 踩中后发 GameEvents.PressurePlateStepped(plateId)，不直接操作门/桥/弹板。
/// </summary>
[RequireComponent(typeof(Collider))]
public class PressurePlateTrigger : MonoBehaviour
{
    /// <summary>侧别判定方式：ByIdPrefix 按 plateId 首字母（默认）；LeftPlayer/RightPlayer 强制指定；Any 不限</summary>
    public enum SideRestriction { ByIdPrefix, LeftPlayer, RightPlayer, Any }

    [Tooltip("压板 ID，如 P1、P2、P_Launch、P6；首字母 L/R 默认决定只响应哪一侧米库")]
    public string plateId = "P1";

    [Tooltip("默认按 plateId 首字母判侧；RP7 位于左半区但保留 R 前缀（供 G5 配对），故单独设为 LeftPlayer")]
    public SideRestriction sideRestriction = SideRestriction.ByIdPrefix;

    [Tooltip("连续触发最小间隔（秒），防止一个刚体的多个碰撞体重复触发")]
    public float cooldown = 0.2f;

    private float lastTriggerTime = -999f;

    void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (Time.time - lastTriggerTime < cooldown) return;
        MikuPlayerController m = other.GetComponentInParent<MikuPlayerController>();
        if (m == null) return;

        // 左右半区各自独立：默认按 ID 前缀校验；个别板（如位于左半区的 RP7）可用 sideRestriction 覆盖
        bool onlyLeft = sideRestriction == SideRestriction.LeftPlayer ||
            (sideRestriction == SideRestriction.ByIdPrefix && plateId.StartsWith("L"));
        bool onlyRight = sideRestriction == SideRestriction.RightPlayer ||
            (sideRestriction == SideRestriction.ByIdPrefix && plateId.StartsWith("R"));
        if (onlyLeft && m.isMirror) return;
        if (onlyRight && !m.isMirror) return;

        lastTriggerTime = Time.time;
        // 诊断日志：与机关总控的 GATE_EVENT 配对，确认踩板事件确实发出
        Debug.Log("PLATE_STEP " + plateId);
        GameEvents.RaisePressurePlateStepped(plateId);
    }

    void OnDisable()
    {
        lastTriggerTime = -999f;
    }
}
