using UnityEngine;

/// <summary>
/// 表现层音频管理：订阅 GameEvents 播放 BGM 与音效，不直接改任何业务状态。
/// 挂载在常驻物体 AudioManager 上，所有音频剪辑由 Inspector 配置。
/// </summary>
public class AudioManager : MonoBehaviour
{
    [Header("BGM（按关卡下标 0~3 对应第 1~4 关）")]
    public AudioClip bgmMenu;
    public AudioClip[] bgmByLevel;
    [Range(0f, 1f)] public float bgmVolume = 0.35f;

    [Header("音效")]
    public AudioClip sfxCoin;
    public AudioClip sfxCoin2;
    public AudioClip sfxCoin3;
    public AudioClip sfxPlate;
    public AudioClip sfxGate;
    public AudioClip sfxKey;
    public AudioClip sfxItem;
    public AudioClip sfxWin;
    public AudioClip sfxLose;
    public AudioClip sfxBoing;
    public AudioClip sfxBellPop;
    public AudioClip sfxUiClick;
    public AudioClip sfxUiConfirm;
    public AudioClip sfxUiPaper;
    public AudioClip sfxUiBell;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private AudioSource bgmSource;
    private AudioSource sfxSource;
    private string currentBgmName = "";
    private int coinStep;

    void Awake()
    {
        // 复用已有 AudioSource，避免重复添加（EditMode 手动调用或组件重置时也安全）
        AudioSource[] existing = GetComponents<AudioSource>();
        bgmSource = existing.Length > 0 ? existing[0] : gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.volume = bgmVolume;
        bgmSource.spatialBlend = 0f;

        sfxSource = existing.Length > 1 ? existing[1] : gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.volume = sfxVolume;
        sfxSource.spatialBlend = 0f;
    }

    void OnEnable()
    {
        GameEvents.LevelChanged += OnLevelChanged;
        GameEvents.CoinPickedUp += OnCoin;
        GameEvents.PressurePlateStepped += OnPlate;
        GameEvents.GateStateChanged += OnGate;
        GameEvents.KeyPickedUp += OnKey;
        GameEvents.ItemPickedUp += OnItem;
        GameEvents.TiltButtonStepped += OnBoing;
        GameEvents.GameResult += OnGameResult;
        GameEvents.UiSound += OnUiSound;
    }

    void OnDisable()
    {
        GameEvents.LevelChanged -= OnLevelChanged;
        GameEvents.CoinPickedUp -= OnCoin;
        GameEvents.PressurePlateStepped -= OnPlate;
        GameEvents.GateStateChanged -= OnGate;
        GameEvents.KeyPickedUp -= OnKey;
        GameEvents.ItemPickedUp -= OnItem;
        GameEvents.TiltButtonStepped -= OnBoing;
        GameEvents.GameResult -= OnGameResult;
        GameEvents.UiSound -= OnUiSound;
    }

    void Start()
    {
        // 若以主菜单启动（LevelManager.Start 尚未广播 LevelChanged），先播菜单曲
        if (MenuController.Instance != null && !MenuController.Instance.IsPlaying)
            PlayBgm(bgmMenu);
    }

    void PlayBgm(AudioClip clip)
    {
        if (clip == null || bgmSource == null) return;
        if (currentBgmName == clip.name && bgmSource.isPlaying) return;
        currentBgmName = clip.name;
        bgmSource.clip = clip;
        bgmSource.volume = bgmVolume;
        bgmSource.Play();
    }

    public void PlaySfx(AudioClip clip)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, sfxVolume);
    }

    void OnLevelChanged(int levelIndex)
    {
        if (bgmByLevel != null && levelIndex >= 0 && levelIndex < bgmByLevel.Length)
            PlayBgm(bgmByLevel[levelIndex]);
    }

    void OnCoin()
    {
        // 三枚金币音轮播，连续吃金币时不会显得单调
        AudioClip[] variants = { sfxCoin, sfxCoin2, sfxCoin3 };
        PlaySfx(variants[coinStep % 3]);
        coinStep++;
    }

    void OnPlate(string plateId) { PlaySfx(sfxPlate); }

    void OnGate(string gateId, bool open)
    {
        if (open) PlaySfx(sfxGate);
    }

    void OnKey(string keyId) { PlaySfx(sfxKey); }

    void OnItem(string itemId) { PlaySfx(sfxBellPop); }   // 清脆铃音，与 cozy 风格统一

    void OnBoing(Transform mapRoot) { PlaySfx(sfxBoing); }

    void OnGameResult(bool win)
    {
        if (bgmSource != null) bgmSource.Stop();
        PlaySfx(win ? sfxWin : sfxLose);
    }

    void OnUiSound(string kind)
    {
        switch (kind)
        {
            case "confirm": PlaySfx(sfxUiConfirm); break;
            case "paper": PlaySfx(sfxUiPaper); break;
            case "bell": PlaySfx(sfxUiBell); break;
            default: PlaySfx(sfxUiClick); break;
        }
    }
}
