using UnityEngine;

/// <summary>
/// 倾斜按钮（表现层）：只做视觉呼吸/旋转，不参与任何玩法判定。
///  - 红色按钮芯：轻微上下起伏 + 呼吸缩放（像被按下去的弹性）
///  - 地面暖红光晕（叠加面片）：一大一小呼吸，远看也能一眼找到按钮
///  - 悬浮黄色菱形标记：缓慢自转 + 上下浮动，作为“可踩按钮”的高辨识度信标
/// </summary>
public class TiltButtonPulse : MonoBehaviour
{
    [Header("引用（由场景搭建脚本/Inspector 绑定）")]
    public Transform buttonCore;   // 红色按钮芯（圆柱）
    public Transform glowQuad;     // 地面叠加光晕面片
    public Transform marker;       // 悬浮信标

    [Header("节奏")]
    public float pulseSpeed = 3.2f;      // 呼吸角速度
    public float coreBreath = 0.035f;    // 按钮芯水平缩放幅度 ±3.5%
    public float coreBob = 0.025f;       // 按钮芯上下起伏（米）
    public float glowBreath = 0.12f;     // 光晕缩放幅度 ±12%
    public float markerSpin = 70f;       // 信标自转速度（度/秒）
    public float markerBob = 0.18f;      // 信标上下浮动（米）
    public float markerSpinTilt = 35f;   // 信标倾斜角（让它像菱形）

    private Vector3 coreBaseScale, coreBasePos, glowBaseScale, markerBasePos;

    void Awake()
    {
        if (buttonCore != null) { coreBaseScale = buttonCore.localScale; coreBasePos = buttonCore.localPosition; }
        if (glowQuad != null) glowBaseScale = glowQuad.localScale;
        if (marker != null) markerBasePos = marker.localPosition;
    }

    void Update()
    {
        float s = Mathf.Sin(Time.time * pulseSpeed);

        if (buttonCore != null)
        {
            // 只缩放水平方向，厚度保持不变
            buttonCore.localScale = new Vector3(
                coreBaseScale.x * (1f + coreBreath * s), coreBaseScale.y, coreBaseScale.z * (1f + coreBreath * s));
            buttonCore.localPosition = coreBasePos + Vector3.up * (coreBob * s);
        }

        if (glowQuad != null)
        {
            float g = 1f + glowBreath * Mathf.Sin(Time.time * pulseSpeed * 0.45f);
            glowQuad.localScale = new Vector3(glowBaseScale.x * g, glowBaseScale.y * g, glowBaseScale.z);
        }

        if (marker != null)
        {
            marker.localPosition = markerBasePos + Vector3.up * (markerBob * Mathf.Sin(Time.time * pulseSpeed * 0.5f));
            marker.localRotation = Quaternion.Euler(markerSpinTilt, Time.time * markerSpin, markerSpinTilt);
        }
    }
}
