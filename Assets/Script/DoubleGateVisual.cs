using System.Collections;
using UnityEngine;

/// <summary>
/// 双开门视觉（表现层）：挂 gate1（石拱+左右两扇铁栅栏门叶）实例根上。
/// 只订阅 GameEvents.GateStateChanged，按 gateId 匹配后让左右铰链各向外旋转，
/// 不碰碰撞门板、不碰机关逻辑（碰撞由 DualMechanismController 统一控制）。
/// </summary>
public class DoubleGateVisual : MonoBehaviour
{
    [Tooltip("对应 DualMechanismController 的 gateId，如 G1~G5")]
    public string gateId;

    [Tooltip("左扇门叶的铰链（位于门叶外侧边缘）")]
    public Transform hingeL;
    [Tooltip("右扇门叶的铰链（位于门叶外侧边缘）")]
    public Transform hingeR;

    [Tooltip("开门旋转角度：左扇 -95°、右扇 +95°（都朝 +Z 外侧打开）")]
    public float openAngleL = -95f;
    public float openAngleR = 95f;
    public float duration = 0.12f;

    private Quaternion closedL, closedR;
    private Quaternion openedL, openedR;
    private Coroutine anim;

    void Awake()
    {
        closedL = hingeL != null ? hingeL.localRotation : Quaternion.identity;
        closedR = hingeR != null ? hingeR.localRotation : Quaternion.identity;
        openedL = closedL * Quaternion.Euler(0f, openAngleL, 0f);
        openedR = closedR * Quaternion.Euler(0f, openAngleR, 0f);
    }

    void OnEnable()
    {
        GameEvents.GateStateChanged += OnGateStateChanged;
    }

    void OnDisable()
    {
        GameEvents.GateStateChanged -= OnGateStateChanged;
        if (anim != null) StopCoroutine(anim);
    }

    void OnGateStateChanged(string id, bool open)
    {
        if (id != gateId) return;
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(RotateDoors(open));
    }

    IEnumerator RotateDoors(bool open)
    {
        Quaternion fromL = hingeL != null ? hingeL.localRotation : Quaternion.identity;
        Quaternion fromR = hingeR != null ? hingeR.localRotation : Quaternion.identity;
        Quaternion toL = open ? openedL : closedL;
        Quaternion toR = open ? openedR : closedR;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            if (hingeL != null) hingeL.localRotation = Quaternion.Slerp(fromL, toL, k);
            if (hingeR != null) hingeR.localRotation = Quaternion.Slerp(fromR, toR, k);
            yield return null;
        }
        if (hingeL != null) hingeL.localRotation = toL;
        if (hingeR != null) hingeR.localRotation = toR;
    }
}
