# Play to the Eye 🎯

> 一款基于 Unity 2D 的物理弹射益智游戏，拖拽小球发射 → 收集星星 → 闯关通关。
> 独立开发完成，共 5 个场景、13 个 C# 脚本、9 个 UI 面板，支持**单机闯关**与**双人联机竞速**，含完整音频系统。

[![Unity](https://img.shields.io/badge/Unity-2022.3.42f1c1-blue.svg?style=for-the-badge&logo=unity)](https://unity.com)
[![C%23](https://img.shields.io/badge/C%23-9B4F96?style=for-the-badge&logo=c-sharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![Platform](https://img.shields.io/badge/Platform-WebGL-9ea6ff.svg?style=for-the-badge)](https://docs.unity3d.com/Manual/webgl.html)
[![Cloudflare](https://img.shields.io/badge/Deploy-Cloudflare%20Pages-orange.svg?style=for-the-badge&logo=cloudflare)](https://pages.cloudflare.com/)
[![Photon](https://img.shields.io/badge/Photon-PUN%202-4B8BBE.svg?style=for-the-badge)](https://www.photonengine.com/pun)

**🎮 在线试玩（WebGL）**：[https://play-to-the-eye.pages.dev](https://play-to-the-eye.pages.dev)

**📹 B 站演示视频**：[待上传后替换链接]

---

## 📸 游戏截图

> 把下面的截图占位符替换成你自己的游戏截图（建议 1920×1080 或 1280×720 PNG）。
> 截图放到 `docs/screenshots/` 目录下，或直接粘到仓库根目录。

### 主菜单
![MainMenu](docs/screenshots/mainmenu.png)

### 选关界面
![LevelSelect](docs/screenshots/levelselect.png)

### 关卡实录
| Level 1 | Level 2 |
|---------|---------|
| ![L1](docs/screenshots/level1.png) | ![L2](docs/screenshots/level2.png) |

### 通关 & 失败结算
| 恭喜通关 | 游戏结束 |
|----------|----------|
| ![Victory](docs/screenshots/victory.png) | ![GameOver](docs/screenshots/gameover.png) |

---

## 🛠️ 技术栈

| 分类 | 技术 | 版本 / 说明 |
|------|------|-------------|
| 游戏引擎 | Unity | 2022.3.42f1c1 LTS |
| 编程语言 | C# | .NET Standard 2.1 |
| 物理系统 | Unity 2D Physics | Rigidbody2D + Collider2D + Trigger |
| 音频系统 | Audio Mixer | 分组混音（BGM / SFX）+ 音量参数暴露 |
| UI 框架 | UGUI + TextMeshPro | Canvas + CanvasGroup + DOTween 动画 |
| 联机框架 | Photon PUN 2 | 房间 / CustomProperties / RPC / 场景同步（TCP · 亚洲节点） |
| 动画库 | DOTween (Demigiant) | Sequence / Join / SetEase |
| 构建目标 | WebGL | IL2CPP 后端 |
| 部署平台 | Cloudflare Pages | 免费静态托管 |

---

## 🎮 功能清单

| 模块 | 功能 | 对应脚本 |
|------|------|----------|
| 🎯 **核心玩法** | 拖拽弹弓发射小球、轨迹预测线、二次弹射道具 | `SlingShot.cs` / `PowerUpReset.cs` |
| ⭐ **关卡系统** | 4 个关卡场景（Level1-4）、分组页 → 选关流程、通关判定 | `Wintrigger.cs` / Unity Build Settings |
| ⏱️ **失败检测** | 总时限超时、停稳后闲置超时、球掉出屏幕 → GameOver | `GameFailDetector.cs` / `SlingShot.cs` |
| 🌐 **联机房间** | Photon 连接、6 位房间码建房/加入/退出、房间状态同步、断线自动重连 | `PhotonTeamManager.cs` |
| 🏁 **联机竞速** | 房主权威判定、各自独立物理、服务器时钟计时、胜负广播、3 秒回分组页 | `PhotonTurnManager.cs` / `BallSync.cs` / `RaceTimerHUD.cs` |
| 🔊 **音频系统** | BGM 循环播放、音效叠加播放、分组混音控制、音量滑块持久化 | `AudioManager.cs` / `BallCollisionAudio.cs` |
| 📱 **UI 面板** | 主菜单 / 分组 / 选关 / 帮助 / 设置 / 胜利 / 失败 / 组队邀请 / 等待大厅 — 9 个面板、自动按钮音效、悬停缩放微交互 | `UI.cs` |
| 🔧 **辅助系统** | 星星自旋转、传送带往返运动 | `Rotatebyitself.cs` / `ConveyorLoop.cs` |

---

## 📂 项目结构

```
play to the eye/
├── Assets/
│   ├── Scenes/                    # 5 个 Unity 场景
│   │   ├── MainMenu.unity         # 主菜单 + 分组/选关/联机/设置等全部面板
│   │   └── Level1.unity ~ Level4.unity
│   ├── Scripts/                   # 13 个 C# 脚本
│   │   ├── AudioManager.cs        # 全局音频单例（DontDestroyOnLoad）
│   │   ├── UI.cs                  # UI 面板管理 + 动画 + 按钮自动绑定
│   │   ├── SlingShot.cs           # 弹弓拖拽 + 轨迹预测 + 发射
│   │   ├── PowerUpReset.cs        # 星星拾取 Trigger → 播放音效 → 二次弹射
│   │   ├── Wintrigger.cs          # 胜利 Trigger 检测
│   │   ├── GameFailDetector.cs    # 超时 + 静止 + 掉屏判定
│   │   ├── BallCollisionAudio.cs  # 小球碰撞 → 播放落地音效
│   │   ├── ConveyorLoop.cs        # 传送带往返运动
│   │   ├── Rotatebyitself.cs      # 自旋转通用组件
│   │   ├── PhotonTeamManager.cs   # 联机连接 / 建房 / 加入 / 退房 / 断线重连
│   │   ├── PhotonTurnManager.cs   # 竞速裁判：结果汇总、判定、广播、回大厅
│   │   ├── BallSync.cs            # 球的网络身份：我的球本地模拟、对方的球隐藏
│   │   └── RaceTimerHUD.cs        # 代码自动生成的顶部计时 HUD
│   ├── Photon/                    # Photon PUN 2 SDK
│   ├── audios/                    # BGM + 6 个 SFX + AudioMixer
│   ├── Prefabs/                   # Player / Slingshot 预制体
│   └── kenney_*/                  # Kenney 免费 2D 资源包
├── Docs/                          # 脚本讲解 / API 调用文档
└── ProjectSettings/               # Unity 项目配置
```

---

## 🏗️ 核心实现亮点

### 1. 全局音频单例 + Audio Mixer 分组混音

```csharp
// AudioManager.cs — 单例保证场景切换不重复
public static AudioManager Instance { get; private set; }
void Awake()
{
    if (Instance != null) { Destroy(gameObject); return; }
    Instance = this;
    DontDestroyOnLoad(gameObject);
}

// 音量转换：线性值（0~1）→ 对数 dB 值
public void SetBGMVolume(float sliderValue)
{
    float dB = Mathf.Log10(Mathf.Clamp(sliderValue, 0.0001f, 1f)) * 20f;
    gameMixer.SetFloat("BGM_Volume", dB);  // 控制 Mixer 暴露参数
}
```

**为什么用对数转换？** 人耳对音量的感知是对数关系。如果滑块从 0.5 降到 0.25，线性模式下人只感觉降了一点；对数模式每减 6dB 人耳感知为"减半"。

### 2. 弹弓物理 + 轨迹预测

```csharp
// 轨迹预测：匀加速运动方程 position = p0 + v*t + 0.5*g*t²
Vector2 velocity = pullDir.normalized * launchForce / ballRb.mass;
for (int i = 0; i < points; i++)
{
    float t = i * timestep;
    Vector2 pos = startPos + velocity * t + 0.5f * Physics2D.gravity * t * t;
    line.SetPosition(i, pos);
}
```

**为什么手动算轨迹？** 比 `Physics2D.Simulate` 性能好（不需要模拟整个物理世界），且不会干扰场景中的其他物理对象。

### 3. UI 面板状态管理 + DOTween 动画序列

```csharp
// 面板出现前强制复位 transform，防止动画残留
RestorePanelTransform(index);

Sequence seq = DOTween.Sequence();
seq.Join(cg.DOFade(1, 0.25f).SetEase(Ease.OutQuad));
seq.Join(cg.transform.DOScale(1, 0.35f).SetEase(Ease.OutBack));
seq.Join(cg.transform.DOLocalMoveY(basePos.y, 0.35f).SetEase(Ease.OutCubic));
seq.OnComplete(() => cg.blocksRaycasts = true);
```

**为什么要复位？** 面板的 DOTween 动画会修改 `localScale`（0.8→1）和 `localPosition`（±40px 偏移），如果 `HideAllPanels` 直接 `SetActive(false)` 跳过复位，下次激活时带着错误的 transform，子对象位置就会错乱。

### 4. 自动按钮音效绑定 + HashSet 去重

```csharp
void RegisterButtonSounds()
{
    foreach (var btn in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
    {
        if (registeredButtons.Contains(btn)) continue;
        registeredButtons.Add(btn);
        btn.onClick.AddListener(() => AudioManager.Instance.PlayButton());
    }
}
```

**两个关键设计**：
- `FindObjectsInactive.Include`：找到隐藏面板里的按钮，激活后音效自动生效
- `HashSet<Button>`：O(1) 查找去重，防止场景加载时重复绑定导致一次点击播多次音效

### 5. 双人联机竞速：房主权威 + 各自物理 + 服务器计时

```csharp
// PhotonTurnManager：双方结果都写进 Room 属性后，房主统一判定并广播
void OnRoomPropertiesUpdate(Hashtable changed)
{
    if (!PhotonNetwork.IsMasterClient) return;
    if (changed.ContainsKey("res_1") && changed.ContainsKey("res_2"))
        TryJudgeRace();   // 1=房主胜 2=玩家2胜 3=平局
}
```

**三个关键设计**：
- **各自物理**：`BallSync` 里 `pv.IsMine` 的球本地模拟，非自己的球直接 `SetActive(false)`，两端互不干扰，避免物理同步抖动。
- **服务器时钟**：第一次发射时写入 `start_{ActorNumber}` 服务器时间戳，跨端计时公平。
- **状态自愈**：`PhotonTeamManager` / `PhotonTurnManager` / `RaceTimerHUD` 都用 `RuntimeInitializeOnLoadMethod` 自动创建常驻单例，不依赖场景手动摆放。

---

## 🪤 踩坑记录（面试加分！）

### 坑 1："Failed to load mono" — Windows 打包崩溃

**现象**：Windows Build 后双击 exe 弹出 `Fatal error: Failed to load mono`。

**根因**：杀毒软件（Windows Defender 等）把 `MonoBleedingEdge/x86_64/mono-2.0-bdwgc.dll` 当作可疑文件删除了。

**解决**：
1. 杀毒软件保护历史 → 还原被删 DLL
2. **添加排除项**：把打包输出文件夹 + Unity 安装目录都加入排除列表
3. 长期方案：Player Settings → Scripting Backend 从 `Mono` 改为 **`IL2CPP`**，编译成 C++ 原生 DLL，不再依赖 mono 解释器

### 坑 2：WebGL 构建后白屏

**现象**：Cloudflare Pages 部署后打开网址是空白页，Console 报 `Uncaught ReferenceError` 或解压失败。

**根因**：Player Settings 里 `Compression Format = Gzip`，Cloudflare Pages 自动 gzip 时与 Unity 的内置 gzip 冲突。

**解决**：
- `Compression Format` 设为 **Disabled**（让 Cloudflare Pages 负责压缩）
- 必须勾选 **Decompression Fallback**（Safari/Firefox 依赖它）
- 部署前**本地用 `python -m http.server` 测试一遍**，别直接扔上去

### 坑 3：Slider 拖不到最右端

**现象**：Unity 默认 Slider 的 Handle 滑条到头就停住，离右端还有一截。

**根因**：`Fill` 子对象的 RectTransform Anchor 没有正确设置，没有撑满整个轨道宽度。

**解决**：Fill → Anchor Presets → 按住 Alt 选 **Stretch-Stretch**（四角拉伸）。

### 坑 4：DOTween 动画残留 — 返回大厅后面板错乱

**现象**：通关后点"返回大厅"，LevelSelect 面板缩放比例不对，子按钮位置偏移。

**根因**：`DOTween.Sequence` 修改了面板的 `localScale` 和 `localPosition`，`HideAllPanels()` 直接 `SetActive(false)` 跳过了动画复位。下次激活时 transform 带着上次动画的"脏值"。

**解决**：在 `InitPanel` 时保存每个面板的原始 `localPosition` 和 `localScale`，每次 Show/Hide 前强制 `RestorePanelTransform(index)` 复位。动画调用 `.DOComplete(true)` 强制终止残留 Tween。

### 坑 5：隐藏面板里的按钮没音效

**现象**：主菜单按钮有音效，但通关弹窗、设置面板里的按钮点击没声音。

**根因**：`FindObjectsByType<Button>()` 默认只查找 `activeSelf == true` 的对象。隐藏面板里的 Button 被跳过，没绑定 `onClick` 回调。

**解决**：加 `FindObjectsInactive.Include` 参数，同时把 `Start()` 里的注册改到 `SceneManager.sceneLoaded` 事件回调里（DontDestroyOnLoad 对象跨场景时不触发 Start）。

### 坑 6：Photon 双开测试频繁断线（TimeoutDisconnect）

**现象**：双开客户端测试时，切到另一个窗口就掉线，日志报 `TimeoutDisconnect` / `SocketError:0`。

**根因**：应用失焦后被系统节流，PUN 心跳停止 → 握手超时；默认 Best Region 还要 ping 一圈节点，进一步放大超时窗口；国内网络 UDP 高端口丢包率高。

**解决**（`PhotonTeamManager.Awake`）：
```csharp
Application.runInBackground = true;              // 后台保持运行
PhotonNetwork.KeepAliveInBackground = 60000;     // 失焦后保持心跳 60 秒
PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = "asia"; // 跳过选路，缩短握手
PhotonNetwork.PhotonServerSettings.AppSettings.Protocol = ConnectionProtocol.Tcp; // 国内更稳
```

---

## 🚀 部署说明

### WebGL 打包（Unity 编辑器）

```
File → Build Settings → WebGL → Switch Platform
  ↓
Player Settings → 设好上面表格里的参数（Compression=Disabled!）
  ↓
Build → 选空文件夹（如 D:\Builds\PTE_WebGL）→ 等 5-15 分钟
  ↓
本地测试：python -m http.server 8080 → http://localhost:8080
  ↓
Cloudflare Pages → Upload assets → 拖整个文件夹 → Deploy
```

### 关键参数速查

| 参数 | 值 | 原因 |
|------|-----|------|
| Compression Format | Disabled | 避免与 Cloudflare gzip 冲突白屏 |
| Decompression Fallback | ✅ | Safari/Firefox 兼容 |
| Scripting Backend | IL2CPP | WebGL 唯一支持 |
| Company Name | 非 DefaultCompany | WebGL PlayerPrefs 存储路径依赖 |

---

## 📋 代码引用索引（面试/定位用）

| 功能 | 文件路径 |
|------|----------|
| 全局音频单例 | `play to the eye/Assets/Scripts/AudioManager.cs` |
| UI 面板管理（含 DOTween 动画） | `play to the eye/Assets/Scripts/UI.cs` |
| 弹弓物理 + 轨迹预测 | `play to the eye/Assets/Scripts/SlingShot.cs` |
| 星星拾取 Trigger | `play to the eye/Assets/Scripts/PowerUpReset.cs` |
| 胜利 Trigger | `play to the eye/Assets/Scripts/Wintrigger.cs` |
| 失败检测（超时 + 静止） | `play to the eye/Assets/Scripts/GameFailDetector.cs` |
| 联机连接 / 房间管理 | `play to the eye/Assets/Scripts/PhotonTeamManager.cs` |
| 竞速判定 / 结果广播 | `play to the eye/Assets/Scripts/PhotonTurnManager.cs` |
| 球的网络身份（我方模拟 / 对方隐藏） | `play to the eye/Assets/Scripts/BallSync.cs` |
| 顶部计时 HUD（代码生成） | `play to the eye/Assets/Scripts/RaceTimerHUD.cs` |
| Audio Mixer 配置 | `play to the eye/Assets/audios/GameMixer.mixer` |

---

## 🙏 致谢

- [Kenney](https://kenney.nl/) — 免费 2D 美术资源（physics-assets / rune-pack / gooogly-eyes / interface-sounds）
- [Demigiant/DOTween](https://github.com/Demigiant/dotween) — Unity 最常用的补间动画库
- Unity Technologies — 2022.3 LTS 稳定版

---

## 📝 License

MIT License — 仅供学习参考。
