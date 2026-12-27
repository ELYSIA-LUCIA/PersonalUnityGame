using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 双米库联动机关总控（业务层，挂 Level3Root）：
/// 只订阅 GameEvents.PressurePlateStepped，按 Inspector 配置驱动闸门 / 临时桥 / 弹板。
/// 不直接引用 MenuController 或 UI，符合三层架构事件驱动。
/// </summary>
public class DualMechanismController : MonoBehaviour
{
    [Serializable]
    public class GateConfig
    {
        public string gateId;
        [Tooltip("触发压板 ID；AND 门写法 AND:LP6|RP7（两块都踩过才开）；OR 门写法 OR:RP3|LP_Launch（任一踩过即开）")]
        public string openedByPlate;
        public Transform gatePanel;            // 门板（含 Collider）
        public float openDropY = 3.2f;         // 开门时门板下沉距离
        public float autoCloseSeconds = 0f;    // >0 表示限时门，超时自动关闭
    }

    [Serializable]
    public class BridgeConfig
    {
        public string bridgeId;
        public string openedByPlate;
        public Transform bridgePanel;          // 临时桥面（初始隐藏且无碰撞）
        public float durationSeconds = 8f;     // 桥存在时间
    }

    [Serializable]
    public class LaunchConfig
    {
        public string triggerPlate;
        public MikuPlayerController targetPlayer;  // 被弹的米库（通常是右侧同步米库）
        public Vector3 impulse = new Vector3(0f, 12f, 7f);
        public float flightDuration = 0.9f;        // 弹板飞行期间忽略同步输入的时长
        public float cooldown = 1.5f;
    }

    public GateConfig[] gates;
    public BridgeConfig[] bridges;
    public LaunchConfig[] launchers;

    [Header("金币门槛门")]
    [Tooltip("需要金币达到 target - coinGateMinus 才允许通过触发机关开启的门 ID（如 G5）")]
    public string coinGatedGateId = "G5";
    [Tooltip("比目标数少几枚时允许开门；1 表示 17/18 时可开")]
    public int coinGateMinus = 1;

    private readonly HashSet<string> pressedPlates = new HashSet<string>();
    private readonly Dictionary<Transform, Vector3> gateBasePos = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, bool> gateOpenState = new Dictionary<Transform, bool>();
    private int dualCount = 0;
    private int dualTarget = 0;
    private float lastLaunchTime = -999f;

    void Awake()
    {
        // 缓存门板初始位置，开门按相对位移下沉，避免重复叠加
        if (gates == null) return;
        for (int i = 0; i < gates.Length; i++)
        {
            if (gates[i].gatePanel != null && !gateBasePos.ContainsKey(gates[i].gatePanel))
                gateBasePos[gates[i].gatePanel] = gates[i].gatePanel.localPosition;
        }
    }

    void OnEnable()
    {
        GameEvents.PressurePlateStepped += OnPlateStepped;
        GameEvents.DualCountChanged += OnDualCountChanged;
    }

    void OnDisable()
    {
        GameEvents.PressurePlateStepped -= OnPlateStepped;
        GameEvents.DualCountChanged -= OnDualCountChanged;
        StopAllCoroutines();
    }

    // 金币数变化后再次检查门槛门：若机关已踩齐且金币刚达标，立即开门，无需玩家再踩一次
    void OnDualCountChanged(int count, int target)
    {
        dualCount = count;
        dualTarget = target;
        if (gates == null || string.IsNullOrEmpty(coinGatedGateId)) return;
        for (int i = 0; i < gates.Length; i++)
            if (gates[i].gateId == coinGatedGateId)
                OpenGateIfReady(gates[i], null);
    }

    void OnPlateStepped(string plateId)
    {
        if (string.IsNullOrEmpty(plateId)) return;
        pressedPlates.Add(plateId);
        // 诊断日志：确认压板事件已到达机关总控，便于区分「没踩到/侧别拦下」与「事件到了门不开」
        Debug.Log("GATE_EVENT " + plateId);

        if (gates != null)
            for (int i = 0; i < gates.Length; i++) HandleGate(gates[i], plateId);
        if (bridges != null)
            for (int i = 0; i < bridges.Length; i++) HandleBridge(bridges[i], plateId);
        if (launchers != null)
            for (int i = 0; i < launchers.Length; i++) HandleLaunch(launchers[i], plateId);
    }

    bool Matches(string openedBy, string plateId)
    {
        if (string.IsNullOrEmpty(openedBy)) return false;
        if (openedBy.StartsWith("AND:"))
        {
            string[] ids = openedBy.Substring(4).Split('|');
            for (int i = 0; i < ids.Length; i++)
                if (!pressedPlates.Contains(ids[i])) return false;
            return true;
        }
        if (openedBy.StartsWith("OR:"))
        {
            // 并联开门：列表中任意一块压板被踩过即满足条件（如 OR:RP3|LP_Launch）
            string[] ids = openedBy.Substring(3).Split('|');
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == plateId) return true;
            return false;
        }
        return openedBy == plateId;
    }

    void HandleGate(GateConfig cfg, string plateId)
    {
        OpenGateIfReady(cfg, plateId);
    }

    void OpenGateIfReady(GateConfig cfg, string plateId)
    {
        if (cfg.gatePanel == null || !Matches(cfg.openedByPlate, plateId)) return;
        if (gateOpenState.TryGetValue(cfg.gatePanel, out bool alreadyOpen) && alreadyOpen) return;
        // 金币门槛门：只有金币达到 target - coinGateMinus（如 17/18）才允许开门
        if (cfg.gateId == coinGatedGateId && dualTarget > 0 && dualCount < dualTarget - coinGateMinus)
        {
            Debug.Log($"GATE_LOCKED_BY_COINS {cfg.gateId} {dualCount}/{dualTarget} need>={dualTarget - coinGateMinus}");
            return;
        }

        // 立即同步生效：标记已开、关闭门板碰撞、通知表现层播放开门动画。
        // 不把这些写进协程末尾，避免协程被中断（组件禁用/重载/timeScale 变化）时
        // 门停在半路、碰撞仍启用、状态未写入，导致后续所有压板事件都失灵。
        ApplyGateState(cfg, true);
        StartCoroutine(SetGateOpen(cfg, true));
        if (cfg.autoCloseSeconds > 0f)
            StartCoroutine(AutoCloseGate(cfg, cfg.autoCloseSeconds));
    }

    // 同步应用门的逻辑状态（碰撞体 + 状态字典 + 表现层事件），不依赖协程完成
    void ApplyGateState(GateConfig cfg, bool open)
    {
        if (cfg.gatePanel == null) return;
        gateOpenState[cfg.gatePanel] = open;
        Collider c = cfg.gatePanel.GetComponent<Collider>();
        if (c != null) c.enabled = !open;
        GameEvents.RaiseGateStateChanged(cfg.gateId, open);
    }

    IEnumerator SetGateOpen(GateConfig cfg, bool open)
    {
        // 协程只负责门板平滑下沉 / 升回的视觉过渡，逻辑状态已由 ApplyGateState 同步生效
        Transform panel = cfg.gatePanel;
        if (panel == null) yield break;
        if (!gateBasePos.ContainsKey(panel)) gateBasePos[panel] = panel.localPosition;
        Vector3 basePos = gateBasePos[panel];

        Vector3 from = panel.localPosition;
        Vector3 to = open ? basePos - Vector3.up * cfg.openDropY : basePos;
        float t = 0f;
        const float duration = 0.12f;
        while (t < duration)
        {
            t += Time.deltaTime;
            panel.localPosition = Vector3.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        panel.localPosition = to;
    }

    IEnumerator AutoCloseGate(GateConfig cfg, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (cfg.gatePanel == null) yield break;
        ApplyGateState(cfg, false);
        StartCoroutine(SetGateOpen(cfg, false));
    }

    void HandleBridge(BridgeConfig cfg, string plateId)
    {
        if (cfg.bridgePanel == null || cfg.openedByPlate != plateId) return;
        StartCoroutine(SetBridgeActive(cfg, true));
        StartCoroutine(AutoCloseBridge(cfg, cfg.durationSeconds));
    }

    IEnumerator SetBridgeActive(BridgeConfig cfg, bool active)
    {
        if (cfg.bridgePanel == null) yield break;
        Collider c = cfg.bridgePanel.GetComponent<Collider>();
        Renderer r = cfg.bridgePanel.GetComponent<Renderer>();
        if (c != null) c.enabled = active;
        if (r != null) r.enabled = active;
        yield break;
    }

    IEnumerator AutoCloseBridge(BridgeConfig cfg, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        StartCoroutine(SetBridgeActive(cfg, false));
    }

    void HandleLaunch(LaunchConfig cfg, string plateId)
    {
        if (cfg.triggerPlate != plateId || cfg.targetPlayer == null) return;
        if (Time.time - lastLaunchTime < cfg.cooldown) return;
        lastLaunchTime = Time.time;
        cfg.targetPlayer.ApplyLaunch(cfg.impulse, cfg.flightDuration);
    }
}
