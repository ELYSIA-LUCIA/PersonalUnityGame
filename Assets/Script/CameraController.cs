using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 相机控制器：固定偏移跟随米库；米库被障碍物遮挡时，把挡在相机和米库之间的物体临时换成透明材质，
/// 不再遮挡后恢复原材质。只涉及相机自身逻辑，不依赖也不修改关卡/玩家/菜单。
/// </summary>
public class CameraController : MonoBehaviour
{
    public GameObject player;

    [Header("分屏视口（仅双米库关卡由 GameEvents 开启）")]
    [Tooltip("勾选后参与分屏：由 GameEvents.SplitScreenChanged 控制左/右半屏与全屏切换")]
    public bool applyViewportRect = false;
    [Tooltip("强制指定为右半屏相机（一般不勾，靠下面的自动判定即可）")]
    public bool rightHalf = false;
    [Tooltip("自动判定右半屏：没有 AudioListener 的相机视为副相机（CameraR），主相机保留 AudioListener")]
    public bool autoDetectRightHalf = true;

    // 记录当前分屏状态供中途启用的相机同步；LevelManager.Start 每次进关都会重新广播
    private static bool splitScreenActive = false;

    // 每次进入 Play 模式先复位为全屏，避免上一轮 Play 残留的分屏状态闪一帧
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetSplitStateOnPlay()
    {
        splitScreenActive = false;
    }
    private static readonly Rect FullRect = new Rect(0f, 0f, 1f, 1f);
    private static readonly Rect LeftRect = new Rect(0f, 0f, 0.5f, 1f);
    private static readonly Rect RightRect = new Rect(0.5f, 0f, 0.5f, 1f);

    void OnEnable()
    {
        GameEvents.SplitScreenChanged += OnSplitScreenChanged;
        ApplySplit(splitScreenActive);
        CollectVisualOccluders();
    }

    // 第四关纯视觉遮挡物（树篱/树/灌木/内墙与障碍视觉层均无碰撞体）：逐对象缓存，透明时按各自包围盒判定
    private Transform[] l4VisualOccluderRoots;
    private MeshRenderer[][] l4VisualOccluderRenderers;

    static bool IsUnderLevel4(Transform t)
    {
        while (t != null)
        {
            if (t.name.StartsWith("Level4Root")) return true;
            t = t.parent;
        }
        return false;
    }

    static bool IsL4VisualOccluder(string n)
    {
        return n == "Bush_2x2" || n == "QQ_Pine_A" || n == "QQ_Pine_C" || n == "QQ_Tree_B" ||
               n == "QQ_Bush_A" || n == "QQ_BushFlower" ||
               n == "OPT_WallVisual" || n == "OPT_Visual_Crate";
    }

    // 收集第二关没有碰撞体的书梯视觉层、高塔碰撞体对应的整塔视觉，以及第四关纯视觉遮挡物，只缓存一次
    void CollectVisualOccluders()
    {
        System.Collections.Generic.List<Transform> roots = new System.Collections.Generic.List<Transform>();
        System.Collections.Generic.List<Transform> l4Roots = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
        {
            string n = t.name;
            if (n.StartsWith("BookStairs")) roots.Add(t);
            else if (n.StartsWith("Tower by Anonymous"))
                towerRenderers = t.GetComponentsInChildren<MeshRenderer>(true);
            else if (IsL4VisualOccluder(n) && IsUnderLevel4(t))
                l4Roots.Add(t);
        }
        visualOccluderRoots = roots.ToArray();
        visualOccluderRenderers = new MeshRenderer[roots.Count][];
        for (int i = 0; i < roots.Count; i++)
            visualOccluderRenderers[i] = roots[i].GetComponentsInChildren<MeshRenderer>(true);

        l4VisualOccluderRoots = l4Roots.ToArray();
        l4VisualOccluderRenderers = new MeshRenderer[l4Roots.Count][];
        for (int i = 0; i < l4Roots.Count; i++)
            l4VisualOccluderRenderers[i] = l4Roots[i].GetComponentsInChildren<MeshRenderer>(true);
    }

    void OnDisable()
    {
        GameEvents.SplitScreenChanged -= OnSplitScreenChanged;
    }

    void OnSplitScreenChanged(bool enabled)
    {
        splitScreenActive = enabled;
        ApplySplit(enabled);
    }

    // 本相机是否为右半屏副相机：手动指定优先，否则按 AudioListener 自动判定
    bool IsRightHalf()
    {
        if (rightHalf) return true;
        return autoDetectRightHalf && GetComponent<AudioListener>() == null;
    }

    // 全屏时主相机占满屏幕、右相机不渲染；分屏时各占一半
    void ApplySplit(bool enabled)
    {
        if (!applyViewportRect) return;
        Camera cam = GetComponent<Camera>();
        if (cam == null) return;
        bool isRight = IsRightHalf();
        cam.rect = enabled ? (isRight ? RightRect : LeftRect) : FullRect;
        // 用 Camera.enabled 而非 SetActive，保证右相机的本组件始终能收到事件
        cam.enabled = !isRight || enabled;
    }

    [Header("遮挡物透明")]
    [Tooltip("挡视线时替换用的半透明材质（WallTransparent.mat）")]
    public Material transparentMaterial;
    [Tooltip("视线终点：米库身上要看清的位置（相对玩家脚底的偏移）")]
    public Vector3 targetOffset = new Vector3(0f, 0.7f, 0f);
    [Tooltip("探测球半径：稍微加粗，墙边缘擦到也能变透明")]
    public float probeRadius = 0.15f;

    [Header("相机相对玩家的固定偏移")]
    [Tooltip("相机位置 = 玩家位置 + 该偏移；固定值，不再于 Start 时用当前相机位置反算，避免重载场景后脚本执行顺序不同导致相机停留在错误位置（灰屏）")]
    public Vector3 followOffset = new Vector3(0f, 10.45f, -10f);

    // 当前正处于透明状态的物体 -> 它们原来的材质（恢复时用）
    private readonly Dictionary<Renderer, Material[]> occludedOriginals = new Dictionary<Renderer, Material[]>();
    // 本帧被射线打到的 Renderer 集合（复用，避免每帧 new）
    private readonly HashSet<Renderer> hitThisFrame = new HashSet<Renderer>();
    // 本帧需要恢复的 Renderer 临时列表
    private readonly List<Renderer> restoreList = new List<Renderer>();
    // 球体投射结果缓冲（复用，避免每帧 GC）
    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    // 无碰撞体的视觉遮挡物（第二关书梯）：启动时缓存一次，避免每帧全场景查找
    private Transform[] visualOccluderRoots;
    private MeshRenderer[][] visualOccluderRenderers;
    // 高塔 Collision -> 整塔视觉映射：命中 Tower_Collider 时一次透明整座塔（含尖顶）
    private MeshRenderer[] towerRenderers;

    // 不再在 Start 里反算 offset：场景重载时玩家会先被 LevelManager 传送到目标关出生点，
    // 若本脚本的 Start 在其后执行，反算得到的偏移会把相机留在旧位置，出现灰屏。
    void LateUpdate()
    {
        if (player == null) return;

        // 相机始终按固定偏移跟随玩家（与脚本执行顺序无关）
        transform.position = player.transform.position + followOffset;

        UpdateOccluders();
    }

    // 地面、隐形挡墙与楼梯斜坡碰撞体不参与遮挡透明，避免误把地板换成透明材质。
    // 只检查碰撞体自身及直接父容器，绝不向上查到 Plane/Plane 2 关卡根，
    // 否则挂在其下的墙、树篱、塔身等真正的障碍物会被一并排除。
    static bool IsIgnoredOccluder(Collider c)
    {
        Transform t = c.transform;
        for (int depth = 0; depth < 2 && t != null; depth++, t = t.parent)
        {
            string n = t.name;
            if (n.StartsWith("Plane") || n.StartsWith("HoledFloor") ||
                n.StartsWith("TiltGuard") || n == "DualDividerWall" ||
                n.StartsWith("BookStairs") || n.StartsWith("BookRampCols") ||
                n.StartsWith("Step_") || n.StartsWith("Ramp_"))
                return true;
        }
        return false;
    }

    // 线段与 AABB 是否相交（slab 法，t∈[0,1] 表示线段内）
    static bool SegmentIntersectsAABB(Vector3 a, Vector3 b, Bounds box)
    {
        Vector3 d = b - a;
        float tmin = 0f, tmax = 1f;
        for (int axis = 0; axis < 3; axis++)
        {
            float min = axis == 0 ? box.min.x : (axis == 1 ? box.min.y : box.min.z);
            float max = axis == 0 ? box.max.x : (axis == 1 ? box.max.y : box.max.z);
            float origin = axis == 0 ? a.x : (axis == 1 ? a.y : a.z);
            float delta = axis == 0 ? d.x : (axis == 1 ? d.y : d.z);
            if (Mathf.Abs(delta) < 1e-6f)
            {
                if (origin < min || origin > max) return false;
            }
            else
            {
                float t1 = (min - origin) / delta;
                float t2 = (max - origin) / delta;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t1 > tmin) tmin = t1;
                if (t2 < tmax) tmax = t2;
                if (tmin > tmax) return false;
            }
        }
        return true;
    }

    // 对无碰撞体的视觉遮挡物做线段-AABB 检测，命中则加入透明集合
    void CheckVisualOccluders(Vector3 from, Vector3 to)
    {
        if (visualOccluderRoots == null || visualOccluderRenderers == null) return;
        for (int i = 0; i < visualOccluderRoots.Length; i++)
        {
            Transform root = visualOccluderRoots[i];
            if (root == null || !root.gameObject.activeInHierarchy) continue;
            MeshRenderer[] mrs = visualOccluderRenderers[i];
            if (mrs == null || mrs.Length == 0) continue;

            // 先按整组包围盒粗筛，避免逐网格计算
            Bounds group = new Bounds();
            bool first = true;
            for (int k = 0; k < mrs.Length; k++)
            {
                if (!mrs[k].enabled || !mrs[k].gameObject.activeInHierarchy) continue;
                if (first) { group = mrs[k].bounds; first = false; }
                else group.Encapsulate(mrs[k].bounds);
            }
            if (first || !SegmentIntersectsAABB(from, to, group)) continue;

            // 书梯按整本一起透明（高塔已改走 Tower_Collider 碰撞体射线逻辑）
            for (int k = 0; k < mrs.Length; k++)
            {
                if (!mrs[k].enabled || !mrs[k].gameObject.activeInHierarchy) continue;
                hitThisFrame.Add(mrs[k]);
            }
        }

        // 第四关纯视觉遮挡物（树篱/树/灌木/内墙与障碍视觉层无碰撞体）：
        // 逐对象按自身包围盒判定，不能整组算总包围盒，否则会使全场装饰一次性透明
        if (l4VisualOccluderRoots != null && l4VisualOccluderRenderers != null)
        {
            for (int i = 0; i < l4VisualOccluderRoots.Length; i++)
            {
                Transform root = l4VisualOccluderRoots[i];
                if (root == null || !root.gameObject.activeInHierarchy) continue;
                MeshRenderer[] mrs = l4VisualOccluderRenderers[i];
                if (mrs == null || mrs.Length == 0) continue;
                Bounds group = new Bounds();
                bool first = true;
                for (int k = 0; k < mrs.Length; k++)
                {
                    if (!mrs[k].enabled || !mrs[k].gameObject.activeInHierarchy) continue;
                    if (first) { group = mrs[k].bounds; first = false; }
                    else group.Encapsulate(mrs[k].bounds);
                }
                if (first || !SegmentIntersectsAABB(from, to, group)) continue;
                for (int k = 0; k < mrs.Length; k++)
                    if (mrs[k].enabled && mrs[k].gameObject.activeInHierarchy) hitThisFrame.Add(mrs[k]);
            }
        }
    }

    // 每帧更新哪些物体挡住视线：被打到的换透明，不再被打到的恢复
    void UpdateOccluders()
    {
        hitThisFrame.Clear();

        // 从相机位置向米库身体打一个球体投射，找出中间所有障碍物
        Vector3 from = transform.position;
        Vector3 to = player.transform.position + targetOffset;
        Vector3 dir = to - from;
        float dist = dir.magnitude;

        if (dist > 0.01f)
        {
            dir /= dist;
            int hitCount = Physics.SphereCastNonAlloc(from, probeRadius, dir, hitBuffer, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider c = hitBuffer[i].collider;
                if (c == null) continue;

                // 米库自己不算遮挡物
                if (c.GetComponentInParent<MikuPlayerController>() != null) continue;
                // 敌人不算遮挡物
                if (c.GetComponentInParent<EnemyMovement>() != null) continue;
                // 地面、隐形挡墙与楼梯斜坡碰撞体不参与遮挡透明
                if (IsIgnoredOccluder(c)) continue;

                // 第二关高塔：命中塔身细柱碰撞体时，沿用「碰撞体命中 -> 视觉映射」逻辑，
                // 把整座塔（含橙色尖顶）一起纳入透明集合，避免只透明局部网格造成破碎感
                if (c.name == "Tower_Collider")
                {
                    if (towerRenderers != null)
                        for (int j = 0; j < towerRenderers.Length; j++) hitThisFrame.Add(towerRenderers[j]);
                    continue;
                }

                if (LevelManager.Instance != null && LevelManager.Instance.CurrentLevel == 3)
                {
                    // 第四关内墙/障碍的碰撞体在基础 Cube 上，石墙/木箱/石柱视觉层挂在子物体；
                    // 必须把所有子 Renderer 一并透明，否则只透明底层 Cube、视觉层仍挡视线
                    Renderer[] all = c.GetComponentsInChildren<Renderer>(true);
                    for (int j = 0; j < all.Length; j++)
                        if (all[j].enabled) hitThisFrame.Add(all[j]);
                }
                else
                {
                    // 只取碰撞体自身或其子物体的 Renderer，绝不向上找父级：
                    // 否则打到挂在空物体上的楼梯/斜坡碰撞体时，会一路找到父级地板 MeshRenderer，把整块地板变透明
                    Renderer r = c.GetComponent<Renderer>();
                    if (r == null) r = c.GetComponentInChildren<Renderer>();
                    if (r != null) hitThisFrame.Add(r);
                }

                Transform parent = c.transform.parent;
                if (parent != null)
                {
                    // 墙换成 Kenney 石造模块后，真正的石头模型是墙的同级物体（命名 KW_<墙名>_数字），
                    // 把它们也一起加入遮挡集合，这样透明效果对石墙同样生效
                    string prefix = "KW_" + c.gameObject.name + "_";
                    for (int k = 0; k < parent.childCount; k++)
                    {
                        Transform sibling = parent.GetChild(k);
                        if (!sibling.name.StartsWith(prefix)) continue;
                        Renderer[] siblings = sibling.GetComponentsInChildren<Renderer>();
                        for (int j = 0; j < siblings.Length; j++) hitThisFrame.Add(siblings[j]);
                    }

                    // 第三关废墟墙：碰撞体挂在空物体上，真正的石墙/木板视觉在同级 RuinVisual_<碰撞体名> 下；
                    // 命中墙碰撞体时把这些视觉渲染器一并纳入透明集合，否则高墙挡视线时不会变透明
                    Transform ruin = parent.Find("RuinVisual_" + c.gameObject.name);
                    if (ruin != null)
                    {
                        Renderer[] ruinRenderers = ruin.GetComponentsInChildren<Renderer>(true);
                        for (int j = 0; j < ruinRenderers.Length; j++) hitThisFrame.Add(ruinRenderers[j]);
                    }
                }
            }
        }

        // 第二关书梯视觉没有碰撞体（碰撞在隐形斜坡上），射线打不到；
        // 用视线线段与视觉包围盒做几何相交，命中则同样纳入透明集合
        CheckVisualOccluders(from, to);

        if (transparentMaterial == null) return;

        // 新被挡住的物体：缓存原材质，把它的材质临时换成透明材质
        foreach (Renderer r in hitThisFrame)
        {
            if (occludedOriginals.ContainsKey(r)) continue;

            Material[] originals = r.sharedMaterials;
            occludedOriginals[r] = originals;

            Material[] swapped = new Material[originals.Length];
            for (int i = 0; i < swapped.Length; i++) swapped[i] = transparentMaterial;
            r.sharedMaterials = swapped;
        }

        // 不再被挡的物体：恢复原来的材质
        restoreList.Clear();
        foreach (KeyValuePair<Renderer, Material[]> kv in occludedOriginals)
        {
            if (!hitThisFrame.Contains(kv.Key)) restoreList.Add(kv.Key);
        }
        for (int i = 0; i < restoreList.Count; i++)
        {
            Renderer r = restoreList[i];
            if (r != null) r.sharedMaterials = occludedOriginals[r];
            occludedOriginals.Remove(r);
        }
    }
}
