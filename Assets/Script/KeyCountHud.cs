using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 第二关钥匙计数 HUD（表现层）：只订阅 GameEvents.LevelChanged 与 KeyPickedUp，
/// 按钥匙 ID 去重统计已拾取数量，仅在第 2 关显示，不参与任何业务判定。
/// </summary>
public class KeyCountHud : MonoBehaviour
{
    [Tooltip("留空则自动取本物体上的 TextMeshProUGUI")]
    public TextMeshProUGUI keysText;
    [Tooltip("显示该文本的关卡下标（1 = 第二关）")]
    public int showLevelIndex = 1;
    [Tooltip("该关钥匙总数")]
    public int keyTarget = 2;

    private readonly HashSet<string> collected = new HashSet<string>();

    void Awake()
    {
        if (keysText == null) keysText = GetComponent<TextMeshProUGUI>();
    }

    void OnEnable()
    {
        GameEvents.LevelChanged += OnLevelChanged;
        GameEvents.KeyPickedUp += OnKeyPickedUp;
    }

    void OnDisable()
    {
        GameEvents.LevelChanged -= OnLevelChanged;
        GameEvents.KeyPickedUp -= OnKeyPickedUp;
    }

    void OnLevelChanged(int level)
    {
        collected.Clear();
        if (keysText == null) keysText = GetComponent<TextMeshProUGUI>();
        if (keysText != null) keysText.gameObject.SetActive(level == showLevelIndex);
        Refresh();
    }

    void OnKeyPickedUp(string keyId)
    {
        if (!string.IsNullOrEmpty(keyId)) collected.Add(keyId);
        Refresh();
    }

    void Refresh()
    {
        if (keysText == null) keysText = GetComponent<TextMeshProUGUI>();
        if (keysText != null) keysText.text = "Keys: " + collected.Count + "/" + keyTarget;
    }
}
