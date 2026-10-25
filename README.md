# Play to the Eye 🎯

> 一款基于 Unity 2D 的物理弹射益智游戏，拖拽小球发射 → 收集星星 → 闯关通关。
> 独立开发完成，共 5 个场景、9 个 C# 脚本、完整音频系统。

[![Unity](https://img.shields.io/badge/Unity-2022.3.42f1c1-blue.svg?style=for-the-badge&logo=unity)](https://unity.com)
[![C%23](https://img.shields.io/badge/C%23-9B4F96?style=for-the-badge&logo=c-sharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![Platform](https://img.shields.io/badge/Platform-WebGL-9ea6ff.svg?style=for-the-badge)](https://docs.unity3d.com/Manual/webgl.html)
[![Cloudflare](https://img.shields.io/badge/Deploy-Cloudflare%20Pages-orange.svg?style=for-the-badge&logo=cloudflare)](https://pages.cloudflare.com/)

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
| 动画库 | DOTween (Demigiant) | Sequence / Join / SetEase |
| 构建目标 | WebGL | IL2CPP 后端 |
| 部署平台 | Cloudflare Pages | 免费静态托管 |

---

## 🎮 功能清单

| 模块 | 功能 | 对应脚本 |
|------|------|----------|
| 🎯 **核心玩法** | 拖拽弹弓发射小球、轨迹预测线、二次弹射道具 | `SlingShot.cs` / `PowerUpReset.cs` |
| ⭐ **关卡系统** | 5 个关卡场景（MainMenu + Level1-4）、选关面板、通关判定 | `Wintrigger.cs` / Unity Build Settings |
| ⏱️ **失败检测** | 总时限超时、小球静止超时 → GameOver | `GameFailDetector.cs` |
| 🔊 **音频系统** | BGM 循环播放、音效叠加播放、分组混音控制、音量滑块持久化 | `AudioManager.cs` / `BallCollisionAudio.cs` |
| 📱 **UI 面板** | 主菜单 / 选关 / 设置 / 帮助 / 胜利 / 失败 — 6 个面板、自动按钮音效、悬停缩放微交互 | `UI.cs` |
| 🔧 **辅助系统** | 星星自旋转、传送带往返运动 | `Rotatebyitself.cs` / `ConveyorLoop.cs` |

---

## 📂 项目结构

```
play to the eye/
├── Assets/
│   ├── Scenes/                    # 5 个 Unity 场景
│   │   ├── MainMenu.unity         # 主菜单 + 选关
│   │   ├── Level1.unity ~ Level4.unity
│   ├── Scripts/                   # 9 个 C# 脚本
│   │   ├── AudioManager.cs        # 全局音频单例（DontDestroyOnLoad）
│   │   ├── UI.cs                  # UI 面板管理 + 动画 + 按钮自动绑定
│   │   ├── SlingShot.cs           # 弹弓拖拽 + 轨迹预测 + 发射
│   │   ├── PowerUpReset.cs        # 星星拾取 Trigger → 播放音效 → 二次弹射
│   │   ├── Wintrigger.cs          # 胜利 Trigger 检测
│   │   ├── GameFailDetector.cs    # 超时 + 静止判定
│   │   ├── BallCollisionAudio.cs  # 小球碰撞 → 播放落地音效
│   │   ├── ConveyorLoop.cs        # 传送带往返运动
│   │   └── Rotatebyitself.cs      # 自旋转通用组件
│   ├── audios/                    # BGM + 6 个 SFX + AudioMixer
│   ├── Prefabs/                   # Player / Slingshot 预制体
│   └── kenney_*/                  # Kenney 免费 2D 资源包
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
| Audio Mixer 配置 | `play to the eye/Assets/audios/GameMixer.mixer` |

---

## 🙏 致谢

- [Kenney](https://kenney.nl/) — 免费 2D 美术资源（physics-assets / rune-pack / gooogly-eyes / interface-sounds）
- [Demigiant/DOTween](https://github.com/Demigiant/dotween) — Unity 最常用的补间动画库
- Unity Technologies — 2022.3 LTS 稳定版

---

## 📝 License

MIT License — 仅供学习参考。
