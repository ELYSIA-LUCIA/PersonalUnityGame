using System;
using UnityEngine;

/// <summary>
/// 事件层（三层架构 / 方案 B）：业务层与表现层之间只通过这里广播，互不直接引用。
/// 订阅方在 OnEnable 绑定、OnDisable 解绑，避免场景重载后静态事件残留或重复触发。
/// </summary>
public static class GameEvents
{
    /// <summary>
    /// 玩家踩中倾斜按钮。参数 = 要倾斜的地图根节点（如 Level3Root），
    /// 地图根上的 MapTiltController 只响应 mapRoot == 自己 的事件。
    /// </summary>
    public static event Action<Transform> TiltButtonStepped;

    /// <summary>由按钮触发器调用：通知对应地图根节点执行一次随机倾斜</summary>
    public static void RaiseTiltButtonStepped(Transform mapRoot)
    {
        TiltButtonStepped?.Invoke(mapRoot);
    }

    /// <summary>
    /// 双米库同步：主控米库每 FixedUpdate 广播期望的水平速度 (x,0,z)，
    /// 同步米库订阅后以相同速度移动，各自受各自地图碰撞约束（同步输入方向，不做坐标硬绑定）。
    /// </summary>
    public static event Action<Vector3> MoveVelocity;

    public static void RaiseMoveVelocity(Vector3 velocity)
    {
        MoveVelocity?.Invoke(velocity);
    }

    /// <summary>双米库同步：任一米库吃到金币时发出，由 LevelManager 统一汇总计数</summary>
    public static event Action CoinPickedUp;

    public static void RaiseCoinPickedUp()
    {
        CoinPickedUp?.Invoke();
    }

    /// <summary>双米库同步：汇总计数变化 (当前总数, 目标数)，表现层订阅刷新 HUD</summary>
    public static event Action<int, int> DualCountChanged;

    public static void RaiseDualCountChanged(int count, int target)
    {
        DualCountChanged?.Invoke(count, target);
    }

    /// <summary>
    /// 分屏开关：true = 左右半屏双相机（仅双米库关卡），false = 全屏单相机。
    /// 由 LevelManager 在进关时广播，相机控制器订阅后调整 rect 与右相机启用状态。
    /// </summary>
    public static event Action<bool> SplitScreenChanged;

    public static void RaiseSplitScreenChanged(bool enabled)
    {
        SplitScreenChanged?.Invoke(enabled);
    }

    /// <summary>双米库联动机关：踩中压板，参数 = 压板 ID（如 P1, P6, P_Launch）</summary>
    public static event Action<string> PressurePlateStepped;

    public static void RaisePressurePlateStepped(string plateId)
    {
        PressurePlateStepped?.Invoke(plateId);
    }

    /// <summary>闸门开关状态变化 (gateId, open)：业务层驱动碰撞门板，表现层订阅播放开门动画</summary>
    public static event Action<string, bool> GateStateChanged;

    public static void RaiseGateStateChanged(string gateId, bool open)
    {
        GateStateChanged?.Invoke(gateId, open);
    }

    /// <summary>钥匙拾取（独立于 PickUp 金币）：参数 = 钥匙 ID（ElevatorKey / PortalKey）。
    /// 由挂在钥匙上的 KeyPickup 在拾取后发出，Elevator 与 LevelManager 订阅。</summary>
    public static event Action<string> KeyPickedUp;

    public static void RaiseKeyPickedUp(string keyId)
    {
        KeyPickedUp?.Invoke(keyId);
    }

    /// <summary>关卡切换 (levelIndex)：由 LevelManager 在进关/切关时广播，表现层据此显示/复位关卡 HUD</summary>
    public static event Action<int> LevelChanged;

    public static void RaiseLevelChanged(int levelIndex)
    {
        LevelChanged?.Invoke(levelIndex);
    }

    /// <summary>第四关道具拾取：参数 = 道具 ID（Boost / Shield / Freeze / Magnet）</summary>
    public static event Action<string> ItemPickedUp;

    public static void RaiseItemPickedUp(string itemId)
    {
        ItemPickedUp?.Invoke(itemId);
    }

    /// <summary>道具增益状态变化 (itemId, remainingSeconds)：remaining <= 0 表示结束，表现层订阅刷新 HUD</summary>
    public static event Action<string, float> BuffStateChanged;

    public static void RaiseBuffStateChanged(string itemId, float remaining)
    {
        BuffStateChanged?.Invoke(itemId, remaining);
    }

    /// <summary>第四关全部并行生效道具的文本（多行，供 HUD 同时显示所有独立增益）</summary>
    public static event Action<string> BuffStatesChanged;

    public static void RaiseBuffStatesChanged(string summary)
    {
        BuffStatesChanged?.Invoke(summary);
    }

    /// <summary>冰冻道具状态：通知敌人冻结 / 恢复追击</summary>
    public static event Action<bool> EnemyFreezeChanged;

    public static void RaiseEnemyFreezeChanged(bool frozen)
    {
        EnemyFreezeChanged?.Invoke(frozen);
    }

    /// <summary>结算结果 (win)：由 MenuController.GameOver 广播，表现层据此播放胜负音效</summary>
    public static event Action<bool> GameResult;

    public static void RaiseGameResult(bool win)
    {
        GameResult?.Invoke(win);
    }

    /// <summary>UI 按钮音效：参数 = 音效类型（click / confirm / paper / bell），由 MenuController 按钮方法广播</summary>
    public static event Action<string> UiSound;

    public static void RaiseUiSound(string kind)
    {
        UiSound?.Invoke(kind);
    }

    /// <summary>清空全部静态订阅（场景重载/退出 Play 时可选调用，双保险）</summary>
    public static void Clear()
    {
        TiltButtonStepped = null;
        MoveVelocity = null;
        CoinPickedUp = null;
        DualCountChanged = null;
        SplitScreenChanged = null;
        PressurePlateStepped = null;
        GateStateChanged = null;
        KeyPickedUp = null;
        LevelChanged = null;
        ItemPickedUp = null;
        BuffStateChanged = null;
        BuffStatesChanged = null;
        EnemyFreezeChanged = null;
        GameResult = null;
        UiSound = null;
    }
}
