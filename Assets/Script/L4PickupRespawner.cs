using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第四关道具与金币定时重排（业务层，挂 Level4Root）：
/// 每 interval 秒把「场上未拾取的金币」与「全部道具箱」重新随机分配到互不重叠、
/// 且不压在墙/木箱/石柱/树桩/石块等障碍上的位置。
/// 道具按 2x4 分区分散且彼此间距 >= itemMinSpacing；金币拾取后不复活，道具箱拾取后复活。
/// 只在第 4 关且游戏进行中计时。
/// </summary>
public class L4PickupRespawner : MonoBehaviour
{
    [Header("引用（留空自动在本关层级内查找）")]
    public Transform coinsRoot;    // L4Coins
    public Transform itemsRoot;    // L4Items
    public Transform player;       // 主控米库（用于避开玩家当前位置）

    [Header("刷新参数")]
    [Tooltip("重排间隔（秒）")]
    public float interval = 10f;
    [Tooltip("金币之间、金币与道具之间的最小水平间距（米）")]
    public float minSpacing = 2.6f;
    [Tooltip("道具与道具之间的最小水平间距（米），保证道具分散")]
    public float itemMinSpacing = 10f;
    [Tooltip("与障碍包围盒的外扩安全距离（米）")]
    public float obstaclePadding = 0.9f;
    [Tooltip("与玩家当前位置的最小水平距离（米）")]
    public float actorAvoidRadius = 2.0f;
    [Tooltip("可布置区域（世界坐标 X / Z）")]
    public Vector2 areaMin = new Vector2(101.5f, -29.5f);
    public Vector2 areaMax = new Vector2(148.0f, 16.5f);
    [Tooltip("地板高度与金币/道具的摆放高度")]
    public float floorY = 30.12f;
    public float coinY = 30.82f;
    public float itemY = 30.67f;
    [Tooltip("地图中心传送门出现区域，重排时避开")]
    public Vector2 portalCenter = new Vector2(124.81f, -6.74f);
    public float portalAvoidRadius = 2.6f;

    private float timer;
    private readonly List<Bounds> obstacleBounds = new List<Bounds>();
    private readonly List<Vector2> used = new List<Vector2>();
    private readonly List<bool> usedIsItem = new List<bool>();
    private System.Random rng;

    void Awake()
    {
        if (coinsRoot == null) coinsRoot = transform.Find("L4Coins");
        if (itemsRoot == null) itemsRoot = transform.Find("L4Items");
        if (player == null && LevelManager.Instance != null && LevelManager.Instance.player != null)
            player = LevelManager.Instance.player.transform;
        rng = new System.Random(System.Environment.TickCount);
    }

    void Update()
    {
        if (LevelManager.Instance == null || LevelManager.Instance.CurrentLevel != 3) return;
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        // unscaledDeltaTime：只受 IsPlaying 门控，不受 timeScale 影响；正常 Play 下等价于 deltaTime
        timer += Time.unscaledDeltaTime;
        if (timer < interval) return;
        timer -= interval;
        Debug.Log("L4_RESPAWN_TICK interval=" + interval);
        RespawnAll();
    }

    /// <summary>执行一次完整重排（编辑器验证脚本也可直接调用）</summary>
    public void RespawnAll()
    {
        if (coinsRoot == null || itemsRoot == null) { Debug.LogWarning("L4_RESPAWN_SKIP roots missing"); return; }
        if (rng == null) rng = new System.Random(System.Environment.TickCount);
        CollectObstacles();
        used.Clear();
        usedIsItem.Clear();

        // 道具按 2x4 分区打乱后分配，彼此至少 itemMinSpacing 米；全部复活（含已被拾取的）
        var items = new List<Transform>();
        foreach (Transform t in itemsRoot)
            if (t.GetComponent<ItemPickup>() != null) items.Add(t);
        int[] sectors = { 0, 1, 2, 3, 4, 5, 6, 7 };
        for (int i = sectors.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int tmp = sectors[i]; sectors[i] = sectors[j]; sectors[j] = tmp;
        }
        int itemsPlaced = 0;
        for (int i = 0; i < items.Count; i++)
        {
            Transform t = items[i];
            t.gameObject.SetActive(true);
            int sector = i < sectors.Length ? sectors[i] : -1;
            if (TryPickPosition(out Vector2 p, true, sector))
            {
                SetWorldPosition(t, p, itemY);
                used.Add(p); usedIsItem.Add(true);
                itemsPlaced++;
            }
        }

        // 金币后分配：已拾取（隐藏）的保持隐藏，不复活
        int coinsPlaced = 0;
        foreach (Transform t in coinsRoot)
        {
            if (t.GetComponent<Collider>() == null || !t.gameObject.activeSelf) continue;
            if (TryPickPosition(out Vector2 p, false, -1))
            {
                SetWorldPosition(t, p, coinY);
                used.Add(p); usedIsItem.Add(false);
                coinsPlaced++;
            }
        }
        Debug.Log("L4_RESPAWN_DONE items=" + itemsPlaced + "/" + items.Count + " coins=" + coinsPlaced + " used=" + used.Count);
    }

    // 同步 Transform 与 Kinematic Rigidbody，保证触发器位置立即生效
    static void SetWorldPosition(Transform t, Vector2 p, float y)
    {
        Vector3 world = new Vector3(p.x, y, p.y);
        t.position = world;
        Rigidbody rb = t.GetComponent<Rigidbody>();
        if (rb != null) rb.position = world;
    }

    // 收集本关所有非触发、非地板的碰撞体（围墙、回字形内墙、木箱、石柱、高墙、树桩、石块、敌人）
    void CollectObstacles()
    {
        obstacleBounds.Clear();
        Collider[] all = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Collider c = all[i];
            if (c == null || !c.enabled || c.isTrigger) continue;
            string n = c.gameObject.name;
            if (n == "L4HoledFloor" || n.StartsWith("Plane")) continue;
            obstacleBounds.Add(c.bounds);
        }
    }

    // 2x4 分区范围（用于道具均匀分散）
    Vector4 SectorBounds(int sector)
    {
        int col = sector % 2, row = sector / 2;
        float w = (areaMax.x - areaMin.x) / 2f;
        float h = (areaMax.y - areaMin.y) / 4f;
        return new Vector4(areaMin.x + col * w, areaMin.x + (col + 1) * w,
                           areaMin.y + row * h, areaMin.y + (row + 1) * h);
    }

    // 在场地内找一个不与其他道具/金币、障碍、玩家、传送门重叠且落在实地板上的位置
    bool TryPickPosition(out Vector2 result, bool isItem, int sector)
    {
        result = Vector2.zero;
        for (int attempt = 0; attempt < 320; attempt++)
        {
            float x, z;
            // 道具前 220 次限定在所属分区内，找不到再退回全区随机
            if (isItem && sector >= 0 && attempt < 220)
            {
                Vector4 b = SectorBounds(sector);
                x = (float)(b.x + rng.NextDouble() * (b.y - b.x));
                z = (float)(b.z + rng.NextDouble() * (b.w - b.z));
            }
            else
            {
                x = (float)(areaMin.x + rng.NextDouble() * (areaMax.x - areaMin.x));
                z = (float)(areaMin.y + rng.NextDouble() * (areaMax.y - areaMin.y));
            }
            Vector2 p = new Vector2(x, z);

            bool ok = true;
            for (int i = 0; i < used.Count; i++)
            {
                float need = (isItem && usedIsItem[i]) ? itemMinSpacing : minSpacing;
                if ((used[i] - p).sqrMagnitude < need * need) { ok = false; break; }
            }
            if (!ok) continue;

            if (player != null)
            {
                Vector2 px = new Vector2(player.position.x, player.position.z);
                if ((px - p).sqrMagnitude < actorAvoidRadius * actorAvoidRadius) continue;
            }
            if ((portalCenter - p).sqrMagnitude < portalAvoidRadius * portalAvoidRadius) continue;

            // 按水平 XZ 投影判定，避免金币悬浮在矮木箱上方时被误判为「不重叠」
            for (int i = 0; i < obstacleBounds.Count; i++)
            {
                Bounds b = obstacleBounds[i];
                if (x >= b.min.x - obstaclePadding && x <= b.max.x + obstaclePadding &&
                    z >= b.min.z - obstaclePadding && z <= b.max.z + obstaclePadding)
                { ok = false; break; }
            }
            if (!ok) continue;

            // 必须落在 L4HoledFloor 实地板上（避开洞）
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, floorY + 12f, z), Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
            bool onFloor = false;
            for (int i = 0; i < hits.Length; i++)
                if (hits[i].collider != null && hits[i].collider.gameObject.name == "L4HoledFloor") { onFloor = true; break; }
            if (!onFloor) continue;

            result = p;
            return true;
        }
        return false;
    }
}
