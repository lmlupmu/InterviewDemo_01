using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using DG.Tweening;



public enum PanelType
{
    MainMenu,   // Image_bg_01 大厅
    LevelSelect,// Image_bg_02 选关
    Help,       // Image_bg_03 帮助
    Settings,   // Image_bg_04 设置
    Victory,    // Image_bg_05 通关结算
    GameOver    // Image_bg_06 失败
}

public class UI : MonoBehaviour
{
    public static UI Instance { get; private set; }

    [Header("面板引用")]
    public RectTransform mainMenu;
    public RectTransform levelSelect;
    public RectTransform help;
    public RectTransform settings;
    public RectTransform victory;
    public RectTransform gameOver;

    [Header("设置面板 - 音量滑块")]
    public Slider bgmSlider;
    public Slider sfxSlider;

    [Header("动画参数")]
    public float fadeDuration = 0.3f;
    public float scaleDuration = 0.3f;
    public float scaleBounce = 1.1f;

    CanvasGroup[] panels;
    PanelType currentPanel;
    int currentLevel = 1;
    static PanelType pendingPanel = PanelType.MainMenu; // 返回大厅后要显示的面板
    HashSet<Button> registeredButtons = new HashSet<Button>();

    // 存储每个面板的原始 transform，防止动画位移后 SetActive(false) 导致状态残留
    Vector3[] originalPositions;
    Vector3[] originalScales;

    void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        panels = new CanvasGroup[6];
        InitPanel(mainMenu, 0);
        InitPanel(levelSelect, 1);
        InitPanel(help, 2);
        InitPanel(settings, 3);
        InitPanel(victory, 4);
        InitPanel(gameOver, 5);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            if (pendingPanel != PanelType.MainMenu)
            {
                SwitchPanel(pendingPanel);
                pendingPanel = PanelType.MainMenu;
            }
            else
            {
                ShowMainMenu();
            }
        }

        // 所有场景：自动给 Button 绑定点击音效
        RegisterButtonSounds();
    }

    /// <summary>
    /// 扫描场景中所有 Button，给尚未绑定的按钮追加点击音效 + 悬停缩放动画。
    /// </summary>
    void RegisterButtonSounds()
    {
        if (AudioManager.Instance == null) return;

        // 清理已被销毁的按钮引用
        registeredButtons.RemoveWhere(b => b == null);

        foreach (var btn in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (registeredButtons.Contains(btn)) continue;
            registeredButtons.Add(btn);
            btn.onClick.AddListener(() => AudioManager.Instance.PlayButton());

            // 悬停/按下微动画：鼠标悬停放大 1.05 倍，按下 0.95 倍
            RegisterButtonHoverAnim(btn);
        }
    }

    /// <summary>
    /// 给单个 Button 绑定悬停/按下的缩放微交互（DOTween）
    /// </summary>
    void RegisterButtonHoverAnim(Button btn)
    {
        RectTransform rt = btn.GetComponent<RectTransform>();
        if (rt == null) return;

        Vector3 originalScale = rt.localScale;

        // 1. 鼠标进入 → 放大
        btn.transition = Selectable.Transition.ColorTint; // 保留颜色过渡
        EventTrigger trigger = btn.GetComponent<EventTrigger>();
        if (trigger == null) trigger = btn.gameObject.AddComponent<EventTrigger>();

        // PointerEnter（悬停进入）
        var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale * 1.05f, 0.15f).SetEase(Ease.OutBack);
        });
        trigger.triggers.Add(enterEntry);

        // PointerExit（悬停离开）
        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale, 0.15f).SetEase(Ease.OutQuad);
        });
        trigger.triggers.Add(exitEntry);

        // PointerDown（按下）
        var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        downEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale * 0.95f, 0.08f).SetEase(Ease.OutQuad);
        });
        trigger.triggers.Add(downEntry);

        // PointerUp（松开）
        var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        upEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale, 0.1f).SetEase(Ease.OutBack);
        });
        trigger.triggers.Add(upEntry);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        InitVolumeSliders();
        RegisterButtonSounds();
        ShowMainMenu();
    }

    void InitVolumeSliders()
    {
        if (AudioManager.Instance == null) return;

        // 初始化滑块值（从 PlayerPrefs 读取）
        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0.0001f;
            bgmSlider.maxValue = 1f;
            bgmSlider.value = AudioManager.Instance.GetSavedBGMVolume();
            bgmSlider.onValueChanged.RemoveAllListeners();
            bgmSlider.onValueChanged.AddListener(v => AudioManager.Instance.SetBGMVolume(v));
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0.0001f;
            sfxSlider.maxValue = 1f;
            sfxSlider.value = AudioManager.Instance.GetSavedSFXVolume();
            sfxSlider.onValueChanged.RemoveAllListeners();
            sfxSlider.onValueChanged.AddListener(v => AudioManager.Instance.SetSFXVolume(v));
        }
    }

    void InitPanel(RectTransform panel, int index)
    {
        var cg = panel.GetComponent<CanvasGroup>();
        if (cg == null) cg = panel.gameObject.AddComponent<CanvasGroup>();
        panels[index] = cg;
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        panel.gameObject.SetActive(false);

        // 保存原始 transform，供动画复位使用
        if (originalPositions == null)
        {
            originalPositions = new Vector3[6];
            originalScales = new Vector3[6];
        }
        originalPositions[index] = panel.localPosition;
        originalScales[index] = panel.localScale;
    }

    /// <summary>
    /// 把面板的 transform 恢复到初始值（动画前必调，防止状态残留）
    /// </summary>
    void RestorePanelTransform(int index)
    {
        if (panels[index] == null) return;
        var rt = panels[index].transform as RectTransform;
        rt.localPosition = originalPositions[index];
        rt.localScale = originalScales[index];
    }

    // ==================== 公开按钮方法 ====================

    public void Btn_StartGame()
    {
        SwitchPanel(PanelType.LevelSelect);
    }

    public void Btn_OpenHelp()
    {
        SwitchPanel(PanelType.Help);
    }

    public void Btn_OpenSettings()
    {
        SwitchPanel(PanelType.Settings);
    }

    public void Btn_BackToMain()
    {
        SwitchPanel(PanelType.MainMenu);
    }

    public void Btn_BackToLevelSelect()
    {
        SwitchPanel(PanelType.LevelSelect);
    }

    public void Btn_Level1()
    {
        currentLevel = 1;
        LoadLevel(1);
    }

    public void Btn_Level2()
    {
        currentLevel = 2;
        LoadLevel(2);
    }

    public void Btn_Level3()
    {
        currentLevel = 3;
        LoadLevel(3);
    }

    public void Btn_Level4()
    {
        currentLevel = 4;
        LoadLevel(4);
    }

    public void Btn_NextLevel()
    {
        if (currentLevel < 4)
        {
            currentLevel++;
            LoadLevel(currentLevel);
        }
        else
        {
            GoToLobby(PanelType.LevelSelect);
        }
        HidePanel(PanelType.Victory);
    }

    public void Btn_ReturnToLobby()
    {
        HidePanel(PanelType.Victory);
        GoToLobby(PanelType.LevelSelect);
    }

    public void ShowVictory()
    {
        // 先隐藏其他所有互斥面板，防止叠层
        for (int i = 0; i < panels.Length; i++)
        {
            var type = (PanelType)i;
            if (type != PanelType.Victory && panels[i] != null && panels[i].gameObject.activeSelf)
            {
                panels[i].alpha = 0;
                panels[i].blocksRaycasts = false;
                panels[i].gameObject.SetActive(false);
            }
        }
        ShowPopup(PanelType.Victory);
        AudioManager.Instance?.PlayWin();
    }

    public void ShowGameOver()
    {
        for (int i = 0; i < panels.Length; i++)
        {
            var type = (PanelType)i;
            if (type != PanelType.GameOver && panels[i] != null && panels[i].gameObject.activeSelf)
            {
                panels[i].alpha = 0;
                panels[i].blocksRaycasts = false;
                panels[i].gameObject.SetActive(false);
            }
        }
        ShowPopup(PanelType.GameOver);
        AudioManager.Instance?.PlayFail();
    }

    public void Btn_Restart()
    {
        HidePanel(PanelType.GameOver);
        LoadLevel(currentLevel);
    }

    public void Btn_ReturnToLobbyFromFail()
    {
        HidePanel(PanelType.GameOver);
        GoToLobby(PanelType.LevelSelect);
    }

    // ==================== 面板切换 ====================

    void GoToLobby(PanelType targetPanel)
    {
        pendingPanel = targetPanel;
        SceneManager.LoadScene("MainMenu");
    }

    void SwitchPanel(PanelType target)
    {
        if (target == PanelType.Victory || target == PanelType.GameOver)
        {
            ShowPopup(target);
            return;
        }

        CanvasGroup targetCG = panels[(int)target];

        if (panels[(int)currentPanel] != null)
        {
            FadeOut(panels[(int)currentPanel], () =>
            {
                panels[(int)currentPanel].gameObject.SetActive(false);
                ShowFullScreen(targetCG);
            });
        }
        else
        {
            ShowFullScreen(targetCG);
        }

        currentPanel = target;
    }

    void ShowPopup(PanelType type)
    {
        int index = (int)type;
        CanvasGroup cg = panels[index];
        // 强制复位 transform，防止上次动画残留
        RestorePanelTransform(index);

        cg.gameObject.SetActive(true);
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];
        cg.transform.localScale = Vector3.one * 0.8f;
        cg.transform.localPosition = basePos + new Vector3(0, 60f, 0);

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y, scaleDuration).SetEase(Ease.OutBack));
        seq.Join(cg.transform.DOScale(scaleBounce, scaleDuration).SetEase(Ease.OutBack));
        seq.Join(cg.transform.DOScale(1, scaleDuration * 0.5f).SetDelay(scaleDuration));
        seq.OnComplete(() => cg.blocksRaycasts = true);
    }

    void HidePanel(PanelType type)
    {
        int index = (int)type;
        CanvasGroup cg = panels[index];
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(0, fadeDuration).SetEase(Ease.InQuad));
        seq.Join(cg.transform.DOScale(0.8f, fadeDuration).SetEase(Ease.InBack));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y - 40f, fadeDuration).SetEase(Ease.InQuad));
        seq.OnComplete(() =>
        {
            cg.gameObject.SetActive(false);
            RestorePanelTransform(index); // 隐藏后复位
        });
    }

    void ShowMainMenu()
    {
        int index = (int)PanelType.MainMenu;
        RestorePanelTransform(index);

        CanvasGroup cg = panels[index];
        cg.gameObject.SetActive(true);
        cg.alpha = 1;
        cg.blocksRaycasts = true;
        cg.transform.localScale = Vector3.one;
        currentPanel = PanelType.MainMenu;
    }

    void ShowFullScreen(CanvasGroup cg)
    {
        int index = System.Array.IndexOf(panels, cg);
        // 强制复位 transform 到初始状态，防止上次动画残留
        RestorePanelTransform(index);

        cg.gameObject.SetActive(true);
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];
        cg.transform.localScale = Vector3.one * 0.92f;
        cg.transform.localPosition = basePos + new Vector3(0, 40f, 0);

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y, scaleDuration * 1.2f).SetEase(Ease.OutCubic));
        seq.Join(cg.transform.DOScale(1, scaleDuration).SetEase(Ease.OutBack));
        seq.OnComplete(() => cg.blocksRaycasts = true);
    }

    void FadeOut(CanvasGroup cg, TweenCallback onComplete)
    {
        int index = System.Array.IndexOf(panels, cg);
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(0, fadeDuration).SetEase(Ease.InQuad));
        seq.Join(cg.transform.DOScale(0.92f, fadeDuration).SetEase(Ease.InBack));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y - 40f, fadeDuration).SetEase(Ease.InCubic));
        seq.OnComplete(() =>
        {
            onComplete?.Invoke();
            // 复位 transform 到初始状态
            RestorePanelTransform(index);
        });
    }

    void LoadLevel(int level)
    {
        HideAllPanels();
        string sceneName = "Level" + level;
        SceneManager.LoadScene(sceneName);
    }

    void HideAllPanels()
    {
        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null && panels[i].gameObject.activeSelf)
            {
                panels[i].DOComplete(true); // 强制终止正在进行的 DOTween 动画
                panels[i].alpha = 0;
                panels[i].blocksRaycasts = false;
                // 复位 transform，防止下次激活时状态错乱
                RestorePanelTransform(i);
                panels[i].gameObject.SetActive(false);
            }
        }
    }
}