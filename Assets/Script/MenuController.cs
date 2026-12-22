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
        bool autoStart = skipMenu;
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

    public void PauseGame()
    {
        if (state != GameState.Play) return;   // 菜单/结算时按暂停无效
        Time.timeScale = 0f;
        pausePanel.SetActive(true);
        pauseButton.SetActive(false);
        state = GameState.Pause;
    }

    public void ResumeGame()          // 对应 "Go On"
    {
        if (state != GameState.Pause) return;
        Time.timeScale = 1f;
        pausePanel.SetActive(false);
        pauseButton.SetActive(true);
        state = GameState.Play;
    }

    public void BackToMenu()
    {
        skipMenu = false;             // 关键：不要跳过菜单
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
    
    public void GameOver(bool win)
    {
        // 已经结算过就不再重复弹结算界面、重复改状态
        if (state == GameState.GameOver) return;

        state = GameState.GameOver;
        pauseButton.SetActive(false);
        Time.timeScale = 0f;
        playerInput.enabled = false;
        resultText.text = win ? "You Win!" : "You Lose!";
        resultPanel.SetActive(true);
    }

    public void RestartGame()
    {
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
        menuPanel.SetActive(false);
        HelpPanel.SetActive(true);
    }

    public void closeHelp()
    {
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
