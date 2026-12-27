using UnityEngine;

// 金币脚下的地面光斑：
//  - 从金币根节点正下方 1.08m 处（根缩放 0.5 时 = 本地 2.11）得到默认落点，再向下打一条射线贴到真正的地面
//    （草地 y=0、桥面 y=2 都会自动贴；金币根节点带随机倾斜旋转，所以这里全部用世界坐标直下，不受父级旋转影响）
//  - 光斑平铺朝上，世界直径 size 米；带缓慢呼吸缩放
//  - ExecuteAlways：编辑器里也能看到位置
[ExecuteAlways]
public class CoinGlow : MonoBehaviour
{
    public float groundOffset = 0.03f;   // 离地高度（防 z-fighting）
    public Vector2 size = new Vector2(1.45f, 1.45f); // 光斑世界直径（米）
    public float pulseAmp = 0.08f;       // 呼吸幅度（±8%）
    public float pulseSpeed = 2.4f;      // 呼吸速度

    void OnEnable() { SnapToGround(); }
    void Start() { SnapToGround(); }

    void Update()
    {
        SnapToGround();
        Pulse();
    }

    public void SnapToGround()
    {
        Transform root = transform.parent != null ? transform.parent : transform;
        // 根缩放 0.5 时金币中心在离地 1.08m；按根缩放换算成世界距离，竖直向下
        float below = Mathf.Abs(root.lossyScale.y) * 2.108f;
        Vector3 basePos = root.position + Vector3.down * below;
        Vector3 target = basePos + Vector3.up * groundOffset;

        // 从默认落点上方 1.6m 向下探测，命中真实地面（忽略触发器）就用实际地面高度
        Vector3 from = basePos + Vector3.up * 1.6f;
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            target = hit.point + Vector3.up * groundOffset;

        transform.position = target;
        transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 面片法线朝上平铺
    }

    void Pulse()
    {
        float s = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmp;
        Vector3 ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        float px = Mathf.Max(0.0001f, Mathf.Abs(ps.x));
        float pz = Mathf.Max(0.0001f, Mathf.Abs(ps.z));
        // 面片世界旋转为 (90,0,0)：本地 X→世界 X，本地 Y→世界 Z
        transform.localScale = new Vector3(size.x * s / px, size.y * s / pz, 1f);
    }
}
