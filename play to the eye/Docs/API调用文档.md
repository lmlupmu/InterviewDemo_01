# 《play to the eye》API 调用手册

> **定位**：本文档讲解 `Assets\Scripts\` 下 13 个脚本**代码里实际出现的每一个外部 API**（Unity 引擎、TMPro、DOTween、Photon PUN 2、System 标准库）。
> 与《脚本讲解文档.md》互补：那份讲"每个脚本做什么"，这份讲"代码里调用的每个 API 是什么意思"。
> 所有"在本项目中的用法"均引用真实调用处，格式为 `脚本名.方法名`。只收录代码中实际出现的 API，没有用到的一律不写。

---

## 一、API 总览

| 库（命名空间）                                                | 用途                              | 涉及脚本数 | 条目数     |
| ------------------------------------------------------ | ------------------------------- | ----- | ------- |
| UnityEngine（核心引擎，含 UI / EventSystems）                  | 生命周期、对象操作、物理、输入、场景、数学、时间、音频、持久化 | 13    | 72      |
| TMPro                                                  | 文本渲染、输入框、动态字体                   | 3     | 6       |
| DG.Tweening（DOTween）                                   | 面板/按钮缓动动画                       | 1     | 11      |
| Photon PUN 2（Pun + Realtime + ExitGames.Client.Photon） | 联机核心：连接、房间、属性同步、回调、网络对象、RPC、时钟  | 9     | 39      |
| System（标准库）                                            | 协程迭代器、集合、正则、诊断                  | 5     | 11      |
| **合计**                                                 |                                 |       | **139** |

---

## 二、UnityEngine 引擎 API

### 2.1 生命周期回调与编译特性

> 这些方法**不由你手动调用**，由 Unity 引擎在特定时机自动触发。它们是 MonoBehaviour 的"魔法方法"，名字写错（大小写）就不会被调用，且不报错——初学者第一大坑。

#### `Awake()` —— UnityEngine.MonoBehaviour

- **作用**：对象被创建（场景加载 / Instantiate）时立即调用一次，**早于 Start**，且即使对象处于 inactive 也会调用。适合做单例初始化、组件缓存。
- **在本项目中的用法**：所有单例管理器都在 Awake 里抢注单例：`PhotonTurnManager.Awake`、`PhotonTeamManager.Awake`、`UI.Awake`、`RaceTimerHUD.Awake`、`AudioManager.Awake`；`BallSync.Awake` 用来把刚体初始化为 kinematic。
- **注意事项/坑**：
  - 标准单例防重复写法：`if (Instance != null && Instance != this) { Destroy(gameObject); return; }`。注意第二个重复实例执行了 `Destroy(gameObject)` 后**代码还会继续跑到方法尾**，所以必须紧跟 `return`。
  - `PhotonTurnManager.Awake` / `PhotonTeamManager.Awake` / `UI.Awake` 里 `Instance == null` 的判断依赖 Unity 的**假 null**机制（旧实例被销毁后 == null 为 true），代码注释明确写了 `bool firstInstance = Instance == null; // Unity 假 null：旧实例已被销毁`。

#### `Start()` —— UnityEngine.MonoBehaviour

- **作用**：第一次 Update 前调用一次（对象激活后才调）。比 Awake 晚，此时同场景其它对象的 Awake 都已完成，适合做依赖其它对象初始化结果的查找。
- **在本项目中的用法**：`SlingShot.Start`（生成球、缓存 Camera/LineRenderer）、`UI.Start`（音量滑块初始化、按钮绑定、补弹结算面板）、`BallSync.Start`（注释写明"让 Photon 状态稳定后再判断所有权"）、`GameFailDetector.Start`（找球和弹弓）、`AudioManager.Start`（加载音量并播放 BGM）。
- **注意事项/坑**：本项目踩过 **Start 时序不保证** 的坑——`GameFailDetector.TryFindBall` 的注释写明"竞速模式下球是 SlingShot.Start 动态 Instantiate 的，本组件的 Start 可能先跑 → 找不到"，所以用了每帧惰性补找。同理 `BallSync.Start` 的注释："Start 比 Awake 晚一帧，让 Photon 状态（Instantiated 所有权）稳定"。

#### `Update()` —— UnityEngine.MonoBehaviour

- **作用**：每帧调用一次，帧率不固定。放输入检测、状态轮询。
- **在本项目中的用法**：`SlingShot.Update`（鼠标点球检测、停稳解锁、对方球隐藏兜底、掉屏失败检测）、`RaceTimerHUD.Update`（计时刷新）、`GameFailDetector.Update`（超时/闲置失败判定）、`Rotatebyitself.Update`（自转）、`ConveyorLoop.cs` 的 `ConveyorBackForth.Update`（方块往返移动）。

#### `OnEnable()` —— UnityEngine.MonoBehaviour

- **作用**：对象每次被激活时调用（激活→禁用→再激活会反复触发）。
- **在本项目中的用法**：`GameFailDetector.OnEnable` 和 `WinTrigger.OnEnable` 都用来重置 `static bool _triggered` 防重复标志。
- **注意事项/坑**：`Wintrigger.cs` 注释强调"每次场景加载（触发器重新 Enable）必须重置！否则第一局通关后 _triggered 卡在 true，第二局永远弹不出胜利面板"——**static 字段跨场景存活**，必须自己找重置时机。

#### `OnDestroy()` —— UnityEngine.MonoBehaviour

- **作用**：对象被销毁时调用一次（场景卸载、Destroy、退出 Play）。
- **在本项目中的用法**：`UI.OnDestroy` 做两件事：清空静态单例 `Instance`，退订 `SceneManager.sceneLoaded` 事件，并打印 `Environment.StackTrace` 用于排查"谁销毁了 UI"。
- **注意事项/坑**：`SceneManager.sceneLoaded` 是**静态事件**，订阅方不退订时，事件会一直持有对已销毁对象的引用——下一个场景加载时 Unity 会对一个 C# 空壳对象调用回调（假 null 判断也拦不住 `?.`，见第七章），所以 DDOL 或单例对象退订静态事件是必须的收尾。

#### `OnTriggerEnter2D(Collider2D other)` —— UnityEngine.MonoBehaviour

- **作用**：2D 触发器碰撞开始的回调。要求双方至少一方勾选 Is Trigger，且至少一方带 Rigidbody2D。
- **在本项目中的用法**：`Wintrigger.OnTriggerEnter2D`（球碰终点判通关）、`PowerUpReset.OnTriggerEnter2D`（球碰星星加发射次数）。
- **注意事项/坑**：`Wintrigger.cs` 注释解释了为什么只让 Host/Offline 触发：玩家2（Client）的球是同步过来的 isKinematic，"OnTriggerEnter2D 在 Client 那边可能因为同步帧精度漏触发"。

#### `OnCollisionEnter2D(Collision2D collision)` —— UnityEngine.MonoBehaviour

- **作用**：2D **实体**碰撞（非 Trigger）开始时回调，参数里有碰撞点、相对速度等。
- **在本项目中的用法**：`BallCollisionAudio.OnCollisionEnter2D`——球撞到任何东西就 `AudioManager.Instance?.PlayLand()` 播落地音。
- **注意事项/坑**：本项目用法极简（不看碰撞对象是谁），任何碰撞都会响；另外物理碰撞回调在 FixedUpdate 后的物理循环里触发，频率与帧率无关，音效重叠交给 PlayOneShot 处理。

#### `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` —— UnityEngine.RuntimeInitializeOnLoadMethodAttribute

- **作用**：静态方法上加此特性，进入 Play 后、首场景加载完成后引擎自动调用它，**不需要场景里有任何对象挂着这段代码**。
- **在本项目中的用法**：三个"运行时自建管理器"全靠它：`PhotonTurnManager.AutoCreateManager`、`PhotonTeamManager.AutoCreateManager`、`RaceTimerHUD.AutoCreate`——`new GameObject(...)` 再 `AddComponent<T>()`。
- **注意事项/坑**：`PhotonTurnManager.cs` 顶部注释记录了不加它的惨案："之前这个组件既没挂到任何场景、也没有自动创建，导致 Instance 永远是 null，房主点关卡按钮时 `PhotonTurnManager.Instance?.HostSelectLevel(...)` **静默失败**！"。`?.` 会吞掉 null 不报错，这种 bug 极难发现。

#### `[RequireComponent(typeof(X))]` —— UnityEngine.RequireComponentAttribute

- **作用**：加在类上，Unity 挂该组件时自动补挂依赖组件，防忘配。
- **在本项目中的用法**：`SlingShot`（要求 PhotonView）、`BallSync`（要求 PhotonView + Rigidbody2D）。

---

### 2.2 对象操作：创建 / 销毁 / 查找 / 组件

#### `Destroy(Object obj)` —— UnityEngine.Object

- **作用**：销毁对象（默认帧末生效）。销毁 GameObject 会连带销毁其全部子物体与组件。
- **在本项目中的用法**：
  - 单例防重复：`PhotonTurnManager.Awake`、`PhotonTeamManager.Awake`、`UI.Awake`、`RaceTimerHUD.Awake`、`AudioManager.Awake` 里 `Destroy(gameObject)`；
  - 删场景预置旧球：`SlingShot.Start` 的 `Destroy(legacyBall)`；
  - 拾取消耗：`Wintrigger.OnTriggerEnter2D`、`PowerUpReset.OnTriggerEnter2D` 里碰到的触发器自杀。
- **注意事项/坑**：`Destroy` 在帧末才真正执行，同帧内 `!= null` 判断可能仍为 true。

#### `Instantiate(Object original, Vector3 position, Quaternion rotation)` —— UnityEngine.Object

- **作用**：克隆一个 prefab/对象到场景。
- **在本项目中的用法**：`SlingShot.Start` 单机兜底分支：`ball = Instantiate(prefab, transform.position, Quaternion.identity)`，prefab 来自 `Resources.Load<GameObject>("Player")`。
- **注意事项/坑**：本地 `Instantiate` 生成的对象**没有网络身份**（无 PhotonView 所有权的远端同步），所以联机分支必须换成 `PhotonNetwork.Instantiate`（见第五章）。

#### `DontDestroyOnLoad(Object obj)` —— UnityEngine.Object

- **作用**：让对象在场景切换时存活，被移入引擎的 "DontDestroyOnLoad" 特殊场景。
- **在本项目中的用法**：五个常驻管理器全部调用：`PhotonTurnManager.Awake`、`PhotonTeamManager.Awake`、`UI.Awake`、`RaceTimerHUD.Awake`、`AudioManager.Awake`。
- **注意事项/坑（本项目最深的坑之一）**：`UI.Awake` 注释完整记录了断言 `'m_GameObjects.find(...) == m_GameObjects.end()'` 的根因：**PUN 的 LoadLevel 和本地场景加载同帧重叠时，Awake 运行期间场景可能正在被卸载，此时调 DontDestroyOnLoad 会操作一个引擎内部已注销的对象**。注释还指出 `scene.name` 检查防不住这个时序，`scene.isLoaded` 才行，最终防御写法：
  
  ```csharp
  if (firstInstance && gameObject.scene.isLoaded && gameObject.scene.name != "DontDestroyOnLoad")
      DontDestroyOnLoad(gameObject);
  ```
  
  另一个衍生坑：DDOL 对象引用的场景物体（UI 的 Canvas/面板属于 MainMenu 场景）会随场景销毁，留下悬空引用，所以 `UI` 需要每次场景加载后重绑面板（`RebindAllPanels`）。

#### `FindObjectOfType<T>()` —— UnityEngine.Object

- **作用**：全场景找第一个 T 类型（含 active 状态的）活对象。慢，别每帧调用。
- **在本项目中的用法**：`PhotonTeamManager.OnJoinedRoom/OnCreateRoomFailed/OnJoinRoomFailed/OnPlayerEnteredRoom/OnPlayerLeftRoom/StartTeamGame`（找 UI）、`PhotonTurnManager.OnRoomPropertiesUpdate`（找 SlingShot）、`SlingShot.Update`、`GameFailDetector.Start`、`Wintrigger.OnTriggerEnter2D`、`PowerUpReset.OnTriggerEnter2D`、`RaceTimerHUD.Update`、`UI.Awake`（找 Canvas 兜底）。
- **注意事项/坑**：
  - `UI.Awake` 注释："Photon Additive LoadLevel 后 FindObjectOfType 找到 Level1 里的 Canvas 关错了对象！"——当存在多个同类对象时结果不可控，所以 UI 改为**缓存** `_mainMenuCanvas`。
  - 官方新推荐 `FindFirstObjectByType` / `FindObjectsByType`，本项目 `UI.cs` 用的就是新版 `FindObjectsByType`，而其余脚本仍用旧版 `FindObjectOfType`。







#### `FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)` —— UnityEngine.Object

- **作用**：找场景中**所有** T 类型对象；第一个参数决定是否包含 inactive 对象，第二个参数决定是否排序（None 最快）。
- **在本项目中的用法**：`UI.Awake`（找全部 Canvas）、`UI.RebindAllPanels`、`UI.RegisterButtonSounds`（扫全部 Button 绑点击音效）、`UI.AutoBindCriticalButtons` / `TryBindByName`（扫全部 Button 绑 OnClick）、`UI.BindPanelByName`（兜底扫全部 Transform 按名字找面板）。
- **注意事项/坑**：`FindObjectsInactive.Include` 是 UI"场景重载后面板引用自愈"的关键——刚加载的场景里很多面板默认 inactive，默认版本（只找 active）会漏掉它们。

#### `GameObject.Find(string name)` —— UnityEngine.GameObject

- **作用**：按名字找**激活中**的对象（路径写法 `A/B` 支持子层级）。
- **在本项目中的用法**：`SlingShot.Start`：`GameObject.Find("Player")` 找场景预置旧回合制球并删除。
- **注意事项/坑**：注释特意写明 "GameObject.Find(\"Player\") **精确匹配**，不会误删 \"Player(Clone)\""——`PhotonNetwork.Instantiate` 生成的球名字带 `(Clone)` 后缀，两个查找名天然区分。对 inactive 对象 Find 找不到（SlingShot 需要删的是激活的旧球，无碍）。

#### `GameObject.FindGameObjectWithTag(string tag)` —— UnityEngine.GameObject

- **作用**：按 Tag 找第一个激活对象。
- **在本项目中的用法**：`GameFailDetector.TryFindBall`：`GameObject.FindGameObjectWithTag("Ball")`，且是**惰性找球**（每帧补找直到成功，见 Start 时序坑）。

#### `GameObject.FindGameObjectsWithTag(string tag)` —— UnityEngine.GameObject

- **作用**：按 Tag 找**全部**激活对象，返回数组（找不到返回空数组，不是 null）。
- **在本项目中的用法**：`SlingShot.Update`：每 30 帧（`Time.frameCount % 30 == 0`）扫一遍所有 "Ball" tag 对象，强制隐藏不属于本机的对方的球。
- **注意事项/坑**：注释说明这是**兜底**——"BallSync.Start 的隐藏依赖 Start 时序，万一失效（Instantiation 事件到达时机特殊、对象被重新激活等）这里无条件盖住"。

#### `Component.CompareTag(string tag)` / `GameObject.CompareTag(string tag)` —— UnityEngine

- **作用**：判断对象是否带某 Tag。
- **在本项目中的用法**：`Wintrigger.OnTriggerEnter2D` 的 `other.CompareTag("Ball")`、`PowerUpReset.OnTriggerEnter2D` 同款。
- **注意事项/坑**：请用 `CompareTag` 而不是 `gameObject.tag == "Ball"`——前者不分配字符串、写错 tag 名直接报错而非静默 false。

#### `GameObject.SetActive(bool value)` —— UnityEngine.GameObject

- **作用**：激活/禁用对象。禁用后 Update 等回调停跑、渲染消失、（默认）物理不参与，但对象和全部引用仍在。
- **在本项目中的用法**：`BallSync.Start`（隐藏对方的球）、`UI.InitPanel/SwitchPanel/ShowPopup/ShowGameOver/ShowVictory/HidePanel/ShowMainMenu/OnSceneLoaded`（面板显隐的核心手段）、`SlingShot.Update`（隐藏对方球兜底）、`UI.UpdateWaitingPanelUI`（`startTeamGameBtn.gameObject.SetActive(isHost)` 控制按钮对非房主隐藏）。

#### `GameObject.AddComponent<T>()` —— UnityEngine.GameObject

- **作用**：给对象动态挂组件并返回引用。
- **在本项目中的用法**：
  - 自建管理器：`PhotonTurnManager.AutoCreateManager` / `PhotonTeamManager.AutoCreateManager` / `RaceTimerHUD.AutoCreate`；
  - `RaceTimerHUD.BuildCanvas`：运行时凭空搭 UI——`AddComponent<Canvas>()` + `CanvasScaler` + `GraphicRaycaster` + `TextMeshProUGUI`；
  - `AudioManager.Awake`：动态挂两个 `AudioSource`；
  - `UI.RegisterButtonHoverAnim`：给按钮补挂 `EventTrigger`；`UI.InitPanel`：给面板补挂 `CanvasGroup`。

#### `Component.GetComponent<T>()` —— UnityEngine.Component

- **作用**：取同一对象上挂的 T 组件，没有返回 null。
- **在本项目中的用法**：遍布全部脚本，典型如 `SlingShot.Start`（PhotonView/LineRenderer）、`SlingShot.DragBall` 后半段用的 `ball.GetComponent<Rigidbody2D>()`、`BallSync.Awake`、`GameFailDetector.TryFindBall`、`UI.RegisterButtonHoverAnim`（RectTransform）、`GameFailDetector.TriggerGameOver`（ball 的 PhotonView）。

#### `Component.GetComponentsInChildren<T>(bool includeInactive)` —— UnityEngine.Component

- **作用**：取自身及**所有子孙**对象上的 T 组件；参数控制是否包含 inactive 子物体。
- **在本项目中的用法**：`UI.DisableAdditiveMainMenu`：`root.GetComponentsInChildren<Camera>(true)` / `<AudioListener>(true)` 把 Additive 加载进来的 MainMenu 场景里的相机和监听器全禁掉（注释说明不卸载场景是因为 "UnloadSceneAsync 有 DDOL 时序风险，之前导致全黑"）。

#### `Resources.Load<T>(string path)` —— UnityEngine.Resources

- **作用**：从 `Assets/Resources/` 目录按路径加载资源（运行时），路径**不带扩展名**。
- **在本项目中的用法**：
  - `SlingShot.Start`：`Resources.Load<GameObject>("Player")` 加载球 prefab 用于单机本地 Instantiate；
  - `RaceTimerHUD.BuildCanvas`：`Resources.Load<Font>("FZJINCTJF_CU")` 加载中文 TTF。
- **注意事项/坑**：
  - `PhotonNetwork.Instantiate` 的 prefab **必须**位于 Resources 目录（PUN 要能按资源名在网络两端找到它），这正是球 prefab 放在 Resources 的原因；
  - `RaceTimerHUD` 注释解释了为什么动态建字体："默认 LiberationSans SDF 没有中文字形（显示成方块+刷警告）"。

#### `Object.GetInstanceID()` —— UnityEngine.Object

- **作用**：取引擎分配的实例 ID，用于诊断日志区分同名对象。
- **在本项目中的用法**：`UI.GetPanelSafe` 报错日志里打印 `UI 实例 {GetInstanceID()} 存活`，判断是不是残留的旧实例在报错。

#### `TextEditor`（`.text` / `SelectAll()` / `Copy()`） —— UnityEngine

- **作用**：Unity 内置文本编辑器工具类，借助它的 Copy 把字符串放进**系统剪贴板**。
- **在本项目中的用法**：`UI.Btn_CopyRoomCode`：
  
  ```csharp
  TextEditor editor = new TextEditor();
  editor.text = currentRoomCode;
  editor.SelectAll();
  editor.Copy();
  ```
- **注意事项/坑**：`TextEditor` 是 `new` 出来的纯 C# 类（不是组件）；`GUIUtility.systemCopyBuffer = text` 是更常见的等价写法（本文件注释里提到，代码实际用的是 TextEditor 方案）。

#### 常用属性速查（UnityEngine.Component / GameObject / Transform）

- `Component.gameObject` / `Component.transform`：组件反查宿主对象/变换。
- `GameObject.name`：对象名。用于：按名找按钮 `btn.name.Contains(buttonName)`（`UI.TryBindByName`）、诊断日志（多处）、判断场景 Canvas `c.gameObject.scene.name == "MainMenu"`（`UI.Awake`）。
- `GameObject.activeSelf` / `activeInHierarchy`：自身激活位 / 在层级中实际是否激活（父级隐藏时 activeInHierarchy 为 false 但 activeSelf 仍 true）。用于：`UI.SwitchPanel` 的残留面板清理 `p.gameObject.activeSelf || p.alpha > 0.01f`、`SlingShot.Update` 的 `b.activeSelf`、`UI.OnDestroy` 探针日志。
- `Transform.position` / `localPosition` / `localScale`：世界坐标 / 父级局部坐标 / 缩放。写场景：`SlingShot.DragBall` 的 `ballRb.MovePosition(launchPoint + direction)` 前后读球位、`ConveyorBackForth.Update` 直接写 `targetCube.localPosition`、面板动画读写 `rt.localPosition/rt.localScale`（`UI.RestorePanelTransform`）、`UI.ShowPopup` 里 `cg.transform.localScale = Vector3.one * 0.8f`。
- `Transform.SetParent(Transform parent, bool worldPositionStays)`：挂父级。`RaceTimerHUD.BuildCanvas` 的 `textGO.transform.SetParent(canvasGO.transform, false)`——`false` 表示保留局部坐标（新建 UI 的标准姿势）。
- `Transform.Rotate(float x, float y, float z)`：绕自身轴旋转。`Rotatebyitself.Update` 的 `transform.Rotate(0, 0, speed * Time.deltaTime)`（每帧增量式自转）。
- `Transform.Find(string name)`：**只在直接子层级**按名找。`UI.BindPanelByName` 的 `_mainMenuCanvas.transform.Find(name)`——找不到时才升级为全场景扫描。
- `Transform.SetAsLastSibling()`：把 UI 元素移到同级最后（渲染最上层）。`UI.SwitchPanel` / `UI.ShowPopup` 置顶新面板："即使有面板没被注册进 panels[]，新内容也保证在最上层"。
- `foreach (Transform child in transform)`：Transform 实现了 IEnumerable，可直接迭代**直接子物体**。`UI.Awake` 的"Canvas 根级对象诊断"循环用它扫出未注册的面板并 `SetActive(false)`。
- `GameObject.scene` / `Scene.isLoaded` / `Scene.name`：对象所属场景及其状态。`UI.Awake` 的 DDOL 防御条件、`UI.OnDestroy` / `GetPanelSafe` 的诊断日志都在用（Scene 结构体详见 2.3）。
- `Object.ToString` 隐式使用：日志里直接打印对象（如 `Debug.Log($"[TurnMgr] 📡 Room 属性变了: {propertiesThatChanged}")`）。

---

### 2.3 场景管理（UnityEngine.SceneManagement）

#### `SceneManager.sceneLoaded`（事件） —— UnityEngine.SceneManagement.SceneManager

- **作用**：**静态事件**，任意场景加载完成（含 Additive）后触发，签名 `void(Scene scene, LoadSceneMode mode)`。它与 `OnSceneLoaded` 消息方法（本项目没用到）不同：静态事件需要**手动订阅和退订**。
- **在本项目中的用法**：`UI.Awake` 订阅 `SceneManager.sceneLoaded += OnSceneLoaded;`，`UI.OnDestroy` 退订 `-=`。`UI.OnSceneLoaded` 承担了三大职责：① MainMenu 场景（重）载入后重绑面板 + 恢复 Canvas 显示 + 处理 pendingPanel（含 `PhotonTeamManager.Instance?.LeaveRoom()` 退出残局房间）；② 进入 `Level*` 场景时隐藏 MainMenu Canvas；③ 每次都 `RegisterButtonSounds()`。
- **注意事项/坑**：
  - 本项目 UI 是 DDOL 的，但它的面板/Canvas 是场景物体——所以"场景（重新）加载后必须按名字重新注册 panels[]"（`UI.RebindAllPanels` 注释），否则全是死引用、结算面板静默不显示。
  - `mode == LoadSceneMode.Additive` 分支说明：竞速结算面板是叠加加载的，此时"只重绑面板，不切面板"。
  - 静态事件不退订的后果见 `OnDestroy` 条目。

#### `SceneManager.LoadScene(string sceneName)` —— UnityEngine.SceneManagement.SceneManager

- **作用**：同步加载场景（旧场景立刻卸载）。**只影响本机**。
- **在本项目中的用法**：
  - `UI.LoadLevel`（单人进关）、`UI.Btn_Restart`（重载当前关）、`UI.GoToLobby`（回主菜单）；
  - `PhotonTurnManager.OnPlayerLeftRoom`：比赛已出结果且**房主离开**时，剩下的玩家2 本地 `SceneManager.LoadScene("MainMenu")` 自救回大厅。
- **注意事项/坑**：联机时直接调它是"各切各的场景"，所以项目联机切场景一律走 `PhotonNetwork.LoadLevel`（第五章），只有"对方已离开房间"的自救路径才允许本地 LoadScene。

#### `SceneManager.LoadSceneAsync(string sceneName, LoadSceneMode loadSceneMode)` —— UnityEngine.SceneManagement.SceneManager

- **作用**：异步加载场景；`LoadSceneMode.Additive` 表示**叠加**到当前场景而不卸载旧场景。
- **在本项目中的用法**：`GameFailDetector.TriggerGameOver` 和 `Wintrigger.OnTriggerEnter2D` 的兜底分支——直接从关卡场景启动 Play 时 UI 不存在，于是 `SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive)` 把主菜单叠加进来补弹结算面板，**不清空游戏场景**。
- **注意事项/坑**：Additive 进来的 MainMenu 带自己的相机（白背景）会盖住游戏画面——`UI.DisableAdditiveMainMenu` 事后只禁用它的相机/AudioListener，注释写明"不卸载场景——UnloadSceneAsync 有 DDOL 时序风险，之前导致全黑"。

#### `SceneManager.GetActiveScene()` —— UnityEngine.SceneManagement.SceneManager

- **作用**：取当前激活场景（多场景叠加时指"主"场景）。
- **在本项目中的用法**：`UI.Btn_NextLevel` / `UI.Btn_Restart` 用它读 `scene.name` 解析当前关卡号（注释："以实际所在场景为准……currentLevel 字段只在点关卡选择按钮时更新，其他路径进关卡时它停在旧值 → '下一关'会跳到错误的关卡"）；`RaceTimerHUD.Update` 用 `scene.handle` 检测换场景并复位计时状态。

#### `SceneManager.GetSceneByName(string sceneName)` / `SceneManager.sceneCount` —— UnityEngine.SceneManagement.SceneManager

- **作用**：按名取 Scene 结构体；取当前加载中的场景总数。
- **在本项目中的用法**：`UI.DisableAdditiveMainMenu`：`if (SceneManager.sceneCount <= 1) return;` 判断没有叠加场景；`GetSceneByName("MainMenu")` 拿到后检查 `mm.IsValid() && mm.isLoaded` 再遍历其根对象。

#### `Scene`（结构体：`name` / `isLoaded` / `IsValid()` / `handle` / `GetRootGameObjects()`） —— UnityEngine.SceneManagement.Scene

- **作用**：场景的轻量句柄。`name` 场景名、`isLoaded` 是否加载完成、`IsValid()` 句柄是否有效、`handle` 整数句柄（每场景唯一，可用于"换场景了吗"的低成本判断）、`GetRootGameObjects()` 返回根级对象数组。
- **在本项目中的用法**：
  - `handle`：`RaceTimerHUD.Update` 的 `if (scene.handle != lastSceneHandle)` 换局复位；
  - `GetRootGameObjects()`：`UI.DisableAdditiveMainMenu` 遍历 MainMenu 根对象找 Camera/AudioListener；
  - `isLoaded` / `name`：`UI.Awake` 的 DontDestroyOnLoad 竞态防御 + `gameObject.scene.isLoaded`；
  - `gameObject.scene.name`：`UI.OnDestroy` / `GetPanelSafe` 诊断日志、`UI.Awake` 面板归属判断。
- **注意事项/坑**：Scene 是结构体，`scene.handle` 之类的比较是按值；`gameObject.scene` 拿到的场景在对象被移入 DontDestroyOnLoad 后会显示名为 `"DontDestroyOnLoad"` 的特殊场景——这正是 `UI.Awake` 防御条件里排除它的原因。

---

### 2.4 物理（Rigidbody2D / Collider2D / Physics2D）

#### `Rigidbody2D`（核心属性） —— UnityEngine.Rigidbody2D

- `isKinematic`（bool）：运动学刚体——**不受物理（重力/碰撞冲量）影响**，只能靠代码移动。本项目用它"锁球"：`SlingShot.Start` 把待发射的球锁住 `ballRb.isKinematic = true`，发射前解锁 `= false`；`BallSync.Awake` 初始化时同样锁住。
  - 坑（`BallSync.Awake` 注释）："isKinematic=true 就足够稳住球（kinematic 刚体不受重力影响）。**不能在这里设 gravityScale=0**！单机模式依赖 Inspector 里的 gravityScale（=1），清零会导致发射后球失去重力直线飘走。"
- `velocity`（Vector2）：线速度。三处用途：`SlingShot.DragBall` 发射前 `ballRb.velocity = Vector2.zero` 清速（保证 AddForce 结果纯净）；`SlingShot.Update` 的停稳检测 `ballRb.velocity.magnitude < slowThreshold`；`GameFailDetector.Update` 的闲置判定同款。
- `angularVelocity`（float）：角速度。`BallSync.Awake` 清零、`BallSync.OnPhotonSerializeView` 同步项之一。
- `gravityScale`（float）：重力倍率。`SlingShot.DragBall` 发射时显式 `ballRb.gravityScale = 1`（注释："原版靠 Inspector 默认值，现在必须显式设"）、boost 模式中先 0（冻结漂浮）后 1；`SlingShot.RemoteReset` 置 0 稳球。
- `constraints`（RigidbodyConstraints2D）：轴向自由度锁。`SlingShot.DragBall` boost 分支 `RigidbodyConstraints2D.FreezeAll`（全冻结、鼠标只选方向），松手时 `RigidbodyConstraints2D.None` 解冻。
- `mass`（float）：质量，决定同样冲量产生的速度。`SlingShot.DragBall` 轨迹预览用 `launchForce / ballRb.mass` 反算初速度，"保证预览与实际飞行轨迹一致"。

#### `Rigidbody2D.MovePosition(Vector2 position)` —— UnityEngine.Rigidbody2D

- **作用**：把（推荐 kinematic 的）刚体**按物理系统节奏**移动到目标位置，比直接写 transform.position 更能保持物理连续性。
- **在本项目中的用法**：`SlingShot.DragBall` 拉弓时 `ballRb.MovePosition(launchPoint + direction)` 让球跟手；拉太短松手时 `ballRb.MovePosition(launchPoint)` 弹回锚点；`SlingShot.RemoteReset` 同款复位。

#### `Rigidbody2D.AddForce(Vector2 force, ForceMode2D mode)` —— UnityEngine.Rigidbody2D

- **作用**：给刚体施加力。`ForceMode2D.Impulse` 表示"瞬时冲量"——一步生效（速度直接跳变），适合发射；普通 Force 是持续力（本项目未用）。
- **在本项目中的用法**：`SlingShot.DragBall` 两种发射：拉伸力度 `AddForce(pullDirection.normalized * pullDirection.magnitude * launchForce, ForceMode2D.Impulse)`（拉得越远越猛）、星星二次发射固定力度 `AddForce(launchDir.normalized * launchForce, ForceMode2D.Impulse)`。
- **注意事项/坑**：每次发射前都先 `velocity = Vector2.zero` 清掉残余速度，否则冲量叠加在旧速度上弹道会偏。

#### `Physics2D.gravity` —— UnityEngine.Physics2D

- **作用**：全局重力向量（默认 `(0, -9.81)`）。
- **在本项目中的用法**：`SlingShot.DrawTrajectory` 抛物线预览公式 `pos = startPos + v*t + 0.5f * Physics2D.gravity * t * t`——直接读引擎重力保证预览与实际一致。

#### `Physics2D.OverlapPoint(Vector2 point)` —— UnityEngine.Physics2D

- **作用**：检测世界坐标 point 处是否有碰撞体（返回 Collider2D 或 null），常用于"点到了哪个物体"。
- **在本项目中的用法**：`SlingShot.Update`：`Collider2D hit = Physics2D.OverlapPoint(mousePos); if (hit != null && hit.gameObject == ball)`——鼠标点到球才开始拉弓。
- **注意事项/坑**：前提是球上有 Collider2D 且未被禁用；`ScreenToWorldPoint` 先把屏幕坐标换成世界坐标再查询（两步不能颠倒）。

#### `Collider2D`（参数用法） —— UnityEngine.Collider2D

- **作用**：2D 碰撞体基类；回调参数里用 `.gameObject`（反查宿主）、`.CompareTag()`（判 tag）、`GetComponent<T>()`（取同对象其它组件）。
- **在本项目中的用法**：`SlingShot.Update` 的 `hit.gameObject == ball`；`Wintrigger.OnTriggerEnter2D` 的 `other.CompareTag("Ball")` + `other.GetComponent<BallSync>()`；`PowerUpReset.OnTriggerEnter2D` 同款 CompareTag。

#### `Quaternion.identity` —— UnityEngine.Quaternion

- **作用**：表示"无旋转"的四元数常量（欧拉角 0,0,0）。
- **在本项目中的用法**：`SlingShot.Start` 两种生成球都传 `Quaternion.identity`（球不需要初始旋转）。

#### `Collision2D` —— UnityEngine.Collision2D

- **作用**：`OnCollisionEnter2D` 的参数，含碰到的碰撞体、接触点、相对速度。
- **在本项目中的用法**：`BallCollisionAudio.OnCollisionEnter2D` 仅把参数当"有碰撞发生"的信号，未读细节字段。

---

### 2.5 相机与输入

#### `Camera.main` —— UnityEngine.Camera

- **作用**：取主相机（tag 为 MainCamera 的）。
- **在本项目中的用法**：`SlingShot.Start` 的 `cam = Camera.main`，之后 `SlingShot.DragBall` / `SlingShot.Update` 反复用 `cam.ScreenToWorldPoint`。
- **注意事项/坑**：它是每帧带查找性质的属性（新版本 Unity 已缓存），在 Update 里反复取是浪费；本项目 Start 缓存一次。

#### `Camera.ScreenToWorldPoint(Vector3 screenPos)` —— UnityEngine.Camera

- **作用**：屏幕像素坐标 → 世界坐标。对 Orthographic 相机 z 分量无关紧要，对透视相机 z 是距相机距离。
- **在本项目中的用法**：`SlingShot.DragBall` / `SlingShot.Update`：`Vector2 mousePos = cam.ScreenToWorldPoint(Input.mousePosition)`——鼠标位置换算成世界坐标后才能和球做物理计算（拉弓方向、点选判定）。

#### `Input.GetMouseButton(int button)` / `Input.GetMouseButtonDown(int button)` —— UnityEngine.Input

- **作用**：`GetMouseButton` = 该键**按住期间每帧**都 true；`GetMouseButtonDown` = **按下那一帧** true（松开不算）。0 = 左键。
- **在本项目中的用法**：`SlingShot.DragBall` 的 `while (Input.GetMouseButton(0))` 拉弓持续循环（每帧 `yield return null`）；`SlingShot.Update` 的 `Input.GetMouseButtonDown(0)` 检测"这一帧点了球"才启动拉弓协程。
- **注意事项/坑**：`Update()` 每帧轮询是 Input 类的正确用法；它们**不读 UI 上的点击**——UI 点击被 EventSystem 消费时 Input 依然会报告，本项目球不在 UI 之下所以无冲突。

#### `Input.mousePosition` —— UnityEngine.Input

- **作用**：鼠标当前像素坐标（屏幕左下角为原点）。
- **在本项目中的用法**：`SlingShot.DragBall` / `SlingShot.Update`，始终配合 ScreenToWorldPoint 使用（见上）。

---

### 2.6 数学、向量与工具类型

#### `Mathf`（`Log10` / `Clamp` / `Max`） —— UnityEngine.Mathf

- `Mathf.Log10(float d)`：以 10 为底对数。`AudioManager.SetBGMVolume`：`float dB = Mathf.Log10(Mathf.Clamp(sliderValue, 0.0001f, 1f)) * 20f;`——**音量必须用对数刻度**，线性滑块直给 dB 会让小音量"突然没声"；`Clamp` 的下限 0.0001 是防止 `Log10(0) = -∞`。
- `Mathf.Clamp(float v, float min, float max)`：限幅。
- `Mathf.Max(int a, int b)`：`PhotonTurnManager.ReportRaceResult` 里 `Mathf.Max(0, ServerTimestamp - myStart)` 防止时钟异常算出负用时。

#### `Vector2` / `Vector3` —— UnityEngine

- **作用**：2D/3D 向量结构体，支持加减乘除运算符重载。
- **在本项目中的用法**（大量）：
  - 常量：`Vector2.zero`（清速度/清位移）、`Vector3.one`（scale=1）、`Quaternion.identity` 搭配的坐标；
  - 属性：`.magnitude`（长度，判定拉伸/停稳）、`.normalized`（单位方向，长度固定为 1）；
  - 静态方法：`Vector2.Distance(a, b)`（`ConveyorBackForth.Update` 算距端点距离）、`Vector2.MoveTowards(current, target, maxDelta)`（限速移动，`ConveyorBackForth.Update` 的核心——`moveSpeed * distance` 让"距离越近速度越慢，顺滑掉头"）;
  - 构造：`new Vector2(0.5f, 1f)`（锚点）、`new Vector3(0, 60f, 0)`（弹窗位移偏移）、`new Color` 见 Color 条目；
  - 运算：`launchPoint + direction`、`pullDir * launchForce / mass`、`mousePos - launchPoint`（方向 = 目标点 − 起点）。
- **注意事项/坑**：`Vector2` 与 `Vector3` 可隐式互转（丢 z）。注意 `direction.magnitude > maxStretch` 后 `dir = dir.normalized * maxStretch` 是"限长不反向"的标准写法。

#### `Random.Range(int min, int max)` —— UnityEngine.Random

- **作用**：随机整数，**左闭右开** `[min, max)`。
- **在本项目中的用法**：`PhotonTeamManager.Awake` 的 `PhotonNetwork.NickName = $"玩家_{Random.Range(1000, 9999)}"`、`PhotonTeamManager.CreateRoom` 的 6 位房间码 `Random.Range(100000, 999999).ToString()`（真实房间码由 PhotonTeamManager 生成）。
- **注意事项/坑**：int 版是**右开区间**，float 版是**闭区间** `[min, max]`——初学者最容易记混的点。

#### `Color` / `Color.white` / `Color.red` —— UnityEngine

- **作用**：RGBA 颜色结构体，各分量 0~1。
- **在本项目中的用法**：`UI.ShowTeamModeJoiningState`（`Color.white` / `Color.red` 切换提示文字颜色）、`UI.UpdateWaitingPanelUI`（`new Color(1f, 0.85f, 0.3f)` 金色房主名、`new Color(0.3f, 1f, 0.4f)` 绿色"已加入"、灰色"等待中"）、`RaceTimerHUD.BuildCanvas`（`new Color(0.12f, 0.12f, 0.15f)` 深色计时文字）。

#### `Time.deltaTime` —— UnityEngine.Time

- **作用**：上一帧到本帧的真实耗时（秒），用于把"每帧速度"变成"每秒速度"，帧率无关。
- **在本项目中的用法**：`GameFailDetector.Update` 计时器累加 `timer += Time.deltaTime`；`Rotatebyitself.Update` `transform.Rotate(0, 0, speed * Time.deltaTime)`；`ConveyorBackForth.Update` 移动量乘算。

#### `Time.time` —— UnityEngine.Time

- **作用**：游戏启动（Play）以来的累计秒数（受 timeScale 影响）。
- **在本项目中的用法**：`RaceTimerHUD.Update` 单人计时 `Time.time - singleStart`、`RaceTimerHUD.NotifySingleOver` 定格 `Time.time - Instance.singleStart`——单机模式没有服务器时钟，用本地 Time.time 计时。

#### `Time.timeScale` —— UnityEngine.Time

- **作用**：时间缩放（1 正常，0 冻结所有受 deltaTime/time 影响的逻辑）。
- **在本项目中的用法**：`UI.Btn_Restart` 里 `Time.timeScale = 1f;`——注释："防御：若上次退出时暂停过，避免重载后游戏被冻结"。timeScale=0 时**协程里的 WaitForSeconds 会永久挂起**，这是它危险的地方。

#### `Time.frameCount` —— UnityEngine.Time

- **作用**：已渲染总帧数。
- **在本项目中的用法**：`SlingShot.Update` 的 `Time.frameCount % 30 == 0`——把"每 30 帧一次"的兜底扫描摊薄性能开销（替代低频定时器的简易写法）。

---

### 2.7 UI 组件（UnityEngine.UI / UnityEngine.EventSystems）

#### `Button`（`.onClick` / `.interactable` / `.transition`） —— UnityEngine.UI.Button

- **作用**：UI 按钮。`onClick` 是点击事件（UnityEvent）；`interactable` 控制可点性（灰化）；`transition` 控制视觉反馈类型。
- **在本项目中的用法**：
  - 绑事件：`UI.RegisterButtonSounds` 的 `btn.onClick.AddListener(() => AudioManager.Instance.PlayButton())`（给全场景按钮补点击音效）；`UI.SafeBind` / `UI.TryBindByName` 的 `RemoveAllListeners()` + `AddListener(action)`（运行时绑定开始/退出/复制等按钮）；`btn.onClick.GetPersistentEventCount()` 用于诊断 Inspector 绑定情况；
  - 门控：`UI.Btn_CreateRoomQuick` / `UI.UpdateWaitingPanelUI` 里 `startTeamGameBtn.interactable = false / p2Joined`（人没到齐禁止开始）；
  - 视觉：`UI.RegisterButtonHoverAnim` 的 `btn.transition = Selectable.Transition.ColorTint`（保留颜色过渡，同时叠加 EventTrigger 缩放动画）。
- **注意事项/坑**：`onClick` 有两种监听——**Persistent（Inspector 面板配置，序列化在场景里）** 和 **Runtime（代码 AddListener）**。`RemoveAllListeners()` 只清 Runtime 监听，所以 SafeBind 清完再绑不会破坏 Inspector 配置；`GetPersistentEventCount()` 数的是 Persistent 的数量。

#### `UnityAction` / lambda（`UnityEngine.Events.UnityAction`） —— UnityEngine.Events

- **作用**：Unity 事件系统的委托类型（等价 `System.Action` 的 Unity 版），`Button.onClick.AddListener` 的参数类型。
- **在本项目中的用法**：`UI.SafeBind(Button btn, UnityEngine.Events.UnityAction action, string fieldName)` 与 `UI.TryBindByName` 的参数类型；诊断日志 `action.Method.Name` 打印方法名。实际传参都是 lambda / 方法组。

#### `Slider`（`.minValue` / `.maxValue` / `.value` / `.onValueChanged`） —— UnityEngine.UI.Slider

- **作用**：滑块。`onValueChanged` 是 `UnityEvent<float>`，拖动时回调当前值。
- **在本项目中的用法**：`UI.InitVolumeSliders`：
  
  ```csharp
  bgmSlider.minValue = 0.0001f;  // 不是 0！防止 Log10(0) = -∞
  bgmSlider.maxValue = 1f;
  bgmSlider.value = AudioManager.Instance.GetSavedBGMVolume();
  bgmSlider.onValueChanged.RemoveAllListeners();
  bgmSlider.onValueChanged.AddListener(v => AudioManager.Instance.SetBGMVolume(v));
  ```
- **注意事项/坑**：minValue 从 0 改为 0.0001 是和 `AudioManager.SetBGMVolume` 的对数换算配套的（见 Mathf.Log10 条目）——这是"UI 范围"与"换算函数定义域"必须联动的实例。

#### `CanvasGroup`（`.alpha` / `.blocksRaycasts`） —— UnityEngine.UI.CanvasGroup

- **作用**：整组控制子 UI 的**整体透明度**（alpha）与**是否拦截点击**（blocksRaycasts），是面板显隐的标准工具——比 SetActive 温和（保留动画过渡能力）。
- **在本项目中的用法**：`UI.InitPanel` 初始化 `cg.alpha = 0; cg.blocksRaycasts = false; panel.gameObject.SetActive(false)`；`UI.SwitchPanel` / `ShowPopup` / `HidePanel` / `FadeOut` 中 alpha 驱动 DOTween 的 `DOFade`、blocksRaycasts 控制面板可点时机（"动画期间就允许点击"）；`UI.ShowGameOver/ShowVictory` 隐藏互斥面板时三件套：alpha=0、blocksRaycasts=false、SetActive(false)。
- **注意事项/坑**：alpha=0 只是看不见，**默认仍拦截点击**——必须同时把 blocksRaycasts 设 false，否则会出现"透明面板挡住整屏点击"的灵异现象。本项目在 InitPanel/SwitchPanel 里都成对处理了。

#### `Canvas`（`.renderMode` / `.sortingOrder`） —— UnityEngine.UI.Canvas

- **作用**：UI 根组件。`renderMode` 决定渲染方式（ScreenSpaceOverlay=直接叠在屏幕最上、无需相机）；`sortingOrder` 决定多个 Canvas 的层序。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 运行时自建计时 HUD：
  
  ```csharp
  var canvas = canvasGO.AddComponent<Canvas>();
  canvas.renderMode = RenderMode.ScreenSpaceOverlay;
  canvas.sortingOrder = 500; // 盖在游戏画面上
  ```
  
  `UI.Awake` / `RebindAllPanels` 用 `FindObjectsByType<Canvas>` 找 MainMenu 场景的 Canvas 并缓存 `_mainMenuCanvas`。

#### `CanvasScaler` —— UnityEngine.UI.CanvasScaler

- **作用**：让 Canvas 按屏幕分辨率缩放 UI（适配不同窗口）。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 的 `canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>()`（默认缩放模式即可满足需求，未进一步配置）。

#### `GraphicRaycaster` —— UnityEngine.UI.GraphicRaycaster

- **作用**：让 Canvas 上的 UI 能被点击（把射线事件分发给 UI 元素）。没有它，Canvas 上所有按钮都点不动。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 的 `canvasGO.AddComponent<UnityEngine.UI.GraphicRaycaster>()`。

#### `RenderMode.ScreenSpaceOverlay` —— UnityEngine.RenderMode

- **作用**：Canvas 渲染模式枚举值：直接绘制在所有画面之上、不需要相机。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas`（同上），配 `sortingOrder = 500` 保证盖在游戏画面上。

#### `RectTransform`（`.anchorMin` / `.anchorMax` / `.pivot` / `.anchoredPosition` / `.sizeDelta`） —— UnityEngine.RectTransform

- **作用**：UI 专用的 Transform。锚点（anchor）决定相对父级的定位基准，pivot 决定自身缩放/旋转中心，anchoredPosition 是相对锚点的位置，sizeDelta 是尺寸。
- **在本项目中的用法**：
  - `RaceTimerHUD.BuildCanvas` 摆计时文字：
    
    ```csharp
    rt.anchorMin = new Vector2(0.5f, 1f);  // 锚定父级顶部中心
    rt.anchorMax = new Vector2(0.5f, 1f);
    rt.pivot    = new Vector2(0.5f, 1f);   // 自身以顶部中心为轴
    rt.anchoredPosition = new Vector2(0f, -25f); // 往下 25 像素
    rt.sizeDelta = new Vector2(700f, 70f);
    ```
  - `UI.InitPanel/RestorePanelTransform`：备份/恢复 `panel.localPosition`、`panel.localScale`（动画前防残留）；`UI.RegisterButtonHoverAnim` 取按钮的 RectTransform 做缩放动画；`UI.ShowFullScreen` / `ShowPopup` 直接操作 `cg.transform.localScale / localPosition`（该 transform 本就是 RectTransform）；
  - `panels[i].transform as RectTransform`：Transform → RectTransform 的安全转换（`UI.InitPanel` 的 managedSet 构建）。

#### `EventTrigger`（`.triggers` / `Entry` / `callback.AddListener`） + `EventTriggerType` —— UnityEngine.EventSystems.EventTrigger

- **作用**：不写代码继承接口也能监听 UI 指针事件（进入/离开/按下/抬起等），通过往 `triggers` 列表里加 `Entry` 配置。
- **在本项目中的用法**：`UI.RegisterButtonHoverAnim` 给每个按钮加悬停缩放微交互：
  
  ```csharp
  var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
  enterEntry.callback.AddListener(_ => { rt.DOKill(); rt.DOScale(...).SetEase(Ease.OutBack).SetLink(rt.gameObject); });
  trigger.triggers.Add(enterEntry);
  ```
  
  四种事件齐用：`PointerEnter`（放大 1.05）、`PointerExit`（还原）、`PointerDown`（压小 0.95）、`PointerUp`（还原）。
- **注意事项/坑**：`Entry.callback` 是可多播的 UnityEventBase，`AddListener` 传入的 lambda 参数 `_` 是 PointerEventData（未使用）；重复给同一按钮注册会叠加多个 Entry，`UI.RegisterButtonSounds` 用 `registeredButtons` HashSet 防重复注册。

#### `Selectable.Transition.ColorTint` —— UnityEngine.UI.Selectable

- **作用**：按钮过渡模式枚举：ColorTint（变色）/ SpriteSwap（换图）/ Animation（动画）/ None。
- **在本项目中的用法**：`UI.RegisterButtonHoverAnim` 显式设回 ColorTint——因为该按钮的过渡曾被（或可能被）改动，代码显式声明"保留颜色过渡"，同时叠加 EventTrigger 做缩放。

---

### 2.8 音频（AudioSource / AudioClip / AudioMixer / AudioListener）

#### `AudioSource`（`.loop` / `.playOnAwake` / `.outputAudioMixerGroup` / `.clip` / `.Play()` / `.Stop()` / `.PlayOneShot()` / `.isPlaying`） —— UnityEngine.AudioSource

- **作用**：声音播放组件。本项目用 `AudioManager.Awake` 动态挂的两个实例分工：BGM 一个、SFX 一个。
  - `loop = true`：循环播放（BGM）；`playOnAwake = false`：挂上就自动播，改手动控制；
  - `outputAudioMixerGroup`：输出路由到 AudioMixer 的某个分组（BGM/SFX 分开调音量）；
  - `clip` + `Play()`：切换片段并播放（BGM 用）；`Stop()` 停止；`isPlaying` 判断是否在播；
  - `PlayOneShot(clip)`：**叠加播放**——同一时间多条音效互不打断（`AudioManager.PlayPull/PlayLand/PlayFail/PlayWin/PlayButton/PlayStarPickup` 全部用它）。
- **在本项目中的用法**：`AudioManager.Awake` 配置两个 source；`AudioManager.PlayBGM` 的 `if (bgmClip == null || bgmSource.isPlaying) return;` 防重复开播；`AudioManager.StopBGM`；各 PlayXxx 音效方法。
- **注意事项/坑**：`PlayOneShot` 播放后**无法单独停止/调节那条音**，控制音量只能靠其 outputAudioMixerGroup；`AudioManager.Awake` 里先判 `if (Instance != null)` 自毁防重复，保证 DDOL 下 BGM 不双开。

#### `AudioClip` —— UnityEngine.AudioClip

- **作用**：音频资源引用（Inspector 拖入或 Resources 加载）。
- **在本项目中的用法**：`AudioManager` 的 7 个公开字段：`bgmClip / pullClip / landClip / failClip / winClip / buttonClip / starPickupClip`；每个 Play 方法先 `if (xxxClip == null) return;` 判空（没拖资源也不报错）。

#### `AudioMixer.SetFloat(string name, float value)` —— UnityEngine.Audio.AudioMixer

- **作用**：设置 Mixer 暴露参数（音量通常是 dB 值，-80~0）。
- **在本项目中的用法**：`AudioManager.SetBGMVolume` / `SetSFXVolume`：`gameMixer.SetFloat(PARAM_BGM_VOLUME, dB)`。常量注释强调"必须与 Audio Mixer 窗口中 Exposed Parameters 的名称**完全一致**"，不一致则静默无效。
- **注意事项/坑**：Mixer 的 dB 值和 UI 的 0~1 线性值要经过对数换算（见 Mathf.Log10 条目），否则音量曲线失真。

#### `AudioMixerGroup` —— UnityEngine.Audio.AudioMixerGroup

- **作用**：Mixer 内的通道分组（本项目分 BGM / SFX 两组），AudioSource 通过 `outputAudioMixerGroup` 指定路由。
- **在本项目中的用法**：`AudioManager.Awake`：`if (bgmGroup != null) bgmSource.outputAudioMixerGroup = bgmGroup;`（sfx 同理）。

#### `AudioListener.enabled` —— UnityEngine.AudioListener

- **作用**：场景的"耳朵"。**场景里只能有一个激活的 AudioListener**，多开会刷警告并出声异常。
- **在本项目中的用法**：`UI.DisableAdditiveMainMenu`：Additive 叠加 MainMenu 后，`foreach (var al in root.GetComponentsInChildren<AudioListener>(true)) al.enabled = false;`——把叠加场景的监听器全关，避免双监听器。

---

### 2.9 持久化、诊断与杂项

#### `PlayerPrefs`（`SetFloat` / `GetFloat` / `Save`） —— UnityEngine.PlayerPrefs

- **作用**：跨启动持久化小数据（注册表/本地文件），只适合存音量、设置这类小配置。
- **在本项目中的用法**：`AudioManager.SetBGMVolume` → `PlayerPrefs.SetFloat(KEY_BGM_VOLUME, sliderValue); PlayerPrefs.Save();`；`GetSavedBGMVolume` → `PlayerPrefs.GetFloat(KEY_BGM_VOLUME, 0.7f)`（第二个参数是**缺省值**：从未保存过时返回 0.7）。SFX 同款。
- **注意事项/坑**：`SetFloat` 不立即写盘，`Save()` 才刷（不过 Unity 退出时也会自动刷一次）；键名是字符串，拼错就静默读出缺省值，所以 AudioManager 用 const 收敛键名。

#### `Application.runInBackground` —— UnityEngine.Application

- **作用**：应用失焦后是否继续运行（默认编辑器/桌面端 false 时会节流）。
- **在本项目中的用法**：`PhotonTeamManager.Awake` 的 `Application.runInBackground = true;`——注释记录了坑："双开测试时焦点切到另一个窗口，Unity 被后台化，默认会节流 + 停止 PUN 心跳 → 连接握手超时断线（TimeoutDisconnect / AppOutOfFocus）"。它必须和 `PhotonNetwork.KeepAliveInBackground` 配套才完整。

#### `Debug.Log` / `Debug.LogWarning` / `Debug.LogError` —— UnityEngine.Debug

- **作用**：控制台三级日志（普通/警告/错误）。本项目代码注释密度极高，日志承担了"时序考古"功能。
- **在本项目中的用法**：几乎每个方法都有。用法惯例：`Log` 记流程（`[Photon] ✅ 已连接到 Photon Cloud`）、`LogWarning` 记可恢复异常（`[UI] ⚠️ 未找到面板`）、`LogError` 记必须修复的问题（`Resources/Player.prefab 加载失败！`）。前缀 `[脚本名]` 统一检索。
- **注意事项/坑**：`Debug.Log` 支持对象直接插值（如打印 Hashtable）；注意日志本身有开销，发布版应剥离（本项目未做条件编译，属于教学项目取舍）。

#### `LineRenderer`（`.positionCount` / `.SetPosition(int, Vector3)` / `.enabled`） —— UnityEngine.LineRenderer

- **作用**：按点序列画折线（本项目用它画发射抛物线预览）。
- **在本项目中的用法**：`SlingShot.Start`：`line = GetComponent<LineRenderer>(); line.positionCount = trajectoryPoints; line.enabled = false;`；`SlingShot.DrawTrajectory`：`line.SetPosition(i, pos)` 逐点写入抛物线采样点；拖弓时开、松手时关 `line.enabled`。
- **注意事项/坑**：`SetPosition` 的索引必须 < `positionCount`，否则报错——Start 里先设 positionCount 再画，顺序不能反。

---

## 三、TMPro 文本 API

> TMPro（TextMeshPro）是 Unity 现行标准文本方案。本项目 UI 面板文字在 Inspector 里用 TMP 组件，`RaceTimerHUD` 则完全用代码动态创建。

#### `TMP_Text`（`.text` / `.fontSize` / `.alignment` / `.color` / `.raycastTarget` / `.enabled` / `.font` / `.rectTransform`） —— TMPro.TMP_Text

- **作用**：所有 TMP 文本组件（TextMeshProUGUI 等）的基类，本项目字段声明全用它（`roomCodeText / player1StatusText / player2StatusText / teamModeErrorText / label`），不必关心具体子类。
- **在本项目中的用法**：
  - `UI.Btn_CreateRoomQuick`：`roomCodeText.text = "等待中..."`；`UI.UpdateWaitingPanelUI`：房间码、玩家状态、颜色；
  - `PhotonTeamManager.StartTeamGame`：`uiErr.player2StatusText.text = "请等待玩家2"`（注释：用字必须在字体图集范围内，避免方块字）；
  - `RaceTimerHUD.BuildCanvas/Update`：`label.fontSize = 36; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.enabled = false/true; label.text = $"用时 {elapsed:F1} 秒";`——`raycastTarget=false` 很关键：HUD 文字不挡下方按钮的点击；
  - `UI.ShowTeamModeError / Btn_EnterRoom`：错误提示文字与颜色。
- **注意事项/坑**：
  - **动态字体 vs 静态图集**：等待面板用静态图集（fonts/mim.txt），只有烘焙过的字符能显示，代码注释两次强调"用字必须是等待面板字体图集里烘焙过的字符……'连接'两字不在图集里会显示成方块"；而 `RaceTimerHUD` 用动态字体（见 CreateFontAsset 条目）随便显示汉字——同一项目里两种策略并存，改 UI 文案前要先看该文本用的哪种字体。
  - `label.enabled` 控制的是**组件**开关（比改 text 为空更省）。

#### `TextMeshProUGUI` —— TMPro.TextMeshProUGUI

- **作用**：World/Screen 空间 Canvas 下的 TMP 文本组件（UGUI 版）。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 的 `label = textGO.AddComponent<TextMeshProUGUI>();`——运行时凭空创建文本。

#### `TMP_InputField`（`.text`） —— TMPro.TMP_InputField

- **作用**：TMP 输入框。
- **在本项目中的用法**：`UI.Btn_EnterRoom` 读邀请码：`string input = joinRoomCodeInput == null ? "" : joinRoomCodeInput.text.Trim();`；`UI.Btn_LeaveRoom` 清空：`joinRoomCodeInput.text = "";`。

#### `TMP_FontAsset.CreateFontAsset(Font sourceFont)` —— TMPro.TMP_FontAsset

- **作用**：从一个 TTF/OTF **运行时动态生成** TMP 字体资源——渲染时按需生成字形图集，任何字符都能显示，无需预先烘焙。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas`：
  
  ```csharp
  var srcFont = Resources.Load<Font>("FZJINCTJF_CU");
  if (srcFont != null) { var dyn = TMP_FontAsset.CreateFontAsset(srcFont); if (dyn != null) label.font = dyn; }
  ```
  
  注释解释动机："默认 LiberationSans SDF 没有中文字形（显示成方块+刷警告）。从 Resources 里的 TTF 运行时创建'动态'字体资源——任何汉字都能渲染，不需要手动烘焙字体图集。TTF 缺失时退回 TMP 默认字体。"
- **注意事项/坑**：动态字体首次显示新字符有轻微开销（生成字形贴图）；源 Font 缺失时 `Resources.Load` 返回 null，代码做了兜底。

#### `TMP_Settings.defaultFontAsset` —— TMPro.TMP_Settings

- **作用**：项目级 TMP 默认字体资源（Project Settings → TextMeshProuser 配置）。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 兜底：`if (label.font == null && TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;`——CreateFontAsset 失败时退回全局默认字体。

#### `TextAlignmentOptions.Center` —— TMPro.TextAlignmentOptions

- **作用**：TMP 对齐枚举（水平+垂直组合），Center = 居中。
- **在本项目中的用法**：`RaceTimerHUD.BuildCanvas` 的 `label.alignment = TextAlignmentOptions.Center;`。

---

## 四、DOTween 动画 API

> DG.Tweening（DOTween）是第三方补间动画库：对属性做"从当前值到目标值的平滑过渡"。本项目只在 `UI.cs` 使用，承担面板切换动画与按钮微交互。
> 记忆钩子：`DO` 开头 = "把这个属性补间到目标值"（DOScale/DOFade/DOLocalMoveY）；`Set` 开头 = 链式配置（SetEase/SetLink/SetDelay）；`DO`+`Kill/Complete` = 生命周期控制。

#### `DOScale(float endValue, float duration)` —— DG.Tweening（Transform 扩展） / `DOScale(Vector3, float)`

- **作用**：把 transform.localScale 补间到目标值。
- **在本项目中的用法**：
  - 按钮微交互：`UI.RegisterButtonHoverAnim` 的 `rt.DOScale(originalScale * 1.05f, 0.15f).SetEase(Ease.OutBack).SetLink(rt.gameObject)`（悬停放大）等 4 处；
  - 面板动画：`UI.ShowPopup`（0.8 → 1.1 弹跳 → 1 回落）、`UI.ShowFullScreen`（0.92 → 1）、`UI.HidePanel` / `UI.FadeOut`（→ 0.8 / 0.92 缩小消失）。

#### `DOFade(float endValue, float duration)` —— DG.Tweening（CanvasGroup 扩展）

- **作用**：把 CanvasGroup.alpha 补间到目标值（UI 淡入淡出的标准姿势）。
- **在本项目中的用法**：`UI.ShowPopup/ShowFullScreen` 的 `cg.DOFade(1, fadeDuration)` 淡入；`UI.HidePanel/FadeOut` 的 `cg.DOFade(0, fadeDuration)` 淡出。
- **注意事项/坑**：注意 DOFade 作用于 **CanvasGroup 的 alpha**（扩展方法按组件类型分派），不是 Renderer 的颜色——这是 UI 面板选 CanvasGroup 而非 Image 调透明的原因。

#### `DOLocalMoveY(float endValue, float duration)` —— DG.Tweening（Transform 扩展）

- **作用**：把 localPosition.**Y** 补间到目标值（其它轴不动）。
- **在本项目中的用法**：`UI.ShowPopup`：从 `basePos.y + 60` 落到 `basePos.y`（从上滑入）；`UI.HidePanel/FadeOut`：降到 `basePos.y - 40`（向下淡出）；`UI.ShowFullScreen` 同款上滑入。X/Z 保持原值是这套动画"垂直方向弹入弹出"的关键。

#### `.SetEase(Ease ease)` —— DG.Tweening（Tween 扩展）

- **作用**：设置缓动曲线——同一个起止点，"路程-时间"形状不同。项目用到 6 种：
  - `Ease.OutBack`：到目标后**回弹过头再回来**（弹性手感，按钮放大/弹窗入场用）；
  - `Ease.InBack`：起步先反向再加速（离场"先顿一下再飞走"）；
  - `Ease.OutQuad` / `InQuad`：减速/加速的二次曲线（淡出淡入的柔边）；
  - `Ease.OutCubic` / `InCubic`：更陡的减速/加速三次曲线。
- **在本项目中的用法**：`UI.cs` 全部动画链均带 SetEase（`ShowPopup/HidePanel/ShowFullScreen/FadeOut/RegisterButtonHoverAnim`）。

#### `.SetLink(GameObject gameObject)` —— DG.Tweening（Tween 扩展）

- **作用**：把 Tween 生命周期**绑定到 GameObject**——对象被销毁时自动杀掉动画。
- **在本项目中的用法**：`UI.cs` 每个 Sequence 创建后都立刻 `.SetLink(cg.gameObject)`；`UI.RegisterButtonHoverAnim` 每条 `DOScale` 也都带。
- **注意事项/坑**：`UI.ShowPopup` 注释写明动机："SetLink: 面板销毁时自动终止动画，防止 **MissingReference 刷屏**"——不加它，面板销毁后 Tween 还在每帧写一个已销毁对象的属性，控制台被 MissingReferenceException 淹没。

#### `.SetDelay(float delay)` —— DG.Tweening（Tween 扩展）

- **作用**：延迟一段时间后才开始该段补间。
- **在本项目中的用法**：`UI.ShowPopup` 的回弹二段：`seq.Join(cg.transform.DOScale(1, scaleDuration * 0.5f).SetDelay(scaleDuration));`——先弹到 1.1，**等第一段播完**再回落到 1（Sequence.Join 并行播，用 SetDelay 错峰）。

#### `DOKill()` —— DG.Tweening（Component 扩展）

- **作用**：立即杀掉目标上**所有** Tween。
- **在本项目中的用法**：`UI.RegisterButtonHoverAnim` 四个回调开头都先 `rt.DOKill()`——鼠标快速进出时旧动画还没完，先杀再起新的，防止动画排队打架；`UI.SwitchPanel` 清理残留面板时 `p.DOKill()` 防止正在淡出的旧动画和 SetActive(false) 打架。

#### `DOComplete(bool withCallbacks)` —— DG.Tweening（Component 扩展）

- **作用**：立即把目标上所有 Tween **快进到结束**（true 时连 OnComplete 回调也触发）。
- **在本项目中的用法**：`UI.HideAllPanels`：切场景前 `panels[i].DOComplete(true);`——让正在进行的淡出动画瞬间完成（回调把面板 SetActive(false)），保证重载场景时面板状态干净。
- **注意事项/坑**：与 DOKill 的区别——Kill 是"丢弃、不执行完成回调"，Complete 是"瞬间播完、执行回调"。HideAllPanels 需要 HidePanel 的 OnComplete（复位 transform + SetActive(false)）被执行，所以选 Complete。

#### `DOTween.Sequence()` / `Sequence.Join(Tween)` —— DG.Tweening

- **作用**：Sequence 是动画容器；`Join` 把一个 Tween **并入同一时间起点并行播放**（相对的 `Append` 是接在队尾串行，本项目未用）。
- **在本项目中的用法**：`UI.ShowPopup/ShowFullScreen/HidePanel/FadeOut` 的固定套路：
  
  ```csharp
  Sequence seq = DOTween.Sequence().SetLink(cg.gameObject);
  seq.Join(cg.DOFade(1, fadeDuration).SetEase(Ease.OutQuad));          // 淡入
  seq.Join(cg.transform.DOLocalMoveY(basePos.y, scaleDuration)...);    // 上滑
  seq.Join(cg.transform.DOScale(scaleBounce, scaleDuration)...);       // 弹跳
  seq.Join(cg.transform.DOScale(1, scaleDuration * 0.5f).SetDelay(scaleDuration)); // 回落（延迟错峰）
  ```
  
  三个维度（透明度/位移/缩放）同时进行，视觉上是一次连贯的弹窗。

#### `Sequence.OnComplete(TweenCallback callback)` —— DG.Tweening

- **作用**：整个 Sequence 播完后的回调。
- **在本项目中的用法**：`UI.HidePanel` 的 `seq.OnComplete(() => { cg.gameObject.SetActive(false); RestorePanelTransform(index); })`——淡出动画播完才真正隐藏面板并复位；`UI.FadeOut` 同款（回调里再执行调用方传入的闭包）。
- **注意事项/坑**：`UI.SwitchPanel` 的注释记录了一个真实闭包 bug："必须先把当前面板捕获到局部变量！原写法在 FadeOut 的 OnComplete（0.3 秒后）里读 currentPanel 字段，而它早就被改成 target 了 → 回调隐藏的是**新面板**，旧面板只渐隐却永远不 SetActive(false)"。回调是延迟执行的，引用"将来会变"的字段要小心。

#### `TweenCallback` —— DG.Tweening

- **作用**：DOTween 的回调委托类型（等价 Action，无参）。
- **在本项目中的用法**：`UI.FadeOut(CanvasGroup cg, TweenCallback onComplete)` 的参数类型，调用处传 lambda；方法内 `onComplete?.Invoke()`。

---

## 五、Photon PUN 2 联机 API（核心章）

> PUN 2 的模型：客户端连到 Photon Cloud（不是点对点直连），**房间里第一个创建房间的人自动成为 MasterClient（房主）**。本项目核心设计是"房主权威"——物理、判定、回合状态都以房主为准；竞速模式则改为"各自主权"（各自模拟自己的球）。
> 本项目联机脚本：`PhotonTeamManager`（连接/房间）、`PhotonTurnManager`（回合/竞速状态）、`BallSync`（球同步）、`SlingShot`（网络生成球）、`GameFailDetector`（RPC 广播）。

### 5.1 连接管理

#### `PhotonNetwork.ConnectUsingSettings()` —— Photon.Pun.PhotonNetwork

- **作用**：按 PhotonServerSettings 资源里配置（AppId、区域、协议）发起连接。异步：连上后才有 `OnConnectedToMaster` 回调。
- **在本项目中的用法**：`PhotonTeamManager.CreateRoom` / `JoinRoom` 的统一入口——先看 `NetworkClientState`，若处于 `Disconnected` 或 `PeerCreated` 才发起连接，连上后 `OnConnectedToMaster` 回调里再补发房间操作；`PhotonTeamManager.ReconnectRoutine` 断线 3 秒后重连也用它。
- **注意事项/坑**：它是**幂等不安全**的——连接进行中重复调用会被忽略或报状态错误，所以项目代码总是先查 `NetworkClientState` 再调（"连接进行中({state})，等回调自动创建房间"）。

#### `PhotonNetwork.Disconnect()` —— Photon.Pun.PhotonNetwork

- **作用**：主动断开与 Photon Cloud 的连接（自动离开所在房间），随后触发 `OnDisconnected(DisconnectByClientLogic)`。
- **在本项目中的用法**：`PhotonTeamManager.LeaveRoom`：`if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();`——退出房间按钮连房间带连接一起断干净。
- **注意事项/坑**：调用前判 `IsConnected`，连接中调它状态机会乱。

#### `PhotonNetwork.NetworkClientState` —— Photon.Pun.PhotonNetwork

- **作用**：客户端状态机的当前状态（ClientState 枚举），联机排障的第一现场。
- **在本项目中的用法**：`PhotonTeamManager.CreateRoom` / `JoinRoom` / `ReconnectRoutine` 都先读它分派：`ConnectedToMasterServer` → 直接建房/加入；`Disconnected` / `PeerCreated` → 先连接；其它 → 打日志等待回调。
- **注意事项/坑**：状态是**异步推进**的，"发起了 ConnectUsingSettings"≠"已连接"，一切以回调为准——这正是项目"pending 操作 + 回调补发"模式的原因。

#### `ClientState`（`ConnectedToMasterServer` / `Disconnected` / `PeerCreated`） —— Photon.Realtime.ClientState

- **作用**：连接状态机枚举。本项目用到三个：
  - `PeerCreated`：刚创建客户端、还没发起连接（初始态）；
  - `ConnectedToMasterServer`：已连上 Master 服务器，可以建房/加入/查大厅；
  - `Disconnected`：已断开（可重新 ConnectUsingSettings）。
- **在本项目中的用法**：`PhotonTeamManager.CreateRoom` / `JoinRoom` / `ReconnectRoutine` 的分支判断。

#### `PhotonNetwork.IsConnected` / `IsConnectedAndReady` / `InRoom` —— Photon.Pun.PhotonNetwork

- **作用**：三个常用的布尔查询。`IsConnected`：连着云；`IsConnectedAndReady`：连着**且可以执行操作**（比 IsConnected 多一层"就绪"）；`InRoom`：已加入某个房间。
- **在本项目中的用法**：
  - `PhotonTeamManager.LeaveRoom`：`if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom(); if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();`（先退房再断连，顺序不能反）；
  - `PhotonTeamManager.StartTeamGame`：`if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom) return;`；
  - `UI.IsTeamHostInRoom`：`PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient` 三连判；
  - `PhotonTurnManager` 各处 `PhotonNetwork.InRoom` 判断；`BallSync.Start` 的 `IsConnectedAndReady && InRoom` 判断单机/联机。
- **注意事项/坑**：`IsConnectedAndReady` 才保证能安全读 CurrentRoom 等数据——`PhotonTurnManager.GetByte` 里另配了 `CurrentRoom == null` 判空双保险。

#### `PhotonNetwork.NickName` —— Photon.Pun.PhotonNetwork

- **作用**：本机玩家昵称，房间内其它玩家可见（Player.NickName）。
- **在本项目中的用法**：`PhotonTeamManager.Awake`：`PhotonNetwork.NickName = $"玩家_{Random.Range(1000, 9999)}";`——随机昵称，`PhotonTeamManager.OnPlayerEnteredRoom` 用 `newPlayer.NickName` 打日志。

#### `PhotonNetwork.KeepAliveInBackground` —— Photon.Pun.PhotonNetwork

- **作用**：应用失焦后保持心跳的毫秒数（默认 0 = 失焦即停心跳 → 会被服务器判超时踢掉）。
- **在本项目中的用法**：`PhotonTeamManager.Awake`：`PhotonNetwork.KeepAliveInBackground = 60000;`（失焦后心跳 60 秒）。
- **注意事项/坑**：注释记录坑："双开测试时焦点切到另一个窗口（如 exe），Unity 被后台化，默认会节流 + 停止 PUN 心跳 → 连接握手超时断线"。必须配合 `Application.runInBackground = true` 才有效。

#### `PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion` / `.Protocol` —— Photon.Pun.PhotonNetwork / ExitGames.Client.Photon.ConnectionProtocol

- **作用**：**运行时改写** PhotonServerSettings 的配置项。`FixedRegion` 固定连接区域（如 "asia"），不设则 Best Region 自动 ping 选区；`Protocol` 传输协议（Udp/Tcp/...）。
- **在本项目中的用法**：`PhotonTeamManager.Awake`（两处都有长注释）：
  - `PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = "asia";`——"默认 Best Region 要 ping 一圈区域才选定，失焦节流时探测慢 → ConnectingToNameServer 阶段握手超时。固定后直接连目标区，握手窗口最短"；
  - `PhotonNetwork.PhotonServerSettings.AppSettings.Protocol = ExitGames.Client.Photon.ConnectionProtocol.Tcp;`——"UDP 高端口在国内网络丢包率高（握手超时 TimeoutDisconnect / SocketError:0），TCP 在国内通常稳定得多"。
- **注意事项/坑**：这两行是**国内联机调优的实战经验**——连接失败的表象（TimeoutDisconnect）根因可能在选区/协议上；改 settings 必须在 `ConnectUsingSettings()` 之前（本项目在 Awake 里，时序正确）。

### 5.2 房间管理

#### `PhotonNetwork.CreateRoom(string roomName, RoomOptions roomOptions)` —— Photon.Pun.PhotonNetwork

- **作用**：以指定名字创建房间（重名/已满会失败回调 `OnCreateRoomFailed`）。
- **在本项目中的用法**：`PhotonTeamManager.DoCreateRoom`：
  
  ```csharp
  var roomOptions = new RoomOptions { MaxPlayers = MaxPlayersPerRoom, IsVisible = true, IsOpen = true };
  PhotonNetwork.CreateRoom(_pendingCreateRoomName, roomOptions);
  ```
  
  房间名 = 6 位随机数（玩家把这个数字当"邀请码"复制给对方）。
- **注意事项/坑**：房名全局唯一——重赛时不退出旧房间就重新建会撞名失败，所以 `UI.OnSceneLoaded` 结算回分组页时先 `LeaveRoom()`（注释："否则下次创建/加入房间会和旧房间冲突"）。

#### `PhotonNetwork.JoinRoom(string roomName)` —— Photon.Pun.PhotonNetwork

- **作用**：按房名加入已存在房间。房间不存在（错误码 32762）或已满（32765）走 `OnJoinRoomFailed`。
- **在本项目中的用法**：`PhotonTeamManager.DoJoinRoom`；玩家2 输邀请码加入、以及**断线重连自动回房**（`OnDisconnected` 把 `_lastRoomName` 塞回 `_pendingJoinCode`，重连成功后 `OnConnectedToMaster` 自动 `DoJoinRoom`）。

#### `PhotonNetwork.LeaveRoom()` —— Photon.Pun.PhotonNetwork

- **作用**：离开当前房间（留在 Master 服务器上，可再建房/加入），触发本端 `OnLeftRoom`、他端 `OnPlayerLeftRoom`。
- **在本项目中的用法**：`PhotonTeamManager.LeaveRoom`（退出按钮）；`PhotonTurnManager.OnPlayerLeftRoom`：比赛结束房主离开后，剩下的玩家2 调 `PhotonNetwork.LeaveRoom()` 退出残局房间（注释："不会被困在死房间里"）。

#### `RoomOptions`（`MaxPlayers` / `IsVisible` / `IsOpen`） —— Photon.Realtime.RoomOptions

- **作用**：建房参数包。`MaxPlayers`：人数上限（本项目 = 2）；`IsVisible`：是否在大厅可见列表出现；`IsOpen`：是否允许新玩家加入。
- **在本项目中的用法**：`PhotonTeamManager.DoCreateRoom`（对象初始化器一次配齐三个字段）。

#### `PhotonNetwork.CurrentRoom`（`.Name` / `.PlayerCount` / `.CustomProperties` / `.SetCustomProperties`） —— Photon.Pun.PhotonNetwork → Photon.Realtime.Room

- **作用**：当前所在房间（不在房间时为 null）。`Name` 房名；`PlayerCount` 当前人数；`CustomProperties` 房间自定义属性表（Hashtable）；`SetCustomProperties` 写属性并广播。
- **在本项目中的用法**：
  - `PhotonTeamManager.OnJoinedRoom`：读 `Name`、`PlayerCount` 打日志；`StartTeamGame`：`PlayerCount < MaxPlayersPerRoom` 拒绝开局；`UI.UpdateWaitingPanelUI`：`PlayerCount > 1` 判断玩家2 已加入；
  - `PhotonTurnManager` 是属性系统的唯一读写入口：`GetByte/GetInt/GetString` 读 `CustomProperties.TryGetValue`，`SetRoomProp/SetRoomProps` 写 `SetCustomProperties`（详见 5.3）。

#### `PhotonNetwork.LoadLevel(string levelName)` —— Photon.Pun.PhotonNetwork

- **作用**：**网络版场景切换**：当 `AutomaticallySyncScene = true` 时，房主调用会把**房间里所有人**一起切到该场景（走服务器广播，保证大家进同一场景）。
- **在本项目中的用法**：
  - `PhotonTurnManager.HostSelectLevel`：房主选关 `PhotonNetwork.LoadLevel(levelName)`——注释："Photon AutomaticallySyncScene 自动同步 LoadLevel"；
  - `PhotonTurnManager.ReturnToLobbyRoutine`：竞速结算 3 秒后房主 `PhotonNetwork.LoadLevel("MainMenu")` 带所有人回大厅。
- **注意事项/坑**：只有**房主**调用才有效果（非房主调了也不会同步）；这也是第七章"LoadScene vs LoadLevel"对比的主角。

#### `PhotonNetwork.Instantiate(string prefabName, Vector3 position, Quaternion rotation, byte group)` —— Photon.Pun.PhotonNetwork

- **作用**：网络版 Instantiate：prefab 必须在 Resources 目录，所有客户端同步生成同名对象，且带 PhotonView 分配所有权给创建者。
- **在本项目中的用法**：`SlingShot.Start` 联机分支：`ball = PhotonNetwork.Instantiate("Player", transform.position, Quaternion.identity);`——竞速模式每人生成**自己的球**，所有权归本机（`BallSync` 里 `pv.IsMine` 为 true）。
- **注意事项/坑**：
  - 生成的对象名字会带 `(Clone)`——`SlingShot.Start` 靠这个特性区分"场景预置旧球"和"网络生成的球"（`GameObject.Find("Player")` 精确匹配删不掉 `Player(Clone)`）；
  - 联机就别用本地 `Instantiate` 生成需要同步的对象——单机兜底分支才用它。

#### `PhotonView`（`.IsMine` / `.ViewID` / `.RPC()`） —— Photon.Pun.PhotonView

- **作用**：网络身份组件。`IsMine`：这个网络对象是否归本机控制；`ViewID`：网络唯一 ID（日志排查用）；`RPC(string methodName, RpcTarget target, params object[])`：远程方法调用——让**其它客户端**在他们本地的同名对象上执行被 `[PunRPC]` 标记的方法。
- **在本项目中的用法**：
  - `BallSync.Start`：`pv.IsMine` 判断是"我的球"（本地模拟）还是"对方的球"（隐藏）；`pv.ViewID` 打日志；
  - `BallSync.OnPhotonSerializeView`：`pv.IsMine` 决定写还是读流；
  - `SlingShot.Update`：`bpv.IsMine` 判断别人的球并隐藏；
  - `GameFailDetector.TriggerGameOver`：原有 `ballPv.RPC("NetShowGameOver", RpcTarget.AllBuffered);`（旧回合制失败广播）——**已随死代码清理删除，当前代码无任何 RPC 调用**。
- **注意事项/坑（本项目的经典教训）**：`SlingShot.OnTurnStateChanged` 注释："原实现通过 **Ball** 的 PhotonView 发 RPC，但 SlingShot 挂在**弹弓**上、不在 Ball 上 → PUN 找不到 RPC 方法报错。改为属性同步驱动本地调用。"——**RPC 方法必须定义在 PhotonView 所在的那个 GameObject（或其子物体）的组件上**，挂在别的对象上永远找不到。
  - 另一个隐性坑（已修复）：曾出现 `GameFailDetector` 调用 `"NetShowGameOver"`、但该 `[PunRPC]` 方法已从代码中删除的情况（`PhotonServerSettings.asset` 的 RpcList 缓存里还残留这个名字）——调用点被竞速模式的提前 return 掩盖，走到旧回合制 Host 路径就会抛 "RPC method not found"。教训：**删 RPC 方法时要连调用点一起清理**（本次清理已完成）。

#### `RpcTarget.AllBuffered` —— Photon.Pun.RpcTarget

- **作用**：RPC 目标枚举。`AllBuffered` = 所有人执行 + **缓冲**（后加入的玩家也会收到这条 RPC 的重放）。其它常用值：All（仅当前在场者）、Others（仅别人）、OthersBuffered、MasterClient 等（本项目未用）。
- **在本项目中的用法**：原 `GameFailDetector.TriggerGameOver` 的失败广播（唯一一次 RPC 调用，已清理，见上）。
- **注意事项/坑**：Buffered RPC 会**永久存在房间的缓冲区**直到房间销毁——如果每次触发都缓冲，反复进出房间会重放大量旧 RPC；"结算弹窗"这类一次性事件其实用 All 更合适。这是 RPC 语义要点，项目当前用法量小未踩实坑。

#### `[PunRPC]` 特性 —— Photon.Pun.PunRPCAttribute

- **作用**：标记一个方法可被 `PhotonView.RPC("方法名", ...)` 远程调用；PUN 靠反射按名字查找（编辑器还会把名字缓存进 PhotonServerSettings 的 RpcList）。
- **在本项目中的用法**：**当前代码已无 `[PunRPC]` 方法**（2026-11 死代码清理）：`SlingShot.RemoteApplyForce`/`RemoteReset`（旧回合制房主代发/复位）已删除；`NetUnlockBallAtCurrentPos` 保留为普通本地方法、`[PunRPC]` 标记已移除，由 `OnTurnStateChanged` 本地直接调用。
- **注意事项/坑**：RPC 方法本来也可以**本地直接调用**（就是普通方法调用，不会发包）——`NetUnlockBallAtCurrentPos` 曾是这种"属性同步 + 本地方法"混合模式的载体。

#### `PhotonNetwork.AutomaticallySyncScene` —— Photon.Pun.PhotonNetwork

- **作用**：开关属性（默认 false）：开启后房主调 `LoadLevel` 时自动把全房间玩家切到同一场景。
- **在本项目中的用法**：`PhotonTeamManager.Awake`：`PhotonNetwork.AutomaticallySyncScene = true;`——联机开局/回大厅都依赖它（`PhotonTurnManager.HostSelectLevel` / `ReturnToLobbyRoutine` 的注释都点名它）。
- **注意事项/坑**：必须**在连接/建房之前**设置（本项目在 Awake）；开着它意味着非房主**永远不要**自己调 LoadScene 切关卡场景，否则和房主的同步互相踩（项目在 UI 里用 pendingPanel 机制规避）。

### 5.3 房间属性（状态同步的核心机制）

#### `ExitGames.Client.Photon.Hashtable` —— ExitGames.Client.Photon.Hashtable

- **作用**：Photon 自带的键值容器（继承自 `Dictionary<object, object>`，**键和值都是 object**），是 Room/Player 自定义属性的唯一载体。PUN 会自动序列化它通过网络传输。
- **在本项目中的用法**：`PhotonTurnManager` 的所有属性写入：
  
  ```csharp
  var ht = new Hashtable { { key, value } };          // 集合初始化器
  ht.Add(kvPairs[i].ToString(), kvPairs[i + 1]);      // 批量 Add
  PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out v);  // 读取
  ht.ContainsKey(ResKey(1))                            // 存在性判断
  ```
  
  项目定义了 5 个回合属性 + 4 个竞速属性（`roundOwner / ballState / eatenCount / gamePhase / selectedLevel / raceStart / raceResult / start_1 / start_2 / res_1 / res_2`）。
- **注意事项/坑（本项目最精密的一处防御）**：值取出后是 object，**拆箱必须精确匹配实际类型**——`PhotonTurnManager.GetByte` 注释："boxed byte 转 (int) 会抛 InvalidCastException"，所以用模式匹配逐个试：
  
  ```csharp
  if (v is byte b) return b;
  if (v is int i) return (byte)i;
  if (v is long l) return (byte)l;
  ```
  
  （`v is byte b` 是 C# 类型模式：判断类型并顺手赋值。）

#### `Room.SetCustomProperties(Hashtable propertiesToSet)` —— Photon.Realtime.Room

- **作用**：写入房间自定义属性并**自动广播给房间内所有客户端**——每个客户端的 `OnRoomPropertiesUpdate` 都会收到"哪些键变了"。写属性不需要房主身份，**但读改写竞态要自己防**。
- **在本项目中的用法**：`PhotonTurnManager.SetRoomProp` / `SetRoomProps`（都带 `if (!PhotonNetwork.IsMasterClient ...) return;` 守卫——只有房主写回合状态，避免双方同时写）；例外是竞速上报 `NotifyFirstLaunch` / `ReportRaceResult`——**每个玩家写自己的键**（`start_{自己ActorNr}` / `res_{自己ActorNr}`），键名隔离天然无冲突，这就是注释里"谁发射谁写入"的设计。
- **注意事项/坑（重要语义）**：`PhotonTurnManager.ResetRace` 里 `{ ResKey(1), null }`——**传 null 值 = 删除该属性**（这是 Photon 的官方语义，不是"存一个 null"）。重赛清空上一局结果全靠它。注意删除后 `CustomProperties.ContainsKey` 返回 false——`HasOwnStartTimestamp` 正是利用这一点判断"是否已记录过"。

#### `Room.CustomProperties`（`.TryGetValue` / `.ContainsKey`） —— Photon.Realtime.Room

- **作用**：只读视图（改它自己不广播，必须走 SetCustomProperties）。
- **在本项目中的用法**：
  - `PhotonTurnManager.GetByte/GetInt/GetString`：`TryGetValue(key, out object v)` 读值（null 时走默认值兜底）；
  - `IsRaceMode`：`CustomProperties.ContainsKey(PropRaceStart)`——**"raceStart 属性是否存在"本身就是模式开关**；
  - `HasOwnStartTimestamp`：`ContainsKey(StartKey(ActorNumber))` 判断自己是否发射过。
- **注意事项/坑**：`PhotonTurnManager.HasOwnStartTimestamp` / `ReportRaceResult` 注释反复强调：**"是否记录过"用属性存在性判断，不能用值判断——ServerTimestamp 可能为负**（见 5.6）。这是属性存在性（ContainsKey）和属性值（TryGetValue）的语义区别。

#### `PhotonNetwork.LocalPlayer`（`.ActorNumber`） —— Photon.Pun.PhotonNetwork → Photon.Realtime.Player

- **作用**：本机玩家对象。`ActorNumber` 是服务器分配的玩家编号（房主恒为 1，之后递增），房间内唯一且稳定——是给每个玩家"独立命名空间"的标准键。
- **在本项目中的用法**：`PhotonTurnManager.NotifyFirstLaunch / GetOwnStartTimestamp / ReportRaceResult`：`PhotonNetwork.LocalPlayer.ActorNumber` 生成 `start_1/start_2`、`res_1/res_2` 属性键；`RaceTimerHUD.ShowRaceResult` 用它判断"赢的是不是我"。
- **注意事项/坑**：别用 NickName 做玩家键（可重复、可改），ActorNumber 才是稳定 ID。

#### `Player`（`.NickName` / `.ActorNumber` / `.IsMasterClient`） —— Photon.Realtime.Player

- **作用**：远端玩家对象（OnPlayerEnteredRoom/OnPlayerLeftRoom 的参数）。`IsMasterClient`：该玩家当前是否是房主。
- **在本项目中的用法**：`PhotonTeamManager.OnPlayerEnteredRoom/OnPlayerLeftRoom` 打 `NickName` 日志；`PhotonTurnManager.OnPlayerLeftRoom` 的关键判断：`otherPlayer.IsMasterClient`——**房主掉线时 Photon 会自动把房主身份转移给剩下的玩家**，此时"离开的是房主"要用参数判断而不是用 `PhotonNetwork.IsMasterClient`（它已经变成 true 了）。

#### `DisconnectCause`（`DisconnectByClientLogic` / `TimeoutDisconnect` / `AppOutOfFocus` 等） —— Photon.Realtime.DisconnectCause

- **作用**：断线原因枚举，`OnDisconnected(DisconnectCause cause)` 的参数。常见值：`DisconnectByClientLogic`（自己调 Disconnect 的主动断开）、`TimeoutDisconnect`（心跳超时）、`AppOutOfFocus`（后台被踢）、`Exception` 等。
- **在本项目中的用法**：`PhotonTeamManager.OnDisconnected`：`if (cause == DisconnectCause.DisconnectByClientLogic || _intentionalDisconnect) return;`——**主动退出不自动重连**，其余原因（意外断线）进入 3 秒重连流程（并把 `_lastRoomName` 挂回 `_pendingJoinCode` 自动回房）。
- **注意事项/坑**：区分"主动"与"意外"是重连设计的前提；注释显示项目实际遭遇过 `TimeoutDisconnect` 和 `AppOutOfFocus` 两种意外断线（根因分别是 UDP 丢包和后台节流，分别用 FixedRegion/TCP 和 KeepAliveInBackground 解决）。

### 5.4 回调生命周期（MonoBehaviourPunCallbacks）

#### `MonoBehaviourPunCallbacks`（基类） —— Photon.Pun.MonoBehaviourPunCallbacks

- **作用**：PUN 的回调基类——继承它并 override 虚方法，就能收到连接/房间/属性变更事件。**不继承、只写同名方法是收不到回调的**。
- **在本项目中的用法**：`PhotonTeamManager : MonoBehaviourPunCallbacks`、`PhotonTurnManager : MonoBehaviourPunCallbacks` 两个管理器。PUN 在 Awake 里自动注册回调（`PhotonNetwork.AddCallbackTarget`）。
- **注意事项/坑**：子类 override 时一般不手动调 `base.OnXxx()` 也行（基类实现多为空），但销毁时 PUN 会自动注销；两个管理器都靠 `RuntimeInitializeOnLoadMethod` 自建并 DDOL，保证从进游戏到退游戏回调始终有人接收。

下面 8 个 override 是本项目实际用到的全部回调。**每个回调在哪个端触发**是理解联机逻辑的关键，逐个说明：

#### `OnConnectedToMaster()` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：`ConnectUsingSettings` 成功连上 Master 服务器后（本机）。
- **在本项目中的用法**：`PhotonTeamManager.OnConnectedToMaster`：执行**挂起的房间操作**——`if (_pendingCreateRoomName) DoCreateRoom(); else if (_pendingJoinCode) DoJoinRoom(_pendingJoinCode);`。因为点按钮时可能还没连上，先把意图存进 pending 字段，连上后补发。
- **注意事项/坑**：断线重连也会走这里——`OnDisconnected` 里挂起的 `_pendingJoinCode`（原房间名）在这里被消费，实现"掉线自动回原房间"。

#### `OnJoinedRoom()` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：CreateRoom 或 JoinRoom 成功后（本机）。**只有加入成功的一方触发**，对方不触发（对方走 OnPlayerEnteredRoom）。
- **在本项目中的用法**：`PhotonTeamManager.OnJoinedRoom`：记 `_lastRoomName`（断线重连用）、读房名/人数、通知 UI：`FindObjectOfType<UI>()?.OnPhotonJoinedRoom(roomName, PhotonNetwork.IsMasterClient);`——UI 层注释强调"【关键】玩家2的 JoinRoom 走这里才切 Waiting 面板（**回调驱动，不会假成功**）"。
- **注意事项/坑**：UI 面板切换必须挂在成功回调上而不是点击事件上——`UI.Btn_EnterRoom` 注释："不在此处预先 SwitchPanel(Waiting)，必须等 Photon OnJoinedRoom 成功回调里才切面板"，否则房间不存在时玩家会看到假成功。

#### `OnCreateRoomFailed(short returnCode, string message)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：CreateRoom 失败（如重名）。
- **在本项目中的用法**：`PhotonTeamManager.OnCreateRoomFailed`：清 pending、`FindObjectOfType<UI>()?.OnPhotonCreateRoomFailed(message)` 让 UI 回退到模式选择并显示错误。

#### `OnJoinRoomFailed(short returnCode, string message)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：JoinRoom 失败。
- **在本项目中的用法**：`PhotonTeamManager.OnJoinRoomFailed`：**按错误码翻译人话**：
  
  ```csharp
  string friendly = returnCode == 32762 ? "邀请码不存在或已过期" :
                    returnCode == 32765 ? "房间已满" : $"加入失败: {message}";
  ```
  
  然后 `FindObjectOfType<UI>()?.OnPhotonJoinRoomFailed(friendly)`。
- **注意事项/坑**：错误码 32762（GameDoesNotExist）/ 32765（GameFull）是 Photon 固定值，硬编码翻译是最简单可靠的做法；返回码是 short 类型。

#### `OnPlayerEnteredRoom(Player newPlayer)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：**房间里已有的每个客户端**收到（新加入者自己不触发，他走 OnJoinedRoom）。
- **在本项目中的用法**：`PhotonTeamManager.OnPlayerEnteredRoom`：打日志（`newPlayer.NickName`）+ `FindObjectOfType<UI>()?.OnRemotePlayerConnected();` → UI 刷新等待面板（"已加入"、解锁开始按钮）。

#### `OnPlayerLeftRoom(Player otherPlayer)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：房间内剩余的客户端收到（离开者自己不触发）。
- **在本项目中的用法**（**两个管理器都 override 了它，各管一摊**）：
  - `PhotonTeamManager.OnPlayerLeftRoom`：通知 UI 显示"玩家2离开了"；
  - `PhotonTurnManager.OnPlayerLeftRoom`：竞速逻辑——比赛已出结果且走的是房主 → 剩余玩家本地回大厅+退房；比赛未出结果且我是房主 → **把离开者记为失败**（写 `res_{对方ActorNumber} = "lose"`）然后立刻 `TryJudgeRace(ht)` 直接触发判定（注释："属性回调也可能触发，但有 raceResult 守卫不会重复"）。保证中途掉线的一方被自动判负，"剩下的玩家不会卡在关卡里永远等不到结果"。

#### `OnDisconnected(DisconnectCause cause)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：任何原因断线后（本机）。
- **在本项目中的用法**：`PhotonTeamManager.OnDisconnected` 三分支：① 主动断开（`DisconnectByClientLogic` 或 `_intentionalDisconnect` 标志）→ 直接返回；② 意外断线且之前在房间 → `_pendingJoinCode = _lastRoomName`（自动回房意图）；③ 启动 `ReconnectRoutine`（3 秒后查 `NetworkClientState` 确认仍是 Disconnected 才 `ConnectUsingSettings`，防重连协程重复）。

#### `OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)` —— Photon.Pun.MonoBehaviourPunCallbacks

- **触发时机**：**房间里每个客户端**（包括写属性的那台）在 `SetCustomProperties` 广播到达后。参数是**本次变化的键值**（不是全量属性）。
- **在本项目中的用法**：`PhotonTurnManager.OnRoomPropertiesUpdate` 是整个联机状态机的"总线"：
  1. `TryJudgeRace(propertiesThatChanged)`——房主看到 res_1/res_2 齐了就判定并广播 raceResult；
  2. 收到 `raceResult` → 两端各自 `StartCoroutine(ReturnToLobbyRoutine())` + `UI.SetPendingPanel` + `RaceTimerHUD.ShowRaceResult(rr)`（注释解释为何两端都设 pendingPanel："否则玩家2 永远留在比赛已结束的残局房间里"）；
  3. 收到 `roundOwner` 变化 → `FindObjectOfType<SlingShot>()?.OnTurnStateChanged()` 稳球（这是"属性同步驱动本地调用"替代 RPC 的路径）。
- **注意事项/坑**：
  - `propertiesThatChanged` 只含**变化项**，判断"哪个属性变了"要用 `propertiesThatChanged.ContainsKey(PropRaceResult)` 而不是读全量属性；
  - 该回调在所有端触发，**必须做身份守卫**（"房主才判定"、"两端都显示结果"分别处理），否则逻辑双跑；
  - 注释里的次序坑："TryJudgeRace 必须在 sling 判空之前——结算/返回不依赖弹弓是否存在"。

#### Photon 回调生命周期图

```text
点按钮（CreateRoom / JoinRoom）
        │
        ▼
PhotonNetwork.ConnectUsingSettings()          [NetworkClientState: PeerCreated/Disconnected]
        │  （异步：连 NameServer → 选区 → 握手 Master 服务器）
        ▼
OnConnectedToMaster()                          [ConnectedToMasterServer]
        │  消费 pending 意图：
        ├─ 有 _pendingCreateRoomName → CreateRoom(name, RoomOptions{MaxPlayers=2})
        │        │
        │        ├─ 成功 ──────────────► OnJoinedRoom() ─┐
        │        └─ 失败 ──────────────► OnCreateRoomFailed(code, msg)
        │
        └─ 有 _pendingJoinCode ──────► JoinRoom(code)
                 │
                 ├─ 成功 ──────────────► OnJoinedRoom() ─┐
                 ├─ 房间不存在(32762) ─► OnJoinRoomFailed ───► UI 显示"邀请码不存在"
                 └─ 房间已满(32765) ───► OnJoinRoomFailed ───► UI 显示"房间已满"
                                                          │
                              ┌───────────────────────────┘
                              ▼  （双方都在房间里了）
                 我方: OnJoinedRoom()     对方: OnPlayerEnteredRoom(newPlayer)
                              │
                              ▼  房内生命周期（可循环多次）
   ┌─ 房主: PhotonNetwork.LoadLevel("Level1") ──► AutomaticallySyncScene ──► 两端同场景
   ├─ 任意端: Room.SetCustomProperties(ht) ────► 所有端: OnRoomPropertiesUpdate(变化的键)
   │            （回合切换 / 竞速上报 / raceResult 广播全走这条总线）
   ├─ 对方加入 ──► OnPlayerEnteredRoom      对方离开 ──► OnPlayerLeftRoom(otherPlayer)
   │                                                   │
   │                                    ┌──────────────┴──────────────┐
   │                                    ▼                             ▼
   │                          比赛未出结果(房主): 记对方失败       比赛已结束且是房主离开:
   │                          → TryJudgeRace → raceResult        剩余玩家 LeaveRoom + 本地 LoadScene 自救
   ▼
意外断线（TimeoutDisconnect / AppOutOfFocus / ...）
        │
        ▼
OnDisconnected(cause)
        ├─ cause == DisconnectByClientLogic（主动退出）──► 结束，不重连
        └─ 意外断线 ──► 挂起原房间名 → 3 秒后 ConnectUsingSettings()
                          → 重走 OnConnectedToMaster → JoinRoom(原房间) → OnJoinedRoom

主动退出按钮 ──► LeaveRoom() ──► Disconnect() ──► OnDisconnected(DisconnectByClientLogic)
```

### 5.5 网络对象与同步（IPunObservable / PhotonStream）

#### `IPunObservable.OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)` —— Photon.Pun.IPunObservable

- **作用**：实现此接口的组件，若其 PhotonView 的 **Observed Components** 里注册了它，就会以固定频率被调用——所有权人在此**写**状态，其它人**读**。这是 PUN 的"值同步"通道（与 RPC 的"事件通知"相对）。
- **在本项目中的用法**：`BallSync : MonoBehaviour, IPunObservable`，`BallSync.OnPhotonSerializeView`：
  
  ```csharp
  if (stream.IsWriting)   // 我拥有这个对象 → 发
  {
      if (!pv.IsMine) return;
      stream.SendNext((Vector2)transform.position);
      stream.SendNext(rb.velocity);
      stream.SendNext(rb.angularVelocity);
      stream.SendNext(rb.isKinematic);
  }
  else                    // 我不拥有 → 收
  {
      if (pv.IsMine) return;
      stream.ReceiveNext(); ×4   // 顺序数量必须与发送端完全一致
  }
  ```
- **注意事项/坑**：
  - **读写必须严格对称**：SendNext/ReceiveNext 的顺序、数量、类型都要一一对应，错一个全错位（本项目 4 项对应 4 次 ReceiveNext）；
  - `SendNext(object)` 会把 Vector2 装箱成 object（显式 `(Vector2)` 转换后仍装箱）——这正是 5.3 里"拆箱类型坑"的同类问题在网络层的翻版；
  - 注释："隐藏的对方球不读取（SetActive(false) 后本回调不会被调用）"——组件被禁用时同步回调停跑，这是省流量的天然手段，但也意味着重新激活时数据是旧的。

#### `PhotonStream`（`.IsWriting` / `.SendNext(object)` / `.ReceiveNext()`） —— Photon.Pun.PhotonStream

- **作用**：序列化视图的读写通道。`IsWriting`：本机是否为所有权人（决定读还是写）；`SendNext` 按序写入；`ReceiveNext` 按序读出。
- **在本项目中的用法**：见上（BallSync.OnPhotonSerializeView）。

#### `PhotonMessageInfo` —— Photon.Pun.PhotonMessageInfo

- **作用**：同步附带信息（发送者、发送时刻等），本项目的实现签名里接收了但未读取。
- **在本项目中的用法**：`BallSync.OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)` 参数（留作扩展）。

### 5.6 服务器时钟

#### `PhotonNetwork.ServerTimestamp` —— Photon.Pun.PhotonNetwork

- **作用**：**服务器时钟**的当前时间戳（毫秒，int）。所有客户端读它得到的是同一个时间基准——这是联机计时的唯一公平时钟（本地 `Time.time` 各机不同步）。底层是 `TickCount`。
- **在本项目中的用法**：
  - `PhotonTurnManager.HostSelectLevel` / `MarkRaceStart`：`SetRoomProps(..., PropRaceStart, PhotonNetwork.ServerTimestamp)`——比赛开始时刻入库；
  - `PhotonTurnManager.NotifyFirstLaunch`：`int ts = PhotonNetwork.ServerTimestamp;` 写入 `start_{actor}`；
  - `PhotonTurnManager.ReportRaceResult`：`int elapsedMs = Mathf.Max(0, PhotonNetwork.ServerTimestamp - myStart);`——用时 = 结束时刻 − 自己第一次发射时刻；
  - `RaceTimerHUD.Update`：`(PhotonNetwork.ServerTimestamp - myStart) / 1000f` 每帧刷新计时显示。
- **注意事项/坑（本项目注释里最显眼的警告）**：
  - **"ServerTimestamp 开机不足 24.9 天时为负数"**（`RaceTimerHUD.Update` 注释：底层是 TickCount，`Environment.TickCount` 从 int.MinValue 起算、约 24.9 天归零穿过负数区间）。两个直接后果，代码都做了防御：
    1. 不能用 `timestamp <= 0` 判断"没记录过"——用**属性存在性**（`ContainsKey`）判断（`HasOwnStartTimestamp` 注释："ServerTimestamp 可能为负，不能用值判断"）；
    2. 差值计算 `ServerTimestamp - myStart` 因符号翻转可能出错，`ReportRaceResult` 用 `Mathf.Max(0, ...)` 兜底防负用时。
  - int 毫秒约 24.9 天溢出归零一次，跨归零点的差值同样是错的——短对局无感，长对局需注意。

---

## 六、System 标准库

#### `System.Collections.IEnumerator` / 协程语法（`yield return null` / `yield return new WaitForSeconds(t)` / `yield break`） —— System.Collections / UnityEngine

- **作用**：协程=可暂停续跑的迭代器方法。`StartCoroutine` 启动；`yield return null` = 让出本帧、下一帧继续；`yield return new WaitForSeconds(t)` = 等待 t 秒（**受 Time.timeScale 影响**，timeScale=0 时永久挂起）；`yield break` = 提前结束协程。
- **在本项目中的用法**：
  - `SlingShot.DragBall`（IEnumerator）：拉弓期间 `while (Input.GetMouseButton(0)) { ...每帧更新球位置和轨迹...; yield return null; }`——用协程代替 Update 状态机跟踪拖拽，松手后继续执行发射代码（顺序逻辑天然连贯）；
  - `PhotonTurnManager.ReturnToLobbyRoutine`：`yield return new WaitForSeconds(3f);` 结算面板展示 3 秒后房主回大厅；
  - `PhotonTeamManager.ReconnectRoutine`：断线等 3 秒重连，中途 `yield break`（发现已在连接中就放弃）。
- **注意事项/坑**：`SlingShot` 里三处 `StopAllCoroutines()`（RPC 稳球/接管时）——旧拖拽协程若还活着会和新状态打架；协程随 MonoBehaviour 销毁自动停止，但 DDOL 对象上的协程跨场景存活（ReturnToLobbyRoutine 依赖这一点）。

#### `MonoBehaviour.StartCoroutine(IEnumerator)` / `StopAllCoroutines()` —— UnityEngine.MonoBehaviour

- **作用**：启动/停止本组件上的协程。
- **在本项目中的用法**：`PhotonTurnManager.ReturnToLobbyRoutine` 的 `StartCoroutine(...)`、`PhotonTeamManager.ReconnectRoutine`、`SlingShot.DragBall`；`SlingShot.NetUnlockBallAtCurrentPos` 的 `StopAllCoroutines()`。
- **注意事项/坑**：`PhotonTeamManager.OnDisconnected` 用 `_isReconnecting` 标志防重连协程重复启动（StopAllCoroutines 也可以，但标志位在多入口下更稳）。

#### `HashSet<T>`（`.Add` / `.Contains` / `.RemoveWhere`） —— System.Collections.Generic.HashSet<T>

- **作用**：无重复集合，Contains 是 O(1)。
- **在本项目中的用法**：`UI.cs` 两处：
  - `HashSet<Button> registeredButtons`——防止对同一按钮重复绑音效/悬停动画：`registeredButtons.RemoveWhere(b => b == null)`（先清死引用）→ `Contains` → `Add`；
  - `HashSet<RectTransform> managedSet`——Awake 诊断循环里判断哪个 Canvas 根对象是"未注册面板"（O(1) 查询替代 List 的 O(n)）。
- **注意事项/坑**：`RemoveWhere(b => b == null)` 能清掉**被销毁的 Unity 对象**引用（Unity 假 null 判断在 lambda 里依然成立）。

#### `Environment.StackTrace` —— System.Environment

- **作用**：当前调用栈字符串，诊断利器。
- **在本项目中的用法**：`UI.OnDestroy` 探针日志：`Debug.Log($"[UI] 💀 UI OnDestroy: ...{Environment.StackTrace}")`——注释"打印完整销毁链，用于定位'谁在游戏进行中销毁了 UI'"（需要 `using System;`）。

#### `Regex.IsMatch(string input, string pattern)` —— System.Text.RegularExpressions.Regex

- **作用**：正则匹配。
- **在本项目中的用法**：`UI.Btn_EnterRoom` 校验邀请码：`if (!System.Text.RegularExpressions.Regex.IsMatch(input, @"^\d{6}$")) { ShowTeamModeError("邀请码必须是6位数字"); return; }`——`@""` 逐字字符串免转义反斜杠。

#### `System.Array.IndexOf<T>(T[] array, T value)` —— System.Array

- **作用**：在数组中找元素下标，找不到返回 -1。
- **在本项目中的用法**：`UI.ShowFullScreen` / `UI.FadeOut`：`int index = System.Array.IndexOf(panels, cg);`——从 CanvasGroup 反查它在 panels 数组里的索引（拿对应的 originalPositions 复位动画基准）。

#### `string` 系列（`IsNullOrEmpty` / `StartsWith` / `Contains` / `Trim` / `Substring` / `IndexOf` / `int.TryParse`） —— System.String

- **在本项目中的用法**：
  - `string.IsNullOrEmpty`：pending 字段判空（`PhotonTeamManager` 多处）、结果判空（`PhotonTurnManager.ReportRaceResult/TryJudgeRace`）；
  - `StartsWith("win")`：竞速结果字符串 `win:{毫秒}` / `lose` 的前缀判断（`PhotonTurnManager.ReportRaceResult/TryJudgeRace`）、场景名 `scene.name.StartsWith("Level")`（`UI.OnSceneLoaded/Btn_NextLevel`、`RaceTimerHUD.Update`）；
  - `Contains`：`UI.TryBindByName` 的模糊匹配按钮名；
  - `Trim`：输入邀请码去空格（`UI.Btn_EnterRoom`）；
  - `Substring(idx + 1)` / `IndexOf(':')`：从 `win:12345` 里抠出毫秒数（`PhotonTurnManager.ParseWinTime`）；`sceneName.Substring(5)` 抠关卡号（`UI.Btn_NextLevel`）；
  - `int.TryParse(s, out int t)`：安全解析（失败返回 false 不抛异常），配合 Substring 解析关卡号和用时（`UI.Btn_NextLevel`、`PhotonTurnManager.ParseWinTime`）。
- **注意事项/坑**：TryParse 的 out 变量是 C# 7 内联声明；`Substring` 越界会抛异常，项目里调用点都先做了 StartsWith/IndexOf 保证。

#### `is` 类型模式匹配（`v is byte b` / `v is int i` / `v is long l`） —— C# 语言特性

- **作用**：判断类型并声明强类型变量，一步完成。
- **在本项目中的用法**：`PhotonTurnManager.GetByte / GetInt` 对 Hashtable 取出的 object 拆箱（见 5.3 坑说明）。

#### `?.` null 条件运算符 与 Unity 假 null —— C# 语言特性 × UnityEngine.Object

- **作用**：`a?.M()` 在 a 为 null 时跳过调用。**但对 UnityEngine.Object 有致命歧义**：被 Destroy 的对象 == null 为 true（引擎重载了 == 运算符，"假 null"），可是 C# 层引用本身**不为 null**——所以 `?.` 判断的是 C# 引用而非 Unity 生存期，**会把已销毁对象放行进方法**。
- **在本项目中的用法与坑**（多处注释直接点名）：
  - `UI.OnDestroy`："清理悬空单例引用，防止 `?.` / static 引用放行已销毁对象"——`if (Instance == this) Instance = null;`；
  - `UI.GetPanelSafe`："纵深防御：UI 本体已被 Destroy 时（?. 放行了悬空引用），直接放弃 `if (this == null) return null;`"；
  - 反面教材：`PhotonTurnManager` 顶部注释——`PhotonTurnManager.Instance?.HostSelectLevel(...)` 在 Instance 为 null 时**静默失败**，bug 长期潜伏无报错。
- **结论**：对 MonoBehaviour 字段/单例判活，用 `== null`（触发 Unity 重载运算符），别依赖 `?.`；`?.` 只对纯 C# 对象（如 Hashtable）安全。

#### `foreach` + `IDictionary` / `ContainsKey` / `TryGetValue`（Hashtable 操作） —— System.Collections.Generic.IDictionary

- **作用**：Dictionary 系接口方法。
- **在本项目中的用法**：`PhotonTurnManager.GetByte/GetInt/GetString` 的 `TryGetValue(key, out v)`、`TryJudgeRace` 的 `changed.ContainsKey(...)`（判断**本次变化**里有没有某键）、`IsRaceMode` 的 `CustomProperties.ContainsKey(...)`、`Debug.Log` 里直接打印 Hashtable（其 ToString 列出全部键值）。

#### `Environment.TickCount`（间接） —— System.Environment

- **作用**：系统开机毫秒数（int，约 24.9 天回绕）——`PhotonNetwork.ServerTimestamp` 的底层来源（本代码未直接调用，但它解释了 5.6 的负数坑，此处收录便于理解）。

---

## 七、易混淆 API 对比

### 7.1 `SceneManager.LoadScene` vs `PhotonNetwork.LoadLevel`

|                                                                                                | `SceneManager.LoadScene`                                        | `PhotonNetwork.LoadLevel`                                                   |
| ---------------------------------------------------------------------------------------------- | --------------------------------------------------------------- | --------------------------------------------------------------------------- |
| 影响范围                                                                                           | **只有本机**切场景                                                     | 开启 `AutomaticallySyncScene` 时**全房间**跟着房主切                                   |
| 谁该调                                                                                            | 单机流程；断线自救（`PhotonTurnManager.OnPlayerLeftRoom` 里房主离开后玩家2 本地回大厅） | 联机开局选关（`PhotonTurnManager.HostSelectLevel`）、联机结算回大厅（`ReturnToLobbyRoutine`） |
| 前置条件                                                                                           | 无                                                               | 必须是房主调用；且 Awake 里已设 `AutomaticallySyncScene = true`                         |
| 本项目教训：联机时用本地 LoadScene 会"各切各的场景"——两端进不同关卡直接断联；而结算后所有人回大厅必须走 LoadLevel（房主）+ 两端各自的 LeaveRoom 收尾。 |                                                                 |                                                                             |

### 7.2 `Destroy` vs `SetActive(false)`

|                                                                                                          | `Destroy`                                                 | `SetActive(false)`                                             |
| -------------------------------------------------------------------------------------------------------- | --------------------------------------------------------- | -------------------------------------------------------------- |
| 生存期                                                                                                      | 对象永久消失，引用变假 null                                          | 对象还在，随时 SetActive(true) 复活                                     |
| 回调                                                                                                       | 触发 OnDestroy                                              | 触发 OnDisable/OnEnable；Update 等停跑                               |
| 本项目用例                                                                                                    | 单例防重复自毁（`UI.Awake`）、消耗性触发器自杀（`Wintrigger`/`PowerUpReset`） | 面板显隐（`UI` 全套）、隐藏对方的球（`BallSync.Start` + `SlingShot.Update` 兜底） |
| 注意：`BallSync` 靠 `SetActive(false)` 让对方的球停止 `OnPhotonSerializeView` 收发（组件禁用即停）——Destroy 会破坏网络对象所有权，不能这么干。 |                                                           |                                                                |

### 7.3 `PhotonView.IsMine` vs `PhotonNetwork.IsMasterClient`

|                                                                                                                                                                    | `IsMine`                                                 | `IsMasterClient`                                                   |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------- | ------------------------------------------------------------------ |
| 语义                                                                                                                                                                 | **这个网络对象**归不归我（对象级）                                      | **这个玩家**是不是房主（房间级）                                                 |
| 变化                                                                                                                                                                 | 恒定（所有权不转移时）                                              | 房主离开会**自动转移**给剩下的人                                                 |
| 本项目用例                                                                                                                                                              | `BallSync.Start` 区分我的球/对方的球；`OnPhotonSerializeView` 读写分派 | 回合属性写入守卫（`SetRoomProp`）、竞速判定（`TryJudgeRace`）、开始游戏（`StartTeamGame`） |
| 坑：`PhotonTurnManager.OnPlayerLeftRoom` 必须用**参数** `otherPlayer.IsMasterClient` 判断"离开的是不是房主"——因为房主掉线瞬间 Photon 已把房主转给我，`PhotonNetwork.IsMasterClient` 此时是 true，判断会失效。 |                                                          |                                                                    |

### 7.4 对象查找四兄弟：`FindObjectOfType` / `GameObject.Find` / `FindGameObjectsWithTag` / `transform.Find`

|                                                                                                                                                                      | 按什么找   | 找几个 | 找得到 inactive？ | 本项目用例                                    |
| -------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------ | --- | ------------- | ---------------------------------------- |
| `FindObjectOfType<T>`                                                                                                                                                | 类型     | 第一个 | 否             | 找 UI/SlingShot/GameFailDetector（跨脚本通信）   |
| `GameObject.Find(name)`                                                                                                                                              | 名字     | 第一个 | 否             | `SlingShot.Start` 删旧球（精确匹配不误伤 `(Clone)`） |
| `FindGameObjectsWithTag`                                                                                                                                             | Tag    | 全部  | 否             | `SlingShot.Update` 扫全部球做隐藏兜底             |
| `transform.Find(name)`                                                                                                                                               | 直接子物体名 | 第一个 | **是**         | `UI.BindPanelByName` 在 Canvas 下找面板       |
| 共同教训（`UI.cs`）：多场景/Additive 加载后"第一个"是谁不可控（找到过 Level1 的 Canvas），需要按 `scene.name` 过滤或缓存引用；`FindObjectsByType(..., FindObjectsInactive.Include)` 是唯一能扫到未激活对象的版本（面板自愈靠它）。 |        |     |               |                                          |

### 7.5 本地 `Instantiate` vs `PhotonNetwork.Instantiate`

- 本地 `Instantiate`：纯客户端克隆，**无网络身份**。本项目只用于单机兜底生成本地球（`SlingShot.Start`）。
- `PhotonNetwork.Instantiate`：两端同步生成 + 自动挂 PhotonView + 所有权归创建者 + prefab 必须在 Resources。联机生球（`SlingShot.Start`）必用它，否则对方屏幕上根本没有这颗球。
- 隐藏细节：网络生成的名字带 `(Clone)`，`GameObject.Find("Player")` 靠这一点区分删除对象。

### 7.6 `RPC` vs `SetCustomProperties`（状态同步二选一）

- `PhotonView.RPC`：即时"事件"，像函数调用；方法必须挂在 **PhotonView 所在对象**上（`SlingShot.OnTurnStateChanged` 注释的血泪：弹弓上的脚本借 Ball 的 View 发 RPC → 找不到方法报错）；`AllBuffered` 还会给后加入者重放。
- `SetCustomProperties`：持久"状态"，随属性广播，新加入者读全量就能获得最新状态；天然适合"回合归属/比赛结果"这类**需要被后到者看见**的数据。
- 本项目最终架构：回合切换、竞速结果全走属性总线（`OnRoomPropertiesUpdate`），**RPC 调用已全部移除**。注释原话："属性同步 → 两端 OnRoomPropertiesUpdate → 各自本地稳球"。

### 7.7 `WaitForSeconds(3f)` vs `yield return null`

- `WaitForSeconds`：等待真实秒数，**受 `Time.timeScale` 影响**（timeScale=0 永久卡住——`UI.Btn_Restart` 里重置 timeScale=1 的防御与它相关）。
- `yield return null`：只等一帧，常用于"每帧做点事"的循环（`SlingShot.DragBall` 的拖拽循环）。

### 7.8 `Time.time` vs `PhotonNetwork.ServerTimestamp`

|                                                                                       | `Time.time`                      | `ServerTimestamp`                               |
| ------------------------------------------------------------------------------------- | -------------------------------- | ----------------------------------------------- |
| 时钟源                                                                                   | 本机游戏时间（受 timeScale）              | Photon 服务器（全端一致）                                |
| 类型/单位                                                                                 | float 秒                          | int 毫秒，**开机 24.9 天内为负**                         |
| 本项目用例                                                                                 | 单机计时（`RaceTimerHUD.Update` 单人分支） | 竞速计时起点与差值（`PhotonTurnManager` / `RaceTimerHUD`） |
| 联机计时绝不能用 Time.time（两台电脑开机时间不同）——但 ServerTimestamp 的负数特性又决定了"是否开始计时"必须用属性存在性判断而非时间值判断。 |                                  |                                                 |

### 7.9 Unity 假 null（`== null` 为 true）vs C# 真 null

- Unity 对 `UnityEngine.Object` 重载了 `==`：对象被 Destroy 后 `obj == null` 是 **true**，但 C# 引用还在（还能调 `GetInstanceID()` 等不碰原生层的成员）。
- 后果：`?.` 和 `is null` 判的是 C# 引用，**拦不住假 null**（见 6 章 `?.` 条目）；`FindObjectOfType` 等引擎方法能正确识别假 null；`HashSet.RemoveWhere(b => b == null)` 能清理死引用。
- 本项目对应防御：`UI.GetPanelSafe` 的 `if (this == null)` 纵深防御、`UI.OnDestroy` 置空单例、`UI.RebindAllPanels` 场景重载后全量重绑引用。

### 7.10 `DOKill` vs `DOComplete`（DOTween 收尾二选一）

- `DOKill()`：立刻终止，**不执行** OnComplete——适合"换新动画前清场"（`UI.RegisterButtonHoverAnim`）。
- `DOComplete(true)`：瞬间播完**并执行** OnComplete——适合"让收尾逻辑跑完"（`UI.HideAllPanels` 需要回调里的 SetActive(false) + transform 复位）。

---

## 附：统计说明

- 本文条目按"API 名"计（重载算一条、枚举值并入所属枚举条目、属性组并入所属类型条目）。
- ~~遗留调用~~（2026-11 死代码清理已全部删除）：`UI.GenerateRoomCode`（M1 遗留、无调用者）、`SlingShot.RemoteApplyForce/RemoteReset`（旧回合制 [PunRPC]、无调用者）、`GameFailDetector` 对 `"NetShowGameOver"` 的 RPC 调用（方法早已不存在）、`SlingShot.IsHostOrOffline`（仅被上述两个删除方法使用的孤儿属性）。相关坑位保留作为教训。
- `PhotonServerSettings.asset` 的 RpcList 缓存中仍残留 `"NetShowGameOver"` 等旧名——只是缓存数据，无调用点即无害，无需处理。
