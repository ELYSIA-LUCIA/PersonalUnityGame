using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 第三关双米库机关指引 HUD（表现层）：
/// 只订阅 GameEvents 的压板/门/金币/分屏事件，显示「压板 ↔ 门」配对与推荐先后顺序，
/// 不直接访问 DualMechanismController 或任何业务对象；仅在第 3 关（分屏开启）显示。
/// </summary>
public class DualGuideHud : MonoBehaviour
{
    [System.Serializable]
    public class Step
    {
        public string title;      // 如 "1: RP3 / LP_Launch -> G1"
        public string gateId;     // 对应门 ID，用于标记已完成
        public string[] plateIds; // 对应压板 ID
        public string nextHint;   // 未完成时显示的下一步操作
    }

    [Header("UI 引用")]
    public TextMeshProUGUI guideText;

    [Header("步骤清单（按推荐顺序，英文显示，TMP 默认字体无中文字形）")]
    public Step[] steps = new Step[]
    {
        new Step { title = "1: RP3 -> G1", gateId = "G1",
                   plateIds = new[] { "RP3" }, nextHint = "NEXT: Step RP3 (R) -> G1" },
        new Step { title = "2: RP5 -> G3", gateId = "G3",
                   plateIds = new[] { "RP5" }, nextHint = "NEXT: Step RP5 (R) -> G3" },
        new Step { title = "3: LP2 -> G2", gateId = "G2",
                   plateIds = new[] { "LP2" }, nextHint = "NEXT: Step LP2 (L) -> G2" },
        new Step { title = "4: LP4 -> G4", gateId = "G4",
                   plateIds = new[] { "LP4" }, nextHint = "NEXT: Step LP4 (L) -> G4" },
        new Step { title = "5: LP6 + RP7 -> G5 (17/18 coins)", gateId = "G5",
                   plateIds = new[] { "LP6", "RP7" }, nextHint = "NEXT: Collect 17/18 coins, then LP6 + RP7 -> G5" },
        new Step { title = "B: LP1 -> Bridge B1 (8s)", gateId = "B1",
                   plateIds = new[] { "LP1" }, nextHint = "OPTIONAL: Step LP1 (L) for 8s bridge B1" },
    };

    private readonly HashSet<string> pressedPlates = new HashSet<string>();
    private readonly HashSet<string> openedGates = new HashSet<string>();
    private int coinCount = 0;
    private int coinTarget = 18;
    private bool splitActive = false;

    void OnEnable()
    {
        GameEvents.PressurePlateStepped += OnPlate;
        GameEvents.GateStateChanged += OnGate;
        GameEvents.DualCountChanged += OnCount;
        GameEvents.SplitScreenChanged += OnSplit;
    }

    void OnDisable()
    {
        GameEvents.PressurePlateStepped -= OnPlate;
        GameEvents.GateStateChanged -= OnGate;
        GameEvents.DualCountChanged -= OnCount;
        GameEvents.SplitScreenChanged -= OnSplit;
    }

    void OnSplit(bool enabled)
    {
        splitActive = enabled;
        if (enabled)
        {
            // 每次进入第 3 关重置指引状态
            pressedPlates.Clear();
            openedGates.Clear();
            coinCount = 0;
        }
        Refresh();
    }

    void OnPlate(string plateId)
    {
        if (!string.IsNullOrEmpty(plateId)) pressedPlates.Add(plateId);
        Refresh();
    }

    void OnGate(string gateId, bool open)
    {
        if (open && !string.IsNullOrEmpty(gateId)) openedGates.Add(gateId);
        Refresh();
    }

    void OnCount(int count, int target)
    {
        coinCount = count;
        coinTarget = target;
        Refresh();
    }

    public void Refresh()
    {
        if (guideText == null) return;
        if (!splitActive)
        {
            guideText.gameObject.SetActive(false);
            return;
        }
        guideText.gameObject.SetActive(true);

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("L3 GATES & PLATES");
        string nextHint = null;
        for (int i = 0; i < steps.Length; i++)
        {
            Step s = steps[i];
            bool done = openedGates.Contains(s.gateId);
            sb.AppendLine((done ? "[x] " : "[ ] ") + s.title);
            if (!done && nextHint == null) nextHint = s.nextHint;
        }
        bool coinsDone = coinCount >= coinTarget;
        sb.AppendLine((coinsDone ? "[x] " : "[ ] ") + "Coins " + coinCount + "/" + coinTarget + " -> House");
        if (nextHint == null)
            sb.AppendLine(coinsDone ? "ALL DONE: Enter the house!" : "NEXT: Collect all coins -> House");
        else
            sb.AppendLine(nextHint);

        guideText.text = sb.ToString();
    }
}
