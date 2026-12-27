using System;
using UnityEngine;
using TMPro;

/// <summary>
/// 关卡管理器（数组版，支持任意关数，当前 4 关）：
/// 通关 -> 本关敌人消失、打开传送门、显示提示 -> 走进传送门 -> 禁用当前层 root、启用下一层 root、传送玩家。
/// 所有引用都需要在 Inspector 里手动拖好，本脚本不会自动创建或修改任何物体。
/// </summary>
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance;

    [Serializable]
    public class LevelData
    {
        public string levelName = "第 1 关";
        public GameObject root;              // 这一层所有场景内容（地图、障碍、收集物、本关敌人等）
        public Transform spawnPoint;         // 玩家进入这一关时的出生/传送落点
        public Vector3 arenaMin = new Vector3(-10.8f, -2f, -10.8f);
        public Vector3 arenaMax = new Vector3(10.8f, 5f, 10.8f);
        public int pickUpTarget = 13;        // 本关需要的收集数
        public GameObject enemy;             // 本关敌人（可空；通关后禁用）
        public Transform portalPoint;        // 本关传送门出现的位置（可空；空则沿用 Portal 当前摆放的位置）
        public float timeLimit = 0f;         // 本关限时（秒）；0 表示不限时
    }

    [Header("关卡列表（按顺序：第 1 关 -> 最后一关）")]
    public LevelData[] levels;

    [Header("全局")]
    public GameObject portal;                // 传送门（初始隐藏，通关后启用）
    [Tooltip("第四关专用：金币集齐后在地图中心出现的胜利传送门（触碰后才结算胜利）")]
    public GameObject l4WinPortal;           // 第四关中心传送门（初始隐藏）
    public TextMeshProUGUI hintText;         // 提示文本（初始隐藏）
    public TextMeshProUGUI timerText;        // 倒计时文本（仅限时关卡显示）
    public MikuPlayerController player;      // 拖挂有 MikuPlayerController 的 MikuQ

    [Header("双米库同步（第3关草稿）")]
    [Tooltip("开启后由本脚本汇总左右两个米库吃到的金币，达到目标数才开传送门")]
    public bool dualMode = false;
    [Tooltip("右侧同步米库（订阅主控移动速度，不读输入）")]
    public MikuPlayerController mirrorPlayer;
    [Tooltip("右侧同步米库的出生点（进关/切关时与主控一起传送）")]
    public Transform mirrorSpawnPoint;
    [Tooltip("启用双米库汇总的关卡下标（0=第1关，2=第3关）")]
    public int dualLevelIndex = 2;

    [Header("钥匙开门条件")]
    [Tooltip("需要钥匙才能开传送门的关卡下标（1=第2关）")]
    public int keyRequiredLevelIndex = 1;
    [Tooltip("该关传送门所需的钥匙 ID（对应 KeyPickup.keyId）")]
    public string requiredPortalKeyId = "PortalKey";

    public int CurrentLevel { get; private set; } = 0;   // 数组下标，0 = 第一关

    [Header("调试：一进 Play 直接跳到指定关")]
    [Tooltip("0 = 正常从第一关开始；填 3 = 一进 Play 直接测第四关（仅调试用，交付前改回 0）")]
    public int debugStartLevel = 0;

    /// <summary>
    /// 重载场景后要进入的关卡下标（中立 GameFlow 状态，不依赖实例）。
    /// -1 表示没有待跳转；MenuController.RestartGame 在 LoadScene 前写入 CurrentLevel，Start 读取后复位为 -1。
    /// 用 -1 而不是 0 作哨兵，避免「Restart 第一关」与「无待跳转」混淆、被 debugStartLevel 覆盖。
    /// </summary>
    public static int pendingStartLevel = -1;

    private bool portalUnlocked = false;
    private float timeRemaining = 0f;        // 当前关卡剩余时间
    private bool timerRunning = false;       // 倒计时是否在走
    private int dualCount = 0;               // 双米库模式下两边金币的合计
    private bool portalKeyCollected = false; // 第2关传送门钥匙是否已拾取

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        GameEvents.CoinPickedUp += HandleCoinPickedUp;
        GameEvents.KeyPickedUp += HandleKeyPickedUp;
    }

    void OnDisable()
    {
        GameEvents.CoinPickedUp -= HandleCoinPickedUp;
        GameEvents.KeyPickedUp -= HandleKeyPickedUp;
    }

    // 拾取到传送门钥匙先做标记，再与金币数一起验证是否可开门
    void HandleKeyPickedUp(string keyId)
    {
        if (keyId != requiredPortalKeyId) return;
        portalKeyCollected = true;
        CheckPortalUnlock();
    }

    // 第2关双条件：钥匙已拾取 + 金币已集齐；任一不满足都不开传送门
    void CheckPortalUnlock()
    {
        if (CurrentLevel != keyRequiredLevelIndex || !portalKeyCollected) return;
        if (player != null && levels != null && CurrentLevel < levels.Length &&
            player.count >= levels[CurrentLevel].pickUpTarget)
            OnLevelCleared();
    }

    // 任一米库吃到金币都汇到这里，计数达标才调用 OnLevelCleared（走原有的开传送门/结算流程）
    void HandleCoinPickedUp()
    {
        if (!dualMode || CurrentLevel != dualLevelIndex || levels == null ||
            CurrentLevel < 0 || CurrentLevel >= levels.Length) return;
        dualCount++;
        int target = levels[CurrentLevel].pickUpTarget;
        GameEvents.RaiseDualCountChanged(dualCount, target);
        if (dualCount >= target) OnLevelCleared();
    }

    // 把指定米库的刚体和 Transform 一起传送到出生点并清零速度
    static void TeleportPlayer(MikuPlayerController target, Transform spawnPoint)
    {
        if (target == null || spawnPoint == null) return;
        Rigidbody rb = target.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.position = spawnPoint.position;
        }
        target.transform.position = spawnPoint.position;
    }

    void Start()
    {
        if (levels == null || levels.Length == 0) return;

        // 优先走 Restart 记下的关号；没有待跳转时用 debugStartLevel（0 = 正常第一关，3 = 直达第四关）
        int requested = pendingStartLevel >= 0 ? pendingStartLevel : debugStartLevel;
        int start = Mathf.Clamp(requested, 0, levels.Length - 1);
        pendingStartLevel = -1;
        CurrentLevel = start;   // EnemyMovement.ClampToArena 等会读取当前关号
        portalKeyCollected = false;   // 场景重载后钥匙重新出现，标记复位

        // 只激活目标关的 root，其余全部禁用
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i].root != null)
                levels[i].root.SetActive(i == start);
        }

        if (portal != null) portal.SetActive(false);
        if (l4WinPortal != null) l4WinPortal.SetActive(false);
        if (hintText != null) hintText.gameObject.SetActive(false);

        // 同步目标关的目标数和场地边界，并把玩家传到该关出生点
        ApplyLevelToPlayer(start);
        GameEvents.RaiseLevelChanged(start);
        TeleportPlayer(player, levels[start].spawnPoint);
        bool dualHere = dualMode && start == dualLevelIndex;
        GameEvents.RaiseSplitScreenChanged(dualHere);   // 只有双米库关卡才切左右分屏
        if (mirrorPlayer != null) mirrorPlayer.gameObject.SetActive(dualHere);
        if (dualHere)
        {
            // 双米库：重置合计计数、广播给 HUD，并把同步米库传到自己的出生点
            dualCount = 0;
            GameEvents.RaiseDualCountChanged(dualCount, levels[start].pickUpTarget);
            TeleportPlayer(mirrorPlayer, mirrorSpawnPoint);
        }

        // 按目标关的 timeLimit 决定是否显示倒计时
        StartTimerForLevel(start);
    }

    void Update()
    {
        if (!timerRunning) return;

        // 菜单 / 暂停 / 结算阶段停表，避免在 UI 界面里扣时间
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying) return;

        timeRemaining -= Time.deltaTime;
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            timerRunning = false;
            UpdateTimerText();
            // 超时判负（和出界、被敌人碰到同一条失败路径）
            Debug.LogWarning($"LOSE_BY_TIMEOUT level={CurrentLevel}");
            MenuController.Instance?.GameOver(false);
            return;
        }
        UpdateTimerText();
    }

    // 进入某一关时初始化倒计时：timeLimit <= 0 则隐藏计时文本、不走表
    void StartTimerForLevel(int index)
    {
        if (levels == null || index < 0 || index >= levels.Length) return;

        timeRemaining = levels[index].timeLimit;
        timerRunning = timeRemaining > 0f;

        if (timerText != null)
        {
            timerText.gameObject.SetActive(timerRunning);
            if (timerRunning) UpdateTimerText();
        }
    }

    // 停止并隐藏倒计时（通关 / 超时后调用）
    void StopTimer()
    {
        timerRunning = false;
        if (timerText != null) timerText.gameObject.SetActive(false);
    }

    // 把剩余时间显示成 "Time: 60s"，最后 10 秒变红
    void UpdateTimerText()
    {
        if (timerText == null) return;
        timerText.text = "Time: " + Mathf.CeilToInt(timeRemaining) + "s";
        timerText.color = timeRemaining <= 10f ? Color.red : Color.white;
    }

    // 把某一关的目标数和边界写到玩家控制器上
    void ApplyLevelToPlayer(int index)
    {
        if (player == null || levels == null || index < 0 || index >= levels.Length) return;
        LevelData lv = levels[index];
        player.winCount = lv.pickUpTarget;
        player.arenaMin = lv.arenaMin;
        player.arenaMax = lv.arenaMax;
        // 目标数写入后立即刷新 HUD，让每关开局就显示「Count: 0 / 目标」
        player.SetCountText();
    }

    /// <summary>由 MikuPlayerController 在收集满时调用</summary>
    public void OnLevelCleared()
    {
        if (portalUnlocked) return;
        // 需要钥匙的关卡：金币集齐但钥匙未拾取时，不允许开传送门
        if (CurrentLevel == keyRequiredLevelIndex && !portalKeyCollected) return;
        if (levels == null || levels.Length == 0)
        {
            MenuController.Instance?.GameOver(true);
            return;
        }
        portalUnlocked = true;

        // 通关后立即停表，不再扣时间
        StopTimer();

        LevelData cur = levels[CurrentLevel];
        // 前 3 关通关后本关敌人消失；第四关金币集齐后敌人继续追击，只有玩家安全到达中心传送门才算胜利
        if (CurrentLevel < levels.Length - 1 && cur.enemy != null)
            cur.enemy.SetActive(false);

        // 最后一关（第四关）：金币集齐不直接结算，显示地图中心传送门，触碰后才胜利
        if (CurrentLevel >= levels.Length - 1)
        {
            if (l4WinPortal != null) l4WinPortal.SetActive(true);
            if (hintText != null)
            {
                hintText.gameObject.SetActive(true);
                hintText.text = "All coins collected! Reach the house in the center!";
            }
            return;
        }

        // 还有下一关：把传送门放到本关指定位置并打开，显示提示
        if (portal != null)
        {
            if (cur.portalPoint != null) portal.transform.position = cur.portalPoint.position;
            portal.SetActive(true);
        }
        if (hintText != null)
        {
            hintText.gameObject.SetActive(true);
            // 提示文本用英文：TMP 默认字体没有中文字形，中文会显示成方块
            hintText.text = "Level clear! Go into the house for Level " + (CurrentLevel + 2);
        }
    }

    /// <summary>由传送门上的 PortalTrigger 调用</summary>
    public void EnterPortal()
    {
        if (!portalUnlocked) return;
        if (levels == null || CurrentLevel >= levels.Length - 1) return;
        portalUnlocked = false;

        LevelData cur = levels[CurrentLevel];
        int next = CurrentLevel + 1;
        LevelData nxt = levels[next];

        // 禁用当前层，启用下一层
        if (cur.root != null) cur.root.SetActive(false);
        if (nxt.root != null) nxt.root.SetActive(true);
        CurrentLevel = next;
        portalKeyCollected = false;   // 进新关时钥匙标记复位

        // 应用新关卡的目标数和边界，重置收集计数
        ApplyLevelToPlayer(CurrentLevel);
        GameEvents.RaiseLevelChanged(CurrentLevel);
        if (player != null) player.ResetLevel(nxt.pickUpTarget);

        // 玩家传送到下一关出生点并清空速度
        TeleportPlayer(player, nxt.spawnPoint);
        bool dualHere = dualMode && CurrentLevel == dualLevelIndex;
        GameEvents.RaiseSplitScreenChanged(dualHere);   // 离开/进入双米库关卡时切换分屏
        if (mirrorPlayer != null) mirrorPlayer.gameObject.SetActive(dualHere);
        if (dualHere)
        {
            dualCount = 0;
            GameEvents.RaiseDualCountChanged(dualCount, nxt.pickUpTarget);
            TeleportPlayer(mirrorPlayer, mirrorSpawnPoint);
        }

        if (portal != null) portal.SetActive(false);
        if (l4WinPortal != null) l4WinPortal.SetActive(false);
        if (hintText != null) hintText.gameObject.SetActive(false);

        // 进入下一关后按该关 timeLimit 启动（或隐藏）倒计时
        StartTimerForLevel(CurrentLevel);
    }
}
