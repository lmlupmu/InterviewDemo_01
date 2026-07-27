using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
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

    [Header("动画参数")]
    public float fadeDuration = 0.3f;
    public float scaleDuration = 0.3f;
    public float scaleBounce = 1.1f;

    CanvasGroup[] panels;
    PanelType currentPanel;
    int currentLevel = 1;
    static PanelType pendingPanel = PanelType.MainMenu; // 返回大厅后要显示的面板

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
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        ShowMainMenu();
    }

    void InitPanel(RectTransform panel, int index)
    {
        var cg = panel.GetComponent<CanvasGroup>();
        if (cg == null) cg = panel.gameObject.AddComponent<CanvasGroup>();
        panels[index] = cg;
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        panel.gameObject.SetActive(false);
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
        ShowPopup(PanelType.Victory);
        AudioManager.Instance?.PlayWin();
    }

    public void ShowGameOver()
    {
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
        CanvasGroup cg = panels[(int)type];
        cg.gameObject.SetActive(true);
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        cg.transform.localScale = Vector3.one * 0.8f;

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOScale(scaleBounce, scaleDuration).SetEase(Ease.OutBack));
        seq.Join(cg.transform.DOScale(1, scaleDuration * 0.5f).SetDelay(scaleDuration));
        seq.OnComplete(() => cg.blocksRaycasts = true);
    }

    void HidePanel(PanelType type)
    {
        CanvasGroup cg = panels[(int)type];
        cg.blocksRaycasts = false;

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(0, fadeDuration).SetEase(Ease.InQuad));
        seq.Join(cg.transform.DOScale(0.8f, fadeDuration).SetEase(Ease.InBack));
        seq.OnComplete(() => cg.gameObject.SetActive(false));
    }

    void ShowMainMenu()
    {
        CanvasGroup cg = panels[(int)PanelType.MainMenu];
        cg.gameObject.SetActive(true);
        cg.alpha = 1;
        cg.blocksRaycasts = true;
        cg.transform.localScale = Vector3.one;
        currentPanel = PanelType.MainMenu;
    }

    void ShowFullScreen(CanvasGroup cg)
    {
        cg.gameObject.SetActive(true);
        cg.alpha = 0;
        cg.blocksRaycasts = false;
        cg.transform.localScale = Vector3.one * 0.9f;

        Sequence seq = DOTween.Sequence();
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOScale(1, scaleDuration).SetEase(Ease.OutBack));
        seq.OnComplete(() => cg.blocksRaycasts = true);
    }

    void FadeOut(CanvasGroup cg, TweenCallback onComplete)
    {
        cg.blocksRaycasts = false;
        cg.DOFade(0, fadeDuration).SetEase(Ease.InQuad).OnComplete(onComplete);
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
                panels[i].alpha = 0;
                panels[i].blocksRaycasts = false;
                panels[i].gameObject.SetActive(false);
            }
        }
    }
}