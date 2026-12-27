using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

public class MenuController : MonoBehaviour
{
    public enum GameState
    {
        Menu,
        Play,
        Pause,
        GameOver
    }

    private GameState state;

    // 供玩家控制、敌人 AI 判断当前是否处于游戏进行中，避免菜单/结算阶段误触发
    public bool IsPlaying => state == GameState.Play;
    
    [Header("UI")] 
    public GameObject menuPanel;
    public GameObject resultPanel;
    public GameObject pausePanel;
    public GameObject HelpPanel;
    public TextMeshProUGUI resultText;
    
    [Header("GameObject")]
    public PlayerController playerController;
    public PlayerInput playerInput;

    [Header("Buttons")]
    public GameObject pauseButton;
    
    private static bool skipMenu = false;
    
    public static MenuController Instance;
    
    //Awake函数在Update函数之前确保进入游戏时球不会滚动
    void Awake()
    {
        Instance = this;
        // 调试直达关卡时（LevelManager.debugStartLevel > 0）自动跳过主菜单，进 Play 即可直接测试目标关；
        // 用 FindObjectOfType 而非 LevelManager.Instance，避免 Awake 执行顺序先后导致取空
        LevelManager lm = FindObjectOfType<LevelManager>();
        bool autoStart = skipMenu || (lm != null && lm.debugStartLevel > 0);
        skipMenu = false;
        
        Time.timeScale = autoStart ? 1f : 0f;
        playerInput.enabled = autoStart;
        menuPanel.SetActive(!autoStart);
        resultPanel.SetActive(false);
        HelpPanel.SetActive(false);
        
        state = autoStart ? GameState.Play : GameState.Menu;
        pausePanel.SetActive(false);
        pauseButton.SetActive(autoStart);
        
    }

    //进入游戏后时间开始运转，按键输入和player也同步开放控制
    public void StartGame()
    {
        GameEvents.RaiseUiSound("confirm");   // 木质确认音
        state =  GameState.Play;
        pauseButton.SetActive(true);
        Time.timeScale = 1f;
        playerInput.enabled = true;
        if (playerController != null)
        {
            playerController.enabled = true;
        }
        menuPanel.SetActive(false);
    }

    private bool hintWasActive;       // 暂停前的通关提示显示状态，恢复时还原
    private bool resultWasActive;     // 暂停前的结算面板显示状态，恢复时还原

    public void PauseGame()
    {
        if (state != GameState.Play) return;   // 菜单/结算时按暂停无效
        GameEvents.RaiseUiSound("click");
        Time.timeScale = 0f;
        // 暂停菜单置于 Canvas 最上层，并临时隐藏通关提示/结算面板，避免文字与 PAUSE 标题重叠
        pausePanel.transform.SetAsLastSibling();
        var lm = LevelManager.Instance;
        hintWasActive = lm != null && lm.hintText != null && lm.hintText.gameObject.activeSelf;
        if (lm != null && lm.hintText != null) lm.hintText.gameObject.SetActive(false);
        resultWasActive = resultPanel != null && resultPanel.activeSelf;
        if (resultPanel != null) resultPanel.SetActive(false);
        pausePanel.SetActive(true);
        pauseButton.SetActive(false);
        state = GameState.Pause;
    }

    public void ResumeGame()          // 对应 "Go On"
    {
        if (state != GameState.Pause) return;
        GameEvents.RaiseUiSound("click");
        Time.timeScale = 1f;
        pausePanel.SetActive(false);
        var lm = LevelManager.Instance;
        if (lm != null && lm.hintText != null) lm.hintText.gameObject.SetActive(hintWasActive);
        if (resultPanel != null) resultPanel.SetActive(resultWasActive);
        pauseButton.SetActive(true);
        state = GameState.Play;
    }

    public void BackToMenu()
    {
        GameEvents.RaiseUiSound("click");
        skipMenu = false;             // 关键：不要跳过菜单
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
    
    public void GameOver(bool win)
    {
        // 已经结算过就不再重复弹结算界面、重复改状态
        if (state == GameState.GameOver) return;

        // 失败时打印调用堆栈，方便定位是哪条判负路径（出界/超时/敌人/旧小球）触发
        if (!win) Debug.LogError("GAMEOVER_LOSE source:\n" + new System.Diagnostics.StackTrace(true));

        state = GameState.GameOver;
        pauseButton.SetActive(false);
        Time.timeScale = 0f;
        playerInput.enabled = false;
        resultText.text = win ? "You Win!" : "You Lose!";
        resultPanel.SetActive(true);
        // 通知表现层播放胜负音效（业务层不直接操作 AudioSource）
        GameEvents.RaiseGameResult(win);
    }

    public void RestartGame()
    {
        // 重载场景前记下失败时所在关，LevelManager.Start 会据此只激活该关并传送玩家，
        // 避免失败后点 Restart 回到第一关（所有金币/敌人/倾斜等状态由重载天然还原）
        if (LevelManager.Instance != null)
            LevelManager.pendingStartLevel = LevelManager.Instance.CurrentLevel;

        GameEvents.RaiseUiSound("confirm");
        skipMenu = true;   //直接跳过开始菜单重新开始
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    public void Help()
    {
        if (state != GameState.Menu) return;
        GameEvents.RaiseUiSound("paper");   // 纸张翻页音
        menuPanel.SetActive(false);
        HelpPanel.SetActive(true);
    }

    public void closeHelp()
    {
        GameEvents.RaiseUiSound("click");
        HelpPanel.SetActive(false);
        menuPanel.SetActive(true);
    }
    
    void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (HelpPanel.activeSelf) { closeHelp(); return; }
            if (state == GameState.Play) PauseGame();
            else if (state == GameState.Pause) ResumeGame();
        }
    }
}
