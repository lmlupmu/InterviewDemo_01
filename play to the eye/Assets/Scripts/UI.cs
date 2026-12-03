using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;
using Photon.Pun;



public enum PanelType
{
    MainMenu,   // 0 主菜单（Image_bg_01）
    LevelSelect,// 1 关卡选择（Image_bg_04）
    Help,       // 2 帮助（Image_bg_05）
    Settings,   // 3 设置（Image_bg_06）
    Victory,    // 4 通关结算（Image_bg_07）
    GameOver,   // 5 失败（Image_bg_08）
    TeamMode,   // 6 组队邀请面板（Image_bg_09，有 Input_RoomCode / Btn_Enter / Btn_Back）
    Waiting,    // 7 房间等待大厅（Image_bg_03，有 RoomCodeBar / Btn_Start / Btn_Leave）
    ModeSelect, // 8 模式选择（Image_bg_02，有 One_person / Persons 两个按钮）
    RaceWin,    // 9 竞速获胜（Image_bg_10_win）
    RaceLose,   // 10 竞速失败（Image_bg_11_fail）
    RacePing    // 11 竞速平局（Image_bg_12_ping）
}

public class UI : MonoBehaviour
{
    public static UI Instance { get; private set; }

    [Header("面板引用")]
    public RectTransform mainMenu;
    public RectTransform modeSelect;  // 模式选择（Image_bg_02：One_person / Persons）
    public RectTransform levelSelect;
    public RectTransform help;
    public RectTransform settings;
    public RectTransform victory;
    public RectTransform gameOver;
    public RectTransform teamMode;   // 组队邀请面板（Image_bg_09：Input_RoomCode / Btn_Enter / Btn_Back）
    public RectTransform waiting;   // 房间等待大厅面板（Image_bg_03：RoomCodeBar / Btn_Start / Btn_Leave）

    [Header("设置面板 - 音量滑块")]
    public Slider bgmSlider;
    public Slider sfxSlider;

    [Header("动画参数")]
    public float fadeDuration = 0.3f;
    public float scaleDuration = 0.3f;
    public float scaleBounce = 1.1f;

    // 组队模式 - WaitingPanel 引用（你搭的那个房间大厅里的具体组件）
    [Header("组队模式 - WaitingPanel 组件")]
    public TMP_Text roomCodeText;       // 房间码大号显示
    public Button copyRoomCodeBtn;       // 复制按钮
    public Button startTeamGameBtn;      // 开始游戏按钮
    public Button leaveRoomBtn;          // 退出房间按钮
    public TMP_Text player1StatusText;   // 玩家一状态（"👑房主" / "已加入"）
    public TMP_Text player2StatusText;   // 玩家二状态（"等待中..." / "已加入"）

    // 组队模式 - TeamModePanel 组件
    [Header("组队模式 - TeamModePanel 组件")]
    public TMP_InputField joinRoomCodeInput; // 输入邀请码（留空=自动创建房间）
    public TMP_Text teamModeErrorText;       // 输入错误时的提示文字（红色，可选）

    CanvasGroup[] panels;
    PanelType currentPanel;
    int currentLevel = 1;
    static PanelType pendingPanel = PanelType.MainMenu;

    /// <summary>供 TurnManager 设置结算后返回大厅时要显示的面板</summary>
    public static void SetPendingPanel(PanelType p) { pendingPanel = p; }

    // ✅ 兜底标志：直接从关卡场景启动 Play 时 UI 不存在，
    // GameFailDetector/WinTrigger 设置标志 → 加载 MainMenu → 这里补弹结算面板
    public static bool PendingVictory;
    public static bool PendingGameOver;
    HashSet<Button> registeredButtons = new HashSet<Button>();

    // 缓存 MainMenu 的 Canvas 引用 —— 防止 Photon Additive LoadLevel 后
    // FindObjectOfType 找到 Level1 里的 Canvas 关错了对象！
    Canvas _mainMenuCanvas;

    // 组队模式 - 当前房间状态（M1 本地模拟，M2 接入 NGO 后替换）
    public string currentRoomCode = "";
    public bool isHost = false;          // 是否是房主（M1 阶段：创建房间=Host，加入=Client）
    public bool player2Joined = false;   // 玩家2 是否已加入（M1 本地模拟）

    Vector3[] originalPositions;
    Vector3[] originalScales;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        // ✅ 防御：只在真正接管单例角色时才 DDOL，且场景必须已加载完成。
        // 断言 'm_GameObjects.find(...) == m_GameObjects.end()' 的根因：
        // PUN LoadLevel 和本地场景加载同帧重叠时，Awake 运行期间场景可能正在被卸载，
        // 此时调 DontDestroyOnLoad 会操作一个引擎内部已注销的对象。
        // scene.name 检查防不住这个时序，scene.isLoaded 可以。
        bool firstInstance = Instance == null; // Unity 假 null：旧实例已被销毁
        Instance = this;
        if (firstInstance && gameObject.scene.isLoaded && gameObject.scene.name != "DontDestroyOnLoad")
            DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        panels = new CanvasGroup[12];
        InitPanel(mainMenu, 0);
        InitPanel(levelSelect, 1);
        InitPanel(help, 2);
        InitPanel(settings, 3);
        InitPanel(victory, 4);
        InitPanel(gameOver, 5);
        InitPanel(teamMode, 6);
        InitPanel(waiting, 7);
        InitPanel(modeSelect, 8);

        // === 保险：把 Canvas 下所有没被 panels 数组管理的根级对象全部关掉 ===
        // 防止场景里有遗漏的面板默认 Active=true 盖住主菜单
        // ✅ 优先找 MainMenu 场景的 Canvas（Additive 兜底时关卡场景的 Canvas 会先被找到）
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.gameObject.scene.name == "MainMenu") { _mainMenuCanvas = c; break; }
        }
        if (_mainMenuCanvas == null) _mainMenuCanvas = FindObjectOfType<Canvas>();

        // ✅ 竞速结算面板（Image_bg_10_win / Image_bg_11_fail / Image_bg_12_ping）：
        // 按名字自动注册进 panels，无需 Inspector 拖引用。
        // 必须在 _mainMenuCanvas 缓存之后、诊断循环之前（否则会被当"未注册对象"隐藏）
        // ✅ 竞速结算 UI 已移除（面板删除）→ 结果显示改由 RaceTimerHUD 负责

        if (_mainMenuCanvas != null)
        {
            var managedSet = new HashSet<RectTransform>();
            foreach (var cg in panels)
                if (cg != null) managedSet.Add(cg.transform as RectTransform);

            // ✅ 只诊断 MainMenu 场景的 Canvas，别误关关卡场景 Canvas 下的游戏 UI
            if (_mainMenuCanvas.gameObject.scene.name == "MainMenu")
            {
                Debug.Log("========== Canvas 根级对象诊断 ==========");
                foreach (Transform child in _mainMenuCanvas.transform)
                {
                    var rt = child as RectTransform;
                    if (rt == null) continue;
                    if (managedSet.Contains(rt)) continue;
                    // 跳过 EventSystem 等非面板对象
                    if (child.name.StartsWith("EventSystem")) continue;

                    Debug.LogWarning($"[UI] 发现未注册的根级对象，自动隐藏: {child.name} | active={child.gameObject.activeSelf} | size={rt.sizeDelta}");
                    child.gameObject.SetActive(false);
                }
                Debug.Log("========== 诊断结束 ==========");
            }
            Debug.Log($"[UI] ✅ 缓存 MainMenu Canvas: {_mainMenuCanvas.name}");
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Debug.Log($"[UI] 🎬 OnSceneLoaded: scene={scene.name} mode={mode} _mainMenuCanvas={_mainMenuCanvas?.name}");

        if (scene.name == "MainMenu")
        {
            // ✅ 关键自愈：UI 组件是 DDOL，但 Canvas+面板属于 MainMenu 场景，
            // 进关卡时被销毁了 → 场景（重新）加载后必须按名字重新注册 panels[]
            RebindAllPanels();

            // 重新显示 MainMenu 的 Canvas（之前进关卡时被我们隐藏了）
            if (_mainMenuCanvas != null)
            {
                _mainMenuCanvas.gameObject.SetActive(true);
                Debug.Log($"[UI] 重新显示 MainMenu Canvas: {_mainMenuCanvas.name}");
            }

            // ✅ Additive 加载（竞速结算面板叠加在游戏场景上）：
            // 只重绑面板，不切面板 —— 显示哪个由 ShowRacePanelRoutine 决定
            if (mode == LoadSceneMode.Additive) return;

            if (pendingPanel != PanelType.MainMenu)
            {
                SwitchPanel(pendingPanel);

                // ✅ 竞速结算后回到分组页（Image_bg_02_fenzu）= 全新开始流程：
                // 必须离开上局的房间，否则下次创建/加入房间会和旧房间冲突，
                // 单人模式也会被 AutomaticallySyncScene 连带切场景。
                // 两端各自在场景加载完成后退出，时序安全（先回页面再退房）。
                if (pendingPanel == PanelType.ModeSelect)
                {
                    Debug.Log("[UI] 🏁 结算结束 → 回到分组页，退出上局房间");
                    PhotonTeamManager.Instance?.LeaveRoom();
                }

                pendingPanel = PanelType.MainMenu;
            }
            else
            {
                ShowMainMenu();
            }
        }
        else if (scene.name.StartsWith("Level"))
        {
            // ✅ 关键：切到关卡场景时，隐藏 MainMenu 的 Canvas
            // 用缓存的 _mainMenuCanvas，不要 FindObjectOfType（会找到 Level1 里的 Canvas！）
            if (_mainMenuCanvas != null)
            {
                _mainMenuCanvas.gameObject.SetActive(false);
                Debug.Log($"[UI] ✅ 切到 {scene.name}，隐藏 MainMenu Canvas: {_mainMenuCanvas.name}");
            }
            else
            {
                Debug.LogError("[UI] ❌ _mainMenuCanvas 缓存丢失！无法隐藏！");
            }
        }

        // 所有场景：自动给 Button 绑定点击音效
        RegisterButtonSounds();

        // 场景重载后按钮是全新对象，持久化监听可能指向已销毁的旧 UI → 重新绑定关卡选择的 Back
        if (scene.name == "MainMenu")
            BindLevelSelectBackButton();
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
            rt.DOScale(originalScale * 1.05f, 0.15f).SetEase(Ease.OutBack).SetLink(rt.gameObject);
        });
        trigger.triggers.Add(enterEntry);

        // PointerExit（悬停离开）
        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale, 0.15f).SetEase(Ease.OutQuad).SetLink(rt.gameObject);
        });
        trigger.triggers.Add(exitEntry);

        // PointerDown（按下）
        var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        downEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale * 0.95f, 0.08f).SetEase(Ease.OutQuad).SetLink(rt.gameObject);
        });
        trigger.triggers.Add(downEntry);

        // PointerUp（松开）
        var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        upEntry.callback.AddListener(_ =>
        {
            rt.DOKill();
            rt.DOScale(originalScale, 0.1f).SetEase(Ease.OutBack).SetLink(rt.gameObject);
        });
        trigger.triggers.Add(upEntry);
    }

    void OnDestroy()
    {
        // 🔍 探针：打印完整销毁链，用于定位"谁在游戏进行中销毁了 UI"
        // （正常销毁只发生在退出 Play Mode / 应用退出）
        Debug.Log($"[UI] 💀 UI OnDestroy: scene={gameObject.scene.name} " +
                  $"activeInHierarchy={gameObject.activeInHierarchy}\n{Environment.StackTrace}");

        // 清理悬空单例引用，防止 ?. / static 引用放行已销毁对象
        if (Instance == this) Instance = null;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        InitVolumeSliders();
        RegisterButtonSounds();
        AutoBindCriticalButtons();

        // ✅ 兜底补弹（必须放 Start，不能放 OnSceneLoaded：
        //    OnSceneLoaded 在 Start 之前跑，先弹了会被这里的 ShowMainMenu 盖掉）
        if (UI.PendingGameOver)
        {
            UI.PendingGameOver = false;
            Debug.Log("[UI] 📟 补弹失败面板");
            ShowGameOver();
            DisableAdditiveMainMenu();
            return;
        }
        if (UI.PendingVictory)
        {
            UI.PendingVictory = false;
            Debug.Log("[UI] 🏆 补弹胜利面板");
            ShowVictory();
            DisableAdditiveMainMenu();
            return;
        }

        ShowMainMenu();
    }

    /// <summary>注册面板：Inspector 拖的引用优先，找不到再按名字在 Canvas 下查找（支持 inactive）</summary>
    void BindPanelByName(string name, int index)
    {
        // ✅ Inspector 引用优先（用户手动拖入的最可靠）
        RectTransform rt = GetSerializedPanel(index);
        if (rt == null)
        {
            Transform t = _mainMenuCanvas != null ? _mainMenuCanvas.transform.Find(name) : null;
            if (t == null)
            {
                // Canvas 层级可能不同，兜底全场景找（含 inactive）
                foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (tr.name == name) { t = tr; break; }
            }
            rt = t as RectTransform;
        }
        if (rt != null)
        {
            InitPanel(rt, index);
            // ✅ 同步刷新 serialized 引用（场景重载后引用死了 → 重绑时接回来）
            switch ((PanelType)index)
            {
                case PanelType.MainMenu: mainMenu = rt; break;
                case PanelType.LevelSelect: levelSelect = rt; break;
                case PanelType.Help: help = rt; break;
                case PanelType.Settings: settings = rt; break;
                case PanelType.Victory: victory = rt; break;
                case PanelType.GameOver: gameOver = rt; break;
                case PanelType.TeamMode: teamMode = rt; break;
                case PanelType.Waiting: waiting = rt; break;
                case PanelType.ModeSelect: modeSelect = rt; break;
            }
        }
        else Debug.LogWarning($"[UI] ⚠️ 未找到面板: {name}（Inspector 引用为空，且 Canvas 下没有这个名字的对象）");
    }

    // ✅ 面板名 → PanelType 的精确映射（MainMenu.unity 实测对象名）
    // 关键事实：UI 组件挂在 GameManager（DDOL）上，但 Canvas 和所有面板是
    // MainMenu 场景的独立根对象 —— LoadLevel("Level1") 会把 Canvas+面板全部销毁！
    // 所以每次 MainMenu 场景（重新）加载后，必须按名字重新注册 panels[]，
    // 否则 GetPanelSafe 拿到的全是死引用 → 结算面板/分组页全部静默不显示。
    static readonly string[] PanelNames =
    {
        "Image_bg_01_begin",      // 0 MainMenu
        "Image_bg_04_dating",     // 1 LevelSelect
        "Image_bg_05_help",       // 2 Help
        "Image_bg_06_shezhi",     // 3 Settings
        "Image_bg_07_over",       // 4 Victory
        "Image_bg_08_fail",       // 5 GameOver
        "Image_bg_09_yaoqing",    // 6 TeamMode
        "Image_bg_03_RoomCodeBar",// 7 Waiting
        "Image_bg_02_fenzu",      // 8 ModeSelect
        // 竞速结算面板已删除 → 结果显示由 RaceTimerHUD 代码自动生成
    };

    /// <summary>重新缓存 Canvas + 按名字重新注册全部 12 个面板（场景重载后自愈）</summary>
    void RebindAllPanels()
    {
        // 旧 Canvas 已随场景卸载销毁 → 重新缓存
        if (_mainMenuCanvas == null)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.gameObject.scene.name == "MainMenu") { _mainMenuCanvas = c; break; }
            }
        }
        for (int i = 0; i < PanelNames.Length; i++)
            BindPanelByName(PanelNames[i], i);
        Debug.Log($"[UI] 🔄 已重新注册全部面板（Canvas={_mainMenuCanvas?.name}）");
    }

    /// <summary>
    /// ✅ 兜底场景收尾：Additive 加载 MainMenu 后，只禁用它的相机/监听器
    /// （白背景来自 MainMenu 相机；禁用后游戏画面透出来，面板 Overlay 在最上层）
    /// 不卸载场景 —— UnloadSceneAsync 有 DDOL 时序风险，之前导致全黑
    /// </summary>
    void DisableAdditiveMainMenu()
    {
        if (SceneManager.sceneCount <= 1) return;
        var mm = SceneManager.GetSceneByName("MainMenu");
        if (!mm.IsValid() || !mm.isLoaded) return;

        foreach (var root in mm.GetRootGameObjects())
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
            foreach (var al in root.GetComponentsInChildren<AudioListener>(true)) al.enabled = false;
        }
        Debug.Log("[UI] 🧹 已禁用 MainMenu 相机/监听器，面板叠加在游戏画面上");
    }

    /// <summary>
    /// 运行时自动绑定关键按钮 OnClick（绕开 Inspector 手动绑定）
    /// 优先用已序列化的直接引用（最可靠），名字查找作为补充。
    /// </summary>
    void AutoBindCriticalButtons()
    {
        // 先打印场景里所有 Button，做诊断
        Debug.Log("========== 场景中所有 Button 诊断 ==========");
        int btnCount = 0;
        foreach (var btn in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            btnCount++;
            Debug.Log($"  Button[{btnCount}]: name='{btn.name}' | activeSelf={btn.gameObject.activeSelf} | hasListeners={btn.onClick.GetPersistentEventCount() > 0}");
        }
        Debug.Log($"========== 共 {btnCount} 个 Button ==========");

        // ====== 方式 1：用已序列化的直接引用（最可靠）======
        SafeBind(startTeamGameBtn, Btn_StartTeamGame, "startTeamGameBtn");
        SafeBind(leaveRoomBtn, Btn_LeaveRoom, "leaveRoomBtn");
        SafeBind(copyRoomCodeBtn, Btn_CopyRoomCode, "copyRoomCodeBtn");

        // ====== 方式 2：名字查找（补充没序列化的）======
        TryBindByName("One_person", Btn_OnePerson);
        TryBindByName("Persons", Btn_Persons);
        TryBindByName("Room", Btn_CreateRoomQuick);
        TryBindByName("Btn_Enter", Btn_EnterRoom);        // ← 新增：玩家2"进入房间"按钮
        TryBindByName("Btn_Back", Btn_BackToModeSelect);
        TryBindByName("Btn_Start", Btn_StartTeamGame);
        TryBindByName("Btn_Leave", Btn_LeaveRoom);
        TryBindByName("Btn_Copy", Btn_CopyRoomCode);

        // 关卡选择面板（Image_bg_04_dating）里的 Back → 返回分组页（Image_bg_02_fenzu）
        BindLevelSelectBackButton();

        Debug.Log("[UI] AutoBindCriticalButtons 完成");
    }

    /// <summary>
    /// 安全绑定：如果 Button 引用不为 null，清掉旧监听绑新的
    /// </summary>
    void SafeBind(Button btn, UnityEngine.Events.UnityAction action, string fieldName)
    {
        if (btn == null)
        {
            Debug.LogWarning($"[UI] 字段 {fieldName} 为 null，跳过");
            return;
        }
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
        Debug.Log($"[UI] SafeBind: {fieldName} ({btn.name}) → {action.Method.Name}");
    }

    /// <summary>
    /// 名字查找绑定：遍历全场景找匹配名字的 Button
    /// </summary>
    void TryBindByName(string buttonName, UnityEngine.Events.UnityAction action)
    {
        foreach (var btn in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (btn.name == buttonName || btn.name.Contains(buttonName))
            {
                // 如果已经被 SafeBind 绑过（PersistentCalls 存在），不再重复绑
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(action);
                Debug.Log($"[UI] TryBindByName: '{btn.name}' → {action.Method.Name}");
            }
        }
    }

    /// <summary>
    /// 关卡选择面板（Image_bg_04_dating）里的 "Back" 按钮 → 返回分组页（Image_bg_02_fenzu）。
    /// 只在该面板内查找，避免误绑其它面板上同名的 Back 按钮。
    /// </summary>
    void BindLevelSelectBackButton()
    {
        if (levelSelect == null) return;
        foreach (var btn in levelSelect.GetComponentsInChildren<Button>(true))
        {
            if (btn.name != "Back") continue;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(Btn_BackToModeSelect);
            if (AudioManager.Instance != null)
                btn.onClick.AddListener(() => AudioManager.Instance.PlayButton());
            Debug.Log("[UI] 关卡选择 Back 按钮已绑定 → Btn_BackToModeSelect");
            return;
        }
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
        // ✅ 尺寸跟随 panels（12），否则竞速面板索引 9/10/11 越界，
        //    Awake 中断 → 面板没被 SetActive(false) → 开局就显示
        if (originalPositions == null || originalPositions.Length < panels.Length)
        {
            originalPositions = new Vector3[panels.Length];
            originalScales = new Vector3[panels.Length];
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
        SwitchPanel(PanelType.ModeSelect);
    }

    /// <summary>
    /// 模式选择 → 点 One_person：跳关卡选择（单人模式）
    /// </summary>
    public void Btn_OnePerson()
    {
        SwitchPanel(PanelType.LevelSelect);
    }

    /// <summary>
    /// 模式选择 → 点 Persons：跳组队邀请面板（组队模式）
    /// </summary>
    public void Btn_Persons()
    {
        SwitchPanel(PanelType.TeamMode);
    }

    /// <summary>
    /// M2：房主点 Room 按钮 → 连接 Photon → 创建房间
    /// 先切 Waiting 面板显示"连接中..."，等 Photon OnJoinedRoom 回调里拿到真实房间码
    /// </summary>
    public void Btn_CreateRoomQuick()
    {
        Debug.Log("[UI] 🖱️ 房主点了 Room 按钮 → Btn_CreateRoomQuick() 被调用！");
        isHost = true;

        // 乐观设计：房主创建房间先切 Waiting 面板（创建成功/失败会在回调里更新）
        SwitchPanel(PanelType.Waiting);
        // ✅ 用字必须是等待面板字体图集里烘焙过的字符（fonts/mim.txt），
        // "连接"两字不在图集里会显示成方块 → 改用已覆盖的"等待中"
        if (roomCodeText != null) roomCodeText.text = "等待中...";
        if (startTeamGameBtn != null) startTeamGameBtn.interactable = false;

        if (PhotonTeamManager.Instance != null)
            PhotonTeamManager.Instance.CreateRoom();
        else
            Debug.LogError("[UI] ❌ PhotonTeamManager 还没挂到场景里！");
    }

    // ========================================================
    // 🔧 M1 本地模拟调试方法 —— M2 接入 Photon 后已废弃
    // 保留注释，方便回看 M1 是怎么工作的
    // ========================================================

#if false
    public void SimulatePlayer2Join()
    {
        // M1 本地模拟：同一次 Play 里模拟玩家2视角
    }

    void Update()
    {
        // F2 = 模拟玩家2加入（M1 调试快捷键）
    }
#endif

    /// <summary>
    /// 组队邀请面板（Image_bg_09）→ 点 Btn_Back：返回模式选择
    /// </summary>
    public void Btn_BackToModeSelect()
    {
        SwitchPanel(PanelType.ModeSelect);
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
        if (IsTeamHostInRoom) PhotonTurnManager.Instance?.HostSelectLevel("Level1");
        else LoadLevel(1);
    }

    public void Btn_Level2()
    {
        currentLevel = 2;
        if (IsTeamHostInRoom) PhotonTurnManager.Instance?.HostSelectLevel("Level2");
        else LoadLevel(2);
    }

    public void Btn_Level3()
    {
        currentLevel = 3;
        if (IsTeamHostInRoom) PhotonTurnManager.Instance?.HostSelectLevel("Level3");
        else LoadLevel(3);
    }

    public void Btn_Level4()
    {
        currentLevel = 4;
        if (IsTeamHostInRoom) PhotonTurnManager.Instance?.HostSelectLevel("Level4");
        else LoadLevel(4);
    }

    /// <summary>是否联机房主模式（房主在房间里）</summary>
    bool IsTeamHostInRoom => PhotonTeamManager.Instance != null
                          && PhotonNetwork.IsConnectedAndReady
                          && PhotonNetwork.InRoom
                          && PhotonNetwork.IsMasterClient;

    /// <summary>房主点"开始游戏"后的回调 —— 切到关卡选择面板</summary>
    public void OnTeamGameStart()
    {
        SwitchPanel(PanelType.LevelSelect);
        Debug.Log("[UI] 房主开始游戏 → 切关卡选择");
    }

    public void Btn_NextLevel()
    {
        // ✅ 以实际所在场景为准（和"再来一次"同款修复）：
        //    currentLevel 字段只在点关卡选择按钮时更新，
        //    其他路径进关卡时它停在旧值 → "下一关"会跳到错误的关卡。
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName.StartsWith("Level") && int.TryParse(sceneName.Substring(5), out int lv))
            currentLevel = lv;
        Debug.Log($"[UI] ➡️ 下一关：当前在 {sceneName}（第 {currentLevel} 关）");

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
        RaceTimerHUD.NotifySingleOver(); // 单人：本局结束 → 计时定格
        // ✅ 关键：进关卡时 MainMenu Canvas 被隐藏了（OnSceneLoaded），
        // 而 victory 面板是它的子物体 —— 父级不显示，面板永远看不见！
        if (_mainMenuCanvas != null && !_mainMenuCanvas.gameObject.activeSelf)
        {
            _mainMenuCanvas.gameObject.SetActive(true);
            Debug.Log("[UI] ✅ 弹出胜利面板前恢复 MainMenu Canvas 显示");
        }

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
        RaceTimerHUD.NotifySingleOver(); // 单人：本局结束 → 计时定格
        Debug.Log($"[UI] 📟 ShowGameOver 调用, this存活={this != null}, gameOver引用存活={gameOver != null}, Canvas存活={_mainMenuCanvas != null}");
        // ✅ 同上：先恢复 Canvas 显示，否则失败面板看不见
        if (_mainMenuCanvas != null && !_mainMenuCanvas.gameObject.activeSelf)
        {
            _mainMenuCanvas.gameObject.SetActive(true);
            Debug.Log("[UI] ✅ 弹出失败面板前恢复 MainMenu Canvas 显示");
        }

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

        // ✅ 再来一次 = 重载当前所在场景（以实际场景为准，不依赖 currentLevel 字段）。
        //    之前用 currentLevel，但该字段只在点关卡选择按钮时更新，
        //    其他路径进关卡时它还是 1 → 任意关卡点"再来一次"都会跳回第一关。
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName.StartsWith("Level") && int.TryParse(sceneName.Substring(5), out int lv))
            currentLevel = lv; // 同步一下，保证"下一关"逻辑继续正确

        Time.timeScale = 1f; // 防御：若上次退出时暂停过，避免重载后游戏被冻结
        Debug.Log($"[UI] 🔁 再来一次：重载当前场景 {sceneName}");
        SceneManager.LoadScene(sceneName);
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
        // ✅ 结算类面板走 ShowPopup（居中弹窗+缩放弹跳，叠在游戏场景上）
        if (target == PanelType.Victory || target == PanelType.GameOver)
        {
            ShowPopup(target);
            return;
        }

        CanvasGroup targetCG = GetPanelSafe((int)target);
        if (targetCG == null) return;

        // ✅ 修复闭包 bug：必须先把当前面板捕获到局部变量！
        //    原写法在 FadeOut 的 OnComplete（0.3 秒后）里读 currentPanel 字段，
        //    而它早就被改成 target 了 → 回调隐藏的是新面板，旧面板只渐隐
        //    却永远不 SetActive(false) → 旧 UI 不消失、新内容垫在底下
        CanvasGroup fromCG = panels[(int)currentPanel];
        currentPanel = target;

        // ✅ 防御：把目标/旧面板之外所有可见面板强制隐藏
        //    （alpha 残留 / currentPanel 记错 / 场景默认激活，一网打尽）
        for (int i = 0; i < panels.Length; i++)
        {
            var p = panels[i];
            if (p == null || p == targetCG || p == fromCG) continue;
            if (p.gameObject.activeSelf || p.alpha > 0.01f)
            {
                p.DOKill();
                p.alpha = 0f;
                p.blocksRaycasts = false;
                p.gameObject.SetActive(false);
            }
        }

        // ✅ 目标面板置顶：即使有面板没被注册进 panels[]，新内容也保证在最上层
        targetCG.transform.SetAsLastSibling();

        ShowFullScreen(targetCG);

        if (fromCG != null && fromCG != targetCG)
        {
            // 闭包用局部变量 fromCG，不再依赖会被改写的 currentPanel
            FadeOut(fromCG, () =>
            {
                if (fromCG != null) fromCG.gameObject.SetActive(false);
            });
        }
    }

    // ============ 面板引用自愈（修复 MissingReferenceException） ============

    RectTransform GetSerializedPanel(int index)
    {
        switch ((PanelType)index)
        {
            case PanelType.MainMenu: return mainMenu;
            case PanelType.LevelSelect: return levelSelect;
            case PanelType.Help: return help;
            case PanelType.Settings: return settings;
            case PanelType.Victory: return victory;
            case PanelType.GameOver: return gameOver;
            case PanelType.TeamMode: return teamMode;
            case PanelType.Waiting: return waiting;
            case PanelType.ModeSelect: return modeSelect;
            default: return null;
        }
    }

    /// <summary>
    /// 安全取面板：引用失效时用 serialized 字段重建（GameObject 还活着但 CanvasGroup 丢了的情况）；
    /// serialized 引用也死了 → 打诊断日志并返回 null，调用方优雅降级，不再抛 MissingReferenceException。
    /// </summary>
    CanvasGroup GetPanelSafe(int index)
    {
        // ✅ 纵深防御：UI 本体已被 Destroy 时（?. 放行了悬空引用），直接放弃
        if (this == null) return null;

        var cg = panels[index];
        if (cg != null) return cg;

        var rt = GetSerializedPanel(index);
        if (rt != null)
        {
            Debug.LogWarning($"[UI] 🔧 panels[{index}]({(PanelType)index}) 引用失效，从 serialized 字段重建 ({rt.name})");
            InitPanel(rt, index);
            return panels[index];
        }

        Debug.LogError($"[UI] ❌ panels[{index}]({(PanelType)index}) 已销毁且 serialized 引用也失效！" +
            $"UI 实例 {GetInstanceID()} 存活, scene={gameObject.scene.name}");
        return null;
    }

    void ShowPopup(PanelType type)
    {
        int index = (int)type;
        CanvasGroup cg = GetPanelSafe(index);
        if (cg == null) return;
        // 强制复位 transform，防止上次动画残留
        RestorePanelTransform(index);

        cg.gameObject.SetActive(true);
        cg.transform.SetAsLastSibling(); // ✅ 弹窗置顶：单人/竞速结算都保证盖在所有面板之上
        cg.alpha = 0;
        cg.blocksRaycasts = true;  // 动画期间就允许点击
        Vector3 basePos = originalPositions[index];
        cg.transform.localScale = Vector3.one * 0.8f;
        cg.transform.localPosition = basePos + new Vector3(0, 60f, 0);

        // SetLink: 面板销毁时自动终止动画，防止 MissingReference 刷屏
        Sequence seq = DOTween.Sequence().SetLink(cg.gameObject);
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y, scaleDuration).SetEase(Ease.OutBack));
        seq.Join(cg.transform.DOScale(scaleBounce, scaleDuration).SetEase(Ease.OutBack));
        seq.Join(cg.transform.DOScale(1, scaleDuration * 0.5f).SetDelay(scaleDuration));
        // OnComplete 里不再设 blocksRaycasts
    }

    void HidePanel(PanelType type)
    {
        int index = (int)type;
        CanvasGroup cg = GetPanelSafe(index);
        if (cg == null) return;
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];

        Sequence seq = DOTween.Sequence().SetLink(cg.gameObject);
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

        CanvasGroup cg = GetPanelSafe(index);
        if (cg == null) return;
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
        cg.blocksRaycasts = true;  // ← 改了！提前到动画开始就允许点击
        Vector3 basePos = originalPositions[index];
        cg.transform.localScale = Vector3.one * 0.92f;
        cg.transform.localPosition = basePos + new Vector3(0, 40f, 0);

        Sequence seq = DOTween.Sequence().SetLink(cg.gameObject);
        seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));
        seq.Join(cg.transform.DOLocalMoveY(basePos.y, scaleDuration * 1.2f).SetEase(Ease.OutCubic));
        seq.Join(cg.transform.DOScale(1, scaleDuration).SetEase(Ease.OutBack));
        // OnComplete 里不再设 blocksRaycasts，保持动画期间就可点击
    }

    void FadeOut(CanvasGroup cg, TweenCallback onComplete)
    {
        int index = System.Array.IndexOf(panels, cg);
        cg.blocksRaycasts = false;
        Vector3 basePos = originalPositions[index];

        Sequence seq = DOTween.Sequence().SetLink(cg.gameObject);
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
                panels[i].DOComplete(true);
                panels[i].alpha = 0;
                panels[i].blocksRaycasts = false;
                RestorePanelTransform(i);
                panels[i].gameObject.SetActive(false);
            }
        }
    }

    // ==================== 组队模式（M1 本地模拟） ====================

    /// <summary>
    /// 主菜单点"组队模式"按钮 → 进入 TeamModePanel（创建/加入房间）
    /// </summary>
    public void Btn_OpenTeamMode()
    {
        SwitchPanel(PanelType.TeamMode);
    }

    /// <summary>
    /// M2：玩家2输入邀请码点 Enter → 加入房间（只能加入已存在的房间，不能自己创建！）
    /// 设计原则：
    ///   - 验证只做基础的（非空 + 6位数字），"房间是否存在"由 Photon 服务器判断
    ///   - 【关键】不在此处预先 SwitchPanel(Waiting)，必须等 Photon OnJoinedRoom 成功回调里才切面板
    ///   - 如果房间不存在/已满，OnJoinRoomFailed 会触发，UI 留在 TeamMode 面板显示错误
    /// </summary>
    public void Btn_EnterRoom()
    {
        string input = joinRoomCodeInput == null ? "" : joinRoomCodeInput.text.Trim();
        Debug.Log($"[UI] 🖱️ 玩家2点了 Enter 按钮 → Btn_EnterRoom() 被调用！输入房间码='{input}'");

        // 基础验证
        if (string.IsNullOrEmpty(input)) { ShowTeamModeError("请输入邀请码"); return; }
        if (!System.Text.RegularExpressions.Regex.IsMatch(input, @"^\d{6}$"))
        { ShowTeamModeError("邀请码必须是6位数字"); return; }

        // 清除之前的错误提示
        HideTeamModeError();

        // 临时存好状态，等 Photon 回调里用
        isHost = false;
        currentRoomCode = input;

        // 在 TeamMode 面板上显示"加入中..."状态（不切面板！）
        ShowTeamModeJoiningState(true);

        // 调 PhotonTeamManager 加入房间
        if (PhotonTeamManager.Instance != null)
            PhotonTeamManager.Instance.JoinRoom(input);
        else
        {
            Debug.LogError("[UI] ❌ PhotonTeamManager 还没挂到场景里！");
            ShowTeamModeJoiningState(false);
        }
    }

    /// <summary>
    /// TeamMode 面板上的"加入中..."状态提示（临时把错误文字改写成加载提示）。
    /// joining=true 显示"正在连接..."，joining=false 恢复为空。
    /// </summary>
    void ShowTeamModeJoiningState(bool joining)
    {
        if (teamModeErrorText != null)
        {
            teamModeErrorText.gameObject.SetActive(true); // 确保显示（可能被 HideTeamModeError 隐藏过）
            teamModeErrorText.text = joining ? "正在连接房间..." : "";
            teamModeErrorText.color = joining ? Color.white : Color.red;
        }
    }

    /// <summary>
    /// 在 TeamMode 面板上显示错误提示（红色文字）。
    /// 如果 teamModeErrorText 字段没拖，会用 Input_RoomCode 附近查找第一个 TMP 当错误提示。
    /// </summary>
    public void ShowTeamModeError(string msg)
    {
        Debug.LogWarning($"[UI] 邀请码输入错误: {msg}");

        if (teamModeErrorText != null)
        {
            teamModeErrorText.text = msg;
            teamModeErrorText.color = Color.red;
            teamModeErrorText.gameObject.SetActive(true);
        }
        else if (joinRoomCodeInput != null)
        {
            // 退而求其次：用 Console + 把 Input 边框变红提示
            Debug.LogWarning($"[UI] (请在 Inspector 拖 teamModeErrorText 以显示错误提示文字)");
        }
    }

    void HideTeamModeError()
    {
        if (teamModeErrorText != null)
            teamModeErrorText.gameObject.SetActive(false);
    }

    /// <summary>
    /// WaitingPanel → 点"复制房间码"。
    /// 用 GUIUtility.systemCopyBuffer 复制到系统剪贴板
    /// </summary>
    public void Btn_CopyRoomCode()
    {
        if (string.IsNullOrEmpty(currentRoomCode)) return;

        // Unity 编辑器和 Windows 下都能用的复制方式
        TextEditor editor = new TextEditor();
        editor.text = currentRoomCode;
        editor.SelectAll();
        editor.Copy();

        Debug.Log($"[UI] Room code copied: {currentRoomCode}");
    }

    /// <summary>
    /// WaitingPanel（房间等待大厅 Image_bg_03）→ 点"开始游戏"。
    /// 房主先跳到关卡选择（04 页面），选具体关卡后再进游戏。
    /// M1 本地模拟；M2 接入 NGO 时：NetworkManager.SceneManager.LoadScene() 替换掉 SceneManager.LoadScene()
    /// </summary>
    public void Btn_StartTeamGame()
    {
        if (PhotonTeamManager.Instance != null)
            PhotonTeamManager.Instance.StartTeamGame();
    }

    /// <summary>
    /// WaitingPanel（房间等待大厅 Image_bg_03）→ 点"退出房间"。
    /// 调 Photon 断开连接 → 清空本地状态 → 返回模式选择
    /// </summary>
    public void Btn_LeaveRoom()
    {
        if (PhotonTeamManager.Instance != null)
            PhotonTeamManager.Instance.LeaveRoom();

        currentRoomCode = "";
        isHost = false;

        // 清空输入框和错误提示
        if (joinRoomCodeInput != null) joinRoomCodeInput.text = "";
        HideTeamModeError();

        SwitchPanel(PanelType.ModeSelect);
    }

    /// <summary>
    /// 根据当前房间状态，更新 WaitingPanel 上的所有 UI 元素。
    /// M1 本地模拟：
    ///   - 创建房间的人 = Host → 玩家1 显示 "👑房主"
    ///   - 加入房间的人 = Client → 玩家2 显示 "已加入"，玩家1 显示 "玩家1"
    /// </summary>
    void UpdateWaitingPanelUI()
    {
        // M2：从 PhotonNetwork 读真实在线人数（MasterClient 的 View 总是 1，所以 Count > 1 表示有玩家2）
        bool p2Joined = false;
        if (PhotonNetwork.InRoom)
            p2Joined = PhotonNetwork.CurrentRoom.PlayerCount > 1;

        // 房间码
        if (roomCodeText != null)
            roomCodeText.text = currentRoomCode;

        // 玩家状态文字
        if (player1StatusText != null)
        {
            player1StatusText.text = isHost ? "👑房主" : "玩家1";
            player1StatusText.color = isHost ? new Color(1f, 0.85f, 0.3f) : Color.white;
        }

        if (player2StatusText != null)
        {
            player2StatusText.text = p2Joined ? "已加入" : "等待中...";
            player2StatusText.color = p2Joined ? new Color(0.3f, 1f, 0.4f) : new Color(0.6f, 0.6f, 0.6f);
        }

        // 开始按钮：只有房主能看到，且必须等玩家2加入后才能点击
        if (startTeamGameBtn != null)
        {
            startTeamGameBtn.gameObject.SetActive(isHost);

            if (isHost)
            {
                startTeamGameBtn.interactable = p2Joined;
            }
        }
    }

    // ============ PhotonTeamManager 回调方法 ============

    /// <summary>
    /// 房间创建/加入成功后 PhotonTeamManager 通知 UI。
    /// 【关键】玩家2的 JoinRoom 走这里才切 Waiting 面板（回调驱动，不会假成功）。
    /// 房主的 CreateRoom 预先已经切了 Waiting 面板，这里是刷新 UI 状态。
    /// </summary>
    public void OnPhotonJoinedRoom(string roomName, bool masterClient)
    {
        currentRoomCode = roomName;
        isHost = masterClient;

        // 房主预先已经在 Btn_CreateRoomQuick 里切了 Waiting 面板
        // 玩家2是第一次切（回调驱动，确保 JoinRoom 成功才切）
        if (currentPanel != PanelType.Waiting)
            SwitchPanel(PanelType.Waiting);

        Debug.Log($"[UI] ✅ 加入/创建房间成功 code={currentRoomCode} isHost={isHost}");
        UpdateWaitingPanelUI();
    }

    /// <summary>房主创建房间失败（极少发生）</summary>
    public void OnPhotonCreateRoomFailed(string reason)
    {
        Debug.LogError($"[UI] 房主创建房间失败: {reason}");
        isHost = false;
        currentRoomCode = "";
        SwitchPanel(PanelType.ModeSelect); // 回退到模式选择
        ShowTeamModeError($"创建房间失败: {reason}");
    }

    /// <summary>玩家2加入房间失败（邀请码不存在/房间已满）</summary>
    public void OnPhotonJoinRoomFailed(string reason)
    {
        Debug.LogError($"[UI] 玩家2加入房间失败: {reason}");
        isHost = false;
        currentRoomCode = "";

        // UI 应该还在 TeamMode 面板（因为 Btn_EnterRoom 不预先切面板）
        // 如果意外跳到了别的面板，强制切回 TeamMode 让用户看到错误
        if (currentPanel != PanelType.TeamMode)
            SwitchPanel(PanelType.TeamMode);

        ShowTeamModeError(reason); // 红色错误提示留在 TeamMode 面板上
    }

    /// <summary>有新玩家加入房间</summary>
    public void OnRemotePlayerConnected()
    {
        Debug.Log("[UI] 🎮 玩家2已加入房间");
        UpdateWaitingPanelUI();
    }

    /// <summary>玩家离开房间</summary>
    public void OnRemotePlayerDisconnected()
    {
        Debug.Log("[UI] 🚪 玩家2离开了");
        UpdateWaitingPanelUI();
    }
}