using UnityEngine;

/// <summary>
/// 第四关道具增益总控（业务层）：只订阅 GameEvents.ItemPickedUp / LevelChanged，
/// 通过 MikuPlayerController.ApplyBuffState 与 GameEvents.EnemyFreezeChanged 应用效果，
/// 并广播 BuffStateChanged 通知表现层刷新 HUD；不直接写任何 Text。
/// </summary>
public class ItemBuffController : MonoBehaviour
{
    [Header("增益时长与强度")]
    public float boostDuration = 5f;
    public float boostMultiplier = 1.6f;
    public float shieldDuration = 4f;
    public float freezeDuration = 4f;
    public float magnetDuration = 5f;
    public float magnetRadius = 4f;

    [Header("玩家（留空则自动取本物体上的 MikuPlayerController）")]
    public MikuPlayerController player;

    private float boostTimer, shieldTimer, freezeTimer, magnetTimer;
    private bool freezeSent;

    void OnEnable()
    {
        GameEvents.ItemPickedUp += OnItemPickedUp;
        GameEvents.LevelChanged += OnLevelChanged;
        if (player == null) player = GetComponent<MikuPlayerController>();
    }

    void OnDisable()
    {
        GameEvents.ItemPickedUp -= OnItemPickedUp;
        GameEvents.LevelChanged -= OnLevelChanged;
        ResetBuffs();
    }

    void OnLevelChanged(int level)
    {
        if (level != 3) ResetBuffs();   // 离开第四关时清空所有增益
    }

    void ResetBuffs()
    {
        boostTimer = shieldTimer = freezeTimer = magnetTimer = 0f;
        ApplyToPlayer();
        if (freezeSent) GameEvents.RaiseEnemyFreezeChanged(false);
        freezeSent = false;
        GameEvents.RaiseBuffStateChanged("", 0f);
    }

    void OnItemPickedUp(string itemId)
    {
        switch (itemId)
        {
            case "Boost":  boostTimer = boostDuration;  break;
            case "Shield": shieldTimer = shieldDuration; break;
            case "Freeze":
                freezeTimer = freezeDuration;
                freezeSent = true;
                GameEvents.RaiseEnemyFreezeChanged(true);   // 拾取瞬间立即冻结，不等下一帧
                break;
            case "Magnet": magnetTimer = magnetDuration; break;
            default: return;
        }
        ApplyToPlayer();
        RefreshHud();
    }

    void Update()
    {
        if (boostTimer > 0f) boostTimer = Mathf.Max(0f, boostTimer - Time.deltaTime);
        if (shieldTimer > 0f) shieldTimer = Mathf.Max(0f, shieldTimer - Time.deltaTime);
        if (freezeTimer > 0f) freezeTimer = Mathf.Max(0f, freezeTimer - Time.deltaTime);
        if (magnetTimer > 0f) magnetTimer = Mathf.Max(0f, magnetTimer - Time.deltaTime);

        ApplyToPlayer();
        bool freeze = freezeTimer > 0f;
        if (freeze != freezeSent)
        {
            freezeSent = freeze;
            GameEvents.RaiseEnemyFreezeChanged(freeze);
        }
        RefreshHud();
    }

    void ApplyToPlayer()
    {
        if (player != null)
            player.ApplyBuffState(boostTimer > 0f ? boostMultiplier : 1f,
                                  shieldTimer > 0f,
                                  magnetTimer > 0f ? magnetRadius : 0f);
    }

    // 四个增益各自独立计时、并行生效；HUD 同时显示全部生效道具，不再只取剩余时间最长的一个
    void RefreshHud()
    {
        var sb = new System.Text.StringBuilder();
        if (boostTimer > 0f)  sb.Append("BOOST " + boostTimer.ToString("F1") + "s\n");
        if (shieldTimer > 0f) sb.Append("SHIELD " + shieldTimer.ToString("F1") + "s\n");
        if (freezeTimer > 0f) sb.Append("FREEZE " + freezeTimer.ToString("F1") + "s\n");
        if (magnetTimer > 0f) sb.Append("MAGNET " + magnetTimer.ToString("F1") + "s\n");
        GameEvents.RaiseBuffStatesChanged(sb.ToString().TrimEnd('\n'));
        // 兼容旧事件（无单一道具概念）
        GameEvents.RaiseBuffStateChanged("", 0f);
    }
}
