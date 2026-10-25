---
name: "unity-scene-layout-generator"
description: "Generates 3-5 differentiated Unity 2D scene layout schemes by only modifying object Transforms (position/rotation/scale) without adding/deleting objects. Invoke when user needs to quickly generate multiple level layouts from an existing scene, or asks for scene rearrangement, level layout variants, or difficulty-adjusted stage designs."
---

# Unity 2D 场景布局生成器

本Skill用于基于现有Unity 2D场景，快速生成多款差异化关卡布局方案，**严格遵守「只改Transform、不增删物体」** 的硬性约束。

---

## 一、硬性约束（MUST READ - 禁止违反）

### 1.1 物体操作约束
- **禁止新增**任何GameObject（禁止Instantiate预制体、禁止新建空物体）
- **禁止删除**任何GameObject
- **禁止替换**资源（禁止改Mesh、Sprite、Material、Prefab引用等）
- **仅允许修改Transform组件的3个属性**：
  - `position`（x, y, z；2D场景通常只改x,y，z保持原值）
  - `rotation`（eulerAngles，2D通常只改z轴旋转）
  - `scale`（x, y, z；2D通常只改x,y，z保持1）

### 1.2 固定物体约束
标记为【固定物体】的对象，其Transform**完全不变**，包括：
- 玩家出生点（Player / PlayerSpawn / StartPoint）
- 场景边界墙体（Boundary / Wall_Left / Wall_Right / Wall_Top / Wall_Bottom / Ground主地面）
- 终点/目标点（Goal / EndPoint / FinishFlag / Exit）
- FailDetector / 死亡检测区
- MainCamera（通常固定，除非用户明确允许）
- 用户输入中明确标记为 `isFixed: true` 的任何物体

### 1.3 碰撞规避约束
- **任意两个物体的AABB包围盒（或碰撞体边界）禁止重叠**，最小间隙 >= 2像素（或0.02 Unity单位）
- 平台类物体下方/上方需留有足够玩家通过空间（至少1.5倍玩家高度）
- 禁止出现：陷阱嵌入平台、敌人卡入墙体、收集物埋入地面

---

## 二、输入信息规范

执行本Skill时，从用户处收集以下三类输入：

### 2.1 输入①：场景物体清单（JSON数组）
```json
[
  {
    "name": "Platform_01",
    "hierarchyPath": "Level1/GameBlocks/Platform_01",
    "category": "platform | enemy | collectible | trap | decoration | fixed",
    "isFixed": false,
    "bounds": { "sizeX": 2.0, "sizeY": 0.5, "sizeZ": 1.0 },
    "currentTransform": {
      "position": { "x": 0, "y": 0, "z": 0 },
      "rotation": { "x": 0, "y": 0, "z": 0 },
      "scale":    { "x": 1, "y": 1, "z": 1 }
    },
    "colliderType": "BoxCollider2D | CircleCollider2D | PolygonCollider2D | None"
  }
]
```
**category枚举**：
- `platform`：平台（玩家可站立/跳跃的方块、长条、斜面）
- `enemy`：敌人（巡逻怪、飞行怪、固定炮台等威胁）
- `collectible`：收集物（金币、星星、宝石、钥匙、道具）
- `trap`：陷阱（尖刺、熔岩、电锯、毒气、凹陷坑）
- `decoration`：装饰（纯视觉，无碰撞：云朵、草、蘑菇、背景树）
- `fixed`：固定物体（归到1.2节的任何一类，isFixed强制为true）

### 2.2 输入②：游戏配置
```json
{
  "gameType": "platformer | puzzle | physics_puzzle | roguelite | top_down_shooter | runner",
  "coreGameplay": "简短描述核心玩法，如：玩家控制弹弓发射方块到终点，途中需要撞击星星收集并避开尖刺",
  "difficulty": "easy | normal | hard",
  "playerSize": { "sizeX": 0.5, "sizeY": 0.8 },
  "playerJumpHeight": 3.0,
  "playerMoveSpeed": 5.0
}
```

### 2.3 输入③：活动范围边界
```json
{
  "boundary": {
    "minX": -10.0, "maxX": 10.0,
    "minY": 0.0,   "maxY": 8.0
  },
  "groundY": 0.5
}
```
说明：所有可移动物体的包围盒中心点必须落在boundary内，且不与边界墙体穿插。

---

## 三、布局设计核心算法

### 3.1 第一步：划分固定参考系
1. 提取所有 `isFixed=true` 的物体，构成「固定锚点集」
2. 计算玩家出生点 `Spawn` 坐标 → 终点 `Goal` 坐标的主路径向量
3. 将活动区域沿主路径方向划分为 **Start段（前25%）→ Mid段（中间50%）→ End段（后25%）**

### 3.2 第二步：平台布局策略（按gameType）

#### Platformer（横版跳跃）：
- **梯度难度原则**：平台高度差从Start段到End段逐步增大
- **跳跃可达校验**：相邻平台水平间距 <= `playerJumpHeight * 0.8`，垂直高度差 <= `playerJumpHeight * 0.6`
- 平台排列模式：
  - 楼梯式（简单）：等距阶梯上升/下降
  - 锯齿式（普通）：左右错开跳跃
  - 浮动群岛式（困难）：分散孤立平台，间隙大
  - 螺旋塔式（困难）：向上盘旋，容错极低

#### Physics_Puzzle（物理谜题，如弹弓/AngryBirds类）：
- 平台构成「障碍矩阵」，阻挡玩家发射物直接到达终点
- 平台可倾斜（rotation.z允许 ±30°）以制造弹射反弹路径
- 收集物放在障碍物后方/上方，需要借助反弹才能拿到
- 陷阱布置在「最直觉的直线路径」上，逼迫玩家绕路

#### Puzzle（解谜）：
- 平台/开关/门形成逻辑链路
- 收集物往往需要按特定顺序触发才能获得

### 3.3 第三步：敌人布置策略
- **Easy**：敌人数量 × 0.6，仅在Mid-End段各放1-2只巡逻怪，巡逻范围小，不堵路口
- **Normal**：敌人数量不变，Start段0，Mid段2-3只巡逻，End段1只守终点附近
- **Hard**：敌人数量 × 1.3，Start段门口即有威胁，Mid段巡逻+飞行混编，End段堵关键路径
- 敌人脚下必须有平台支撑（敌人不得悬空，除非category=飞行怪）
- 相邻敌人视野不重叠（Easy）/ 部分重叠（Normal）/ 完全覆盖（Hard）

### 3.4 第四步：收集物布置策略
- 收集物沿「主路径两侧」分布，形成引导线
- 80%收集物放在「安全可及」位置，20%放在「需要冒险」位置（陷阱上方、敌人头顶、窄平台尽头）
- Easy：收集物聚拢在主路径，跳跃即可拿到
- Normal：50%在路径上，30%绕路，20%冒险
- Hard：仅30%顺路，40%冒险，30%藏在死角/反弹路径

### 3.5 第五步：陷阱布置策略
- **密度系数**：Easy=0.5x, Normal=1.0x, Hard=1.8x
- 陷阱必须布置在「玩家必然经过的判定点」：平台边缘、跳跃落点、狭长通道两端
- Easy：陷阱稀疏，周围留有≥1个安全绕行路线
- Normal：陷阱中等密度，绕行路线存在但需要判断
- Hard：陷阱密集，几乎无安全路，需要精准操作时机通过
- **绝对禁止**：陷阱堵死出生点到终点的**所有**通路（必须至少有一条通路）

### 3.6 第六步：装饰物布置
- 装饰物（decoration）无碰撞，允许放置在任何位置
- 用于遮挡空白、丰富视觉层次
- 放在平台边缘（草/蘑菇）、背景层（云/树）、终点附近（花/旗）
- 装饰物禁止遮挡关键UI/HUD区域

---

## 四、碰撞检测与可行性校验（必须执行）

### 4.1 AABB重叠检测
对每对物体 (A, B) 计算：
```
Ax1 = A.pos.x - A.bounds.sizeX*A.scale.x/2
Ax2 = A.pos.x + A.bounds.sizeX*A.scale.x/2
Ay1 = A.pos.y - A.bounds.sizeY*A.scale.y/2
Ay2 = A.pos.y + A.bounds.sizeY*A.scale.y/2
Bx1, Bx2, By1, By2 = 同理
重叠 = (Ax1 < Bx2 - gap) && (Ax2 > Bx1 + gap) && (Ay1 < By2 - gap) && (Ay2 > By1 + gap)
其中 gap = 0.02 (2像素安全距)
```
若任意一对非装饰物重叠 → **必须重新调整位置直到无重叠**

### 4.2 通关可行性校验（CRITICAL）
生成每个方案后，必须逻辑模拟：
1. 从Spawn出发，以玩家尺寸+跳跃能力，能否通过平台跳跃/移动到达Goal
2. 是否存在至少一条路径：路径上每个跳跃步的间距≤跳跃可达阈值
3. 是否路径上每一步都不会被陷阱100%覆盖（即站在落点不会立即死亡，Hard可留「需要走位躲开」）
4. 若任何校验失败 → 调整平台/陷阱位置，重新校验

### 4.3 极端布局排除项（禁止出现）
- ❌ 出生点悬空或被陷阱/平台卡死
- ❌ 终点周围无落脚点、被四面墙封死
- ❌ 唯一通路中间有不可跳过的缺口（缺口>跳跃可达*1.2）
- ❌ 陷阱覆盖100%的必经平台表面
- ❌ 敌人堵死100%的通路宽度且无绕过可能

---

## 五、输出方案要求

### 5.1 方案数量与差异化
- 一次输出 **3～5套** 布局方案
- 每套方案必须至少有以下维度的差异化：
  - 主路径走向不同（S型 / Z型 / 直线阶梯 / 螺旋上攀 / 分支迷宫）
  - 平台组合模式不同（长条主平台 / 碎小浮岛 / 斜面反弹阵 / 高低错落）
  - 陷阱/敌人/收集物的分布热点不同

### 5.2 难度映射
- 若用户选 `difficulty: easy` → 3套方案：Easy-A, Easy-B, Easy-C（均为简单，策略不同）
- 若用户选 `difficulty: normal` → 方案1(Easy预览), 方案2(Normal核心), 方案3(Hard挑战)
- 若用户选 `difficulty: hard` → 方案1(Normal过渡), 方案2(Hard核心), 方案3(Lunatic噩梦)

---

## 六、输出格式（严格JSON，禁废话）

**必须**按以下结构输出，禁止markdown、禁止前后缀说明文字、禁止闲聊，只返回纯净可解析JSON：

```json
{
  "generatedAt": "2026-08-03T09:22:00Z",
  "inputSummary": {
    "gameType": "platformer",
    "difficulty": "normal",
    "objectCount": 32,
    "fixedCount": 6
  },
  "schemes": [
    {
      "schemeName": "方案A-阶梯引导式",
      "difficultyTag": "easy | normal | hard",
      "designRationale": "一句话布局思路：前半段等距阶梯引导玩家熟悉跳跃，中段左右锯齿切换节奏，末段平直冲刺到终点。陷阱仅在平台边缘单处放置，留有充裕绕行空间。收集物沿阶梯主线分布，顺手可拿。",
      "objects": [
        {
          "name": "Platform_01",
          "hierarchyPath": "Level1/GameBlocks/Platform_01",
          "isFixed": false,
          "newTransform": {
            "position": { "x": -5.0, "y": 1.2, "z": 0 },
            "rotation": { "x": 0, "y": 0, "z": 0 },
            "scale":    { "x": 1.0, "y": 1.0, "z": 1 }
          }
        },
        {
          "name": "Player",
          "hierarchyPath": "Level1/Player",
          "isFixed": true,
          "newTransform": {
            "position": { "x": -8.0, "y": 0.5, "z": 0 },
            "rotation": { "x": 0, "y": 0, "z": 0 },
            "scale":    { "x": 1, "y": 1, "z": 1 }
          }
        }
      ]
    }
  ],
  "validationReport": {
    "collisionCheckPassed": true,
    "solvabilityCheckPassed": true,
    "notes": "所有方案均通过AABB无重叠检测；主路径跳跃可达性逻辑模拟通过，不存在绝对死局。"
  }
}
```

### 6.1 字段说明
| 字段 | 必要性 | 说明 |
|---|---|---|
| `schemes[*].schemeName` | 必填 | 中文方案名，格式：方案X-四字风格描述 |
| `schemes[*].difficultyTag` | 必填 | easy/normal/hard 三选一 |
| `schemes[*].designRationale` | 必填 | 50～200字中文，讲清楚布局梯度、路径形状、陷阱/敌人/收集物的布置策略意图 |
| `schemes[*].objects[*].name` | 必填 | 与输入清单name完全一致，用于匹配物体 |
| `schemes[*].objects[*].hierarchyPath` | 必填 | 与输入一致，用于Unity Scene层级定位 |
| `schemes[*].objects[*].isFixed` | 必填 | 固定物体保持true，其newTransform必须与输入currentTransform完全一致 |
| `schemes[*].objects[*].newTransform` | 必填 | position/rotation/scale完整写出，**所有数值精确到小数点后2位** |
| `validationReport` | 必填 | 碰撞+通关检测的总结报告 |

### 6.2 数值精度要求
- 所有坐标/旋转/缩放统一保留 **2位小数**，如 `x: 3.14`
- 旋转单位：**欧拉角（度）**，不是弧度
- 固定物体的newTransform必须与输入的currentTransform **逐字段完全相同**（不能有浮点差）

---

## 七、执行流程（AI操作步骤）

每次调用本Skill时，严格按以下步骤执行：

1. **收集输入**：向用户索要 2.1物体清单、2.2游戏配置、2.3活动边界（若用户未提供，先询问，不要瞎编）
2. **提取固定物**：将isFixed=true的物体先抄到每个方案的objects数组，坐标原封不动
3. **生成平台骨架**：先铺平台（决定主路径），再过「跳跃可达+通关可行性」两道关
4. **填入陷阱敌人收集物**：按3.3-3.5的难度策略布置，每加一类物体跑一次AABB碰撞检测
5. **装饰物点缀**：最后摆decoration
6. **三轮自检**：①AABB无重叠 ②通关路径存在 ③无4.3极端布局
7. **组装JSON**：按第六章格式输出，3～5套方案，只输出纯JSON，**绝对不要加任何解释性文字、代码块标记、markdown符号**

---

## 八、常见游戏类型布局模板速查

| 游戏类型 | 主路径建议 | 平台占比 | 陷阱占比 | 收集物占比 | 敌人占比 |
|---|---|---|---|---|---|
| Platformer跳跃 | 从左到右 / 从下到上 | 45% | 15% | 25% | 15% |
| Physics Puzzle物理弹弓 | 从左下发射→右上目标 | 35%（障碍） | 20% | 30% | 15%（可破坏） |
| Puzzle解谜 | 多分支汇聚终点 | 40% | 10% | 20% | 10%（守卫） |
| Top-Down俯视角 | 入口→出口迷宫 | 30%（墙体） | 20% | 25% | 25% |
| Runner跑酷 | 单向强制滚动 | 50%（障碍） | 25% | 20% | 5% |

注：占比 = 该category物体数 / 所有可移动物体总数。Easy/Hard模式按3.3-3.5的密度系数修正。

---

## 九、示例调用提示词（供用户参考）

当用户不知道怎么触发本Skill时，可以引导他们按下面的模板提问：

> "请使用unity-scene-layout-generator Skill，基于我的Level1场景生成4套布局：
> ① 物体清单（附JSON），② 游戏类型：横版Platformer，核心玩法：左右移动+跳跃，收集星星并到达终点旗子，目标难度：Normal，③ 活动范围 X∈[-12,12]、Y∈[0,10]，地面Y=0.5。请严格按JSON格式输出。"

---

**本SKILL到此结束。执行时，请严格遵守以上每一条约束，特别是：只改Transform、禁重叠、保通关、输出纯JSON。**
