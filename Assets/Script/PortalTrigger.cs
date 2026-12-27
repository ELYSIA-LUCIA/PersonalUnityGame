using UnityEngine;

/// <summary>
/// 挂在传送门物体上（该物体需要有 Collider，勾 Is Trigger）。
/// 只有传送门被解锁（LevelManager 通关后启用）时才会触发切关。
/// </summary>
public class PortalTrigger : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        // 玩家物体本身没有 Tag，用组件判断更稳
        if (other.GetComponentInParent<MikuPlayerController>() == null) return;
        LevelManager.Instance?.EnterPortal();
    }
}
