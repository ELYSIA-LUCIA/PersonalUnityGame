using UnityEngine;

/// <summary>
/// 地图倾斜控制器（业务层 · 数据层是 Transform）：挂在要倾斜的地图根节点（Level3Root）上。
///  - OnEnable 订阅 GameEvents.TiltButtonStepped，OnDisable 解绑（不进 Update 轮询、不引用按钮）
///  - 收到属于自己这张图的事件后：随机 8 个水平方向之一，让整张地图绕自己的中心（根节点原点=地板中心）
///    沿该方向下坡倾斜 tiltAngle 度（默认 10°）；过渡用 smoothstep 平滑旋转 tiltDuration 秒
///  - 8 方向 = 0/45/90/.../315°：下坡方向 dir = Euler(0,yaw,0)*forward，转轴 axis = up × dir
///    （绕 axis 正转 tiltAngle 后，地面法线向 dir 侧倒，即 dir 那一边下沉）
/// </summary>
public class MapTiltController : MonoBehaviour
{
    [Header("倾斜角度（度）")]
    public float tiltAngle = 10f;

    [Header("倾斜过渡时间（秒），0 = 瞬间切过去")]
    public float tiltDuration = 0.9f;

    /// <summary>最近一次选择的下坡方向（世界坐标，已单位化；未触发过为 Vector3.zero）</summary>
    public Vector3 CurrentDownhillDir { get; private set; }

    private Quaternion restRotation;     // 初始扶正姿态（世界旋转）
    private Quaternion fromRotation;     // 本次动画起点
    private Quaternion targetRotation;   // 本次动画终点
    private float animTime;
    private bool animating;
    private int lastDirIndex = -1;       // 上一次的方向序号，避免连续两次同一方向

    void Awake()
    {
        restRotation = transform.rotation;
        fromRotation = restRotation;
        targetRotation = restRotation;
    }

    void OnEnable()
    {
        GameEvents.TiltButtonStepped += HandleTiltRequested;
    }

    void OnDisable()
    {
        GameEvents.TiltButtonStepped -= HandleTiltRequested;
    }

    /// <summary>收到按钮事件：只响应 mapRoot == 自己 的那一个</summary>
    private void HandleTiltRequested(Transform mapRoot)
    {
        if (mapRoot != transform) return;

        // 8 方向随机（0..7 → 0°..315°，步进 45°），连续两次不重复
        int dirIndex;
        do { dirIndex = Random.Range(0, 8); } while (dirIndex == lastDirIndex);
        lastDirIndex = dirIndex;

        float yaw = dirIndex * 45f;
        Vector3 downhill = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;     // 下坡方向
        Vector3 axis = Vector3.Cross(Vector3.up, downhill).normalized;         // 水平转轴
        CurrentDownhillDir = downhill;

        // 以初始扶正姿态为基准倾斜：始终是相对原地板的 10°，不会越踩越歪
        targetRotation = Quaternion.AngleAxis(tiltAngle, axis) * restRotation;
        fromRotation = transform.rotation;
        animTime = 0f;
        animating = true;

        Debug.Log($"[MapTilt] {name} tilt dir={yaw}° downhill={downhill} axis={axis} angle={tiltAngle}°");
    }

    void Update()
    {
        if (!animating) return;

        if (tiltDuration <= 0.0001f)
        {
            transform.rotation = targetRotation;
            animating = false;
            return;
        }

        animTime += Time.deltaTime;
        float t = Mathf.Clamp01(animTime / tiltDuration);
        float e = t * t * (3f - 2f * t);                      // smoothstep 缓入缓出
        transform.rotation = Quaternion.Slerp(fromRotation, targetRotation, e);

        if (t >= 1f)
        {
            transform.rotation = targetRotation;
            animating = false;
        }
    }
}
