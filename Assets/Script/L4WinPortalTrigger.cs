using UnityEngine;

/// <summary>
/// 第四关中心胜利传送门触发器：
/// 金币集齐后由 LevelManager.OnLevelCleared 启用本传送门，米库触碰后才结算胜利。
/// 传送门初始隐藏且 Collider 禁用，因此不会出现未集齐金币就误触的情况。
/// </summary>
public class L4WinPortalTrigger : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (!gameObject.activeSelf) return;
        if (other.GetComponentInParent<MikuPlayerController>() == null) return;
        if (MenuController.Instance == null || MenuController.Instance.IsPlaying == false) return;
        Debug.Log("L4_WIN_PORTAL_ENTER");
        MenuController.Instance.GameOver(true);
    }
}
