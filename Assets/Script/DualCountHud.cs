using TMPro;
using UnityEngine;

/// <summary>
/// 双米库玩法的 HUD（表现层）：只订阅 GameEvents.DualCountChanged 刷新计数文本，
/// 不持有任何业务对象，也不参与通关判定。
/// </summary>
public class DualCountHud : MonoBehaviour
{
    [Tooltip("留空则自动取本物体上的 TextMeshProUGUI")]
    public TextMeshProUGUI countText;

    void Awake()
    {
        if (countText == null) countText = GetComponent<TextMeshProUGUI>();
    }

    void OnEnable()
    {
        GameEvents.DualCountChanged += Refresh;
    }

    void OnDisable()
    {
        GameEvents.DualCountChanged -= Refresh;
    }

    void Refresh(int count, int target)
    {
        // 兜底：即使 Awake 尚未执行或 Inspector 未拖引用，也能找到本物体上的文本
        if (countText == null) countText = GetComponent<TextMeshProUGUI>();
        if (countText != null) countText.text = "Count: " + count + " / " + target;
    }
}
