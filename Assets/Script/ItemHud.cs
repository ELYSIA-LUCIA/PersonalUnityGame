using TMPro;
using UnityEngine;

/// <summary>
/// 第四关道具增益 HUD（表现层）：只订阅 GameEvents.BuffStateChanged 与 LevelChanged，
/// 显示当前生效道具与剩余时间；仅第四关显示，不参与任何业务判定。
/// </summary>
public class ItemHud : MonoBehaviour
{
    [Tooltip("留空则自动取本物体上的 TextMeshProUGUI")]
    public TextMeshProUGUI itemText;
    [Tooltip("显示该文本的关卡下标（3 = 第四关）")]
    public int showLevelIndex = 3;

    void Awake()
    {
        if (itemText == null) itemText = GetComponent<TextMeshProUGUI>();
    }

    void OnEnable()
    {
        GameEvents.BuffStatesChanged += OnBuffStatesChanged;
        GameEvents.LevelChanged += OnLevelChanged;
    }

    void OnDisable()
    {
        GameEvents.BuffStatesChanged -= OnBuffStatesChanged;
        GameEvents.LevelChanged -= OnLevelChanged;
    }

    void OnLevelChanged(int level)
    {
        if (itemText == null) itemText = GetComponent<TextMeshProUGUI>();
        if (itemText != null) itemText.gameObject.SetActive(level == showLevelIndex);
        OnBuffStatesChanged("");
    }

    void OnBuffStatesChanged(string summary)
    {
        if (itemText == null) itemText = GetComponent<TextMeshProUGUI>();
        if (itemText == null) return;
        itemText.text = string.IsNullOrEmpty(summary) ? "" : "ITEM: " + summary.Replace("\n", "\n      ");
    }
}
