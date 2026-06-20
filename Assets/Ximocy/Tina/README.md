# Tina — Unity 游戏 AI Agent 框架

## 简介

Tina 让你在 3 分钟内为任何 GameObject 添加 AI 决策能力。

无需编写网络请求、对话管理、工具注册等底层代码——只需挂一个 `TinaAgent` 组件，拖入你的脚本，选择方法即可。

支持任意 OpenAI 兼容 API（OpenAI / Ollama / vLLM / DeepSeek / 本地部署）。

---

## 文件结构

```
Assets/Ximocy/Tina/
├── DataTypes/                      # 数据类型
│   ├── AgentContextEntry.cs        环境信息注入条目（Once / Turn）
│   ├── Enums.cs                    枚举（UpdateMode, TriggerMode, KeywordMatchMode 等）
│   ├── KeywordActionEntry.cs       关键词动作条目（含 Show / Hide 显示模式）
│   ├── LLMConfig.cs                配置文件结构
│   ├── LLMMessage.cs               对话消息
│   ├── StreamChunk.cs              流式数据块
│   ├── ToolCall.cs                 工具调用结构
│   ├── ToolDefinition.cs           工具定义
│   └── Trigger.cs                  触发器条件 & 条件组（AgentConditionGroup）
│
├── llm/                             LLM 通信层
│   ├── BaseAPI.cs                  流式 HTTP 客户端（纯 C#，UnityWebRequest + SSE）
│   └── TinaLLMGlobal.cs            全局配置单例（跨场景保留）
│
├── agent/                           Agent 层
│   ├── TinaAgent.cs                主组件（对话循环 / 触发器 / 关键词动作 / 流式处理）
│   └── AgentToolEntry.cs           行为条目
│
├── tools/                           工具层
│   └── ToolInvoker.cs              反射调用执行器
│
├── utils/                           工具类
│   ├── PromptEngine.cs             Jinja2 模板引擎（{{ENVIRONMENT}} 占位符）
│   ├── StreamingDownloadHandler.cs SSE 流式数据下载处理器
│   ├── TinaJson.cs                 JSON 序列化 / 解析
│   └── TinaLogger.cs               统一日志输出
│
└── Editor/                          编辑器
    └── TinaAgentEditor.cs           自定义 Inspector
```

---

## 快速开始

### 第一步：配置 LLM 连接

在 `Assets/StreamingAssets/llm_config.json` 中配置：

```json
{
  "api_key": "sk-xxx",
  "base_url": "http://localhost:8000/v1/chat/completions",
  "model": "gpt-4",
  "temperature": 1.0,
  "max_input": 8000
}
```

> **说明**：也支持在 Inspector 中直接修改 `TinaLLMGlobal` 组件的参数，配置文件为非必选项。

运行后，场景中会自动创建一个名为 `TinaLLMGlobal` 的 GameObject（跨场景保留），所有 Agent 共享同一个 LLM 连接。

### 第二步：写一个 AI 角色脚本

```csharp
using Ximocy.Tina;
using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    public float health = 100;
    public string enemyState = "巡逻中";

    /// <summary>
    /// 环境信息注入：告诉 LLM 当前游戏状态
    /// 返回 string，无参数
    /// </summary>
    public string GetEnvironmentInfo()
    {
        return $"血量: {health}, 状态: {enemyState}, 位置: {transform.position}";
    }

    /// <summary>
    /// 行为：移动到指定位置
    /// TinaAgent 会自动反射参数名和类型
    /// </summary>
    public string MoveTo(float x, float z)
    {
        transform.position = new Vector3(x, 0, z);
        return $"已移动到 ({x}, {z})";
    }

    /// <summary>
    /// 行为：攻击目标
    /// </summary>
    public string Attack(string targetName)
    {
        var target = GameObject.Find(targetName);
        if (target != null)
            return $"成功攻击 {targetName}";
        return $"未找到目标 {targetName}";
    }

    /// <summary>
    /// 触发器条件：检测玩家是否在攻击范围内
    /// 返回 (bool, string) 元组
    /// </summary>
    public (bool, string) IsPlayerNear()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null) return (false, "");
        float dist = Vector3.Distance(transform.position, player.transform.position);
        return (dist < 10f, $"距离玩家 {dist:F1}m");
    }

    /// <summary>
    /// 触发器条件：检查血量是否足够
    /// </summary>
    public bool CanFight()
    {
        return health > 30;
    }

    /// <summary>
    /// 流式输出回调：实时显示 AI 思考内容
    /// 方法签名必须为 void OnTinaStreamChunk(StreamChunk)
    /// 放在 Agent 所在 GameObject 或其父/子节点上即可自动生效
    /// </summary>
    public TMPro.TMP_Text dialogText;

    public void OnTinaStreamChunk(StreamChunk chunk)
    {
        if (!string.IsNullOrEmpty(chunk.content))
            dialogText.text += chunk.content;
    }
}
```

### 第三步：挂 TinaAgent 组件

1. 在 Hierarchy 中选中 Enemy 的 GameObject
2. `Add Component → Tina → TinaAgent`
3. 在 Inspector 中配置：

#### System Prompt
```
你是一个敌方AI守卫。你的任务是巡逻并攻击入侵者。
根据环境信息和可用行为做出决策。
```

#### 环境信息注入
- 拖 `EnemyAI` 到"组件"字段
- 方法选择 `GetEnvironmentInfo`
- 更新模式可选 **Once**（仅首次）或 **Turn**（每次对话回合）

#### 行为 (Action)
- 点击 `+ 添加行为`，拖 `EnemyAI`，选择 `MoveTo`
- 填写描述：`移动到指定坐标`
- 同上添加 `Attack`，描述：`攻击指定目标`

#### 条件组 (Condition Groups)
- 点击 `+ 添加条件组`，命名为 "战斗模式"
- 模式选择 `AND`，优先级选择 `Interrupt`
- 添加条件，拖 `EnemyAI`，选择 `IsPlayerNear`
- 添加条件，拖 `EnemyAI`，选择 `CanFight`

#### 运行控制
- 更新模式选择 `Timer`，间隔设为 `2` 秒

### 第四步：运行

点击 Play。Agent 每 2 秒检查一次条件组——如果玩家在 10m 内且血量 > 30，触发战斗模式。

LLM 根据 System Prompt 和环境信息，决定调用 `MoveTo` 或 `Attack` 行为。TinaAgent 自动反射调用对应方法，将结果返回 LLM，继续对话循环。

---

## 三种触发方式

Tina 支持三种触发 Agent 运行的机制：

### 1. 条件组 (Condition Groups) — 轮询触发

在 `Condition Groups` 列表中配置。每个 Update/FixedUpdate/Timer 帧自动评估所有条件组。

- **模式 (Mode)**：`AND`（所有条件都要满足）/ `OR`（任一满足即可）
- **优先级 (Priority)**：
  - `Interrupt`：打断当前 Agent 执行，立即触发
  - `Queue`：存入队列，Agent 空闲时自动消费
- 每次最多触发一个条件组（按列表顺序）

### 2. FireTrigger — 事件驱动触发

代码中直接调用，适合特定游戏事件（玩家死亡、进入区域、触发剧情等）：

```csharp
var agent = GetComponent<TinaAgent>();

// 触发战斗事件
agent.FireTrigger("OnPlayerDetected", "玩家进入视野！");

// 触发对话事件
agent.FireTrigger("OnTalk", "你好，旅行者！");
```

FireTrigger 以 `Interrupt` 优先级运行，会打断当前正在执行的 Agent 循环。

### 3. 关键词动作 (Keyword Actions) — AI 回复匹配

当 AI 的回复中包含指定关键词时，自动触发绑定的方法：

- **匹配模式**：
  - `Exact`：回复完全等于关键词时触发
  - `Contains`：回复包含关键词时触发
- **显示模式 (Display Mode)**：
  - `Show`：关键词正常显示给玩家
  - `Hide`：关键词从 UI 中过滤掉，玩家看不到，但 LLM 上下文保留完整原文
- 一个关键词可绑定多个方法

典型用途：AI 回复中包含 `[攻击]` 时触发攻击动画，包含 `[后退]` 时触发后退行为——如果设为 `Hide` 模式，`[攻击]` 字样不会出现在对话框里。

---

## Prompt 模板系统

Tina 内置 Jinja2 风格模板引擎 `PromptEngine`，支持在 System Prompt 中使用 `{{KEY}}` 占位符。

### 内置占位符

| 占位符 | 说明 | 自动填充内容 |
|--------|------|-------------|
| `{{ENVIRONMENT}}` | 环境信息 | 所有 Context Entry 的评估结果（多行文本） |
| `{{KEYWORD_ACTIONS}}` | 关键词动作描述 | 自动生成 AI 可读的关键词语法说明 |
| `{{TOOLS}}` | 工具列表 | 所有可用工具的 XML 描述块 |

### 自定义占位符

```csharp
var agent = GetComponent<TinaAgent>();

// 注册自定义占位符
agent.RegisterPlaceholder("PLAYER_NAME", "Rossi");
agent.RegisterPlaceholder("CURRENT_TIME", DateTime.Now.ToString("HH:mm"));
```

### 模板示例（.md 文件）

```markdown
你是一个游戏 NPC，名字叫 {{CHARACTER_NAME}}。

# 当前环境
{{ENVIRONMENT}}

# 可用工具
{{TOOLS}}

# 关键词触发
{{KEYWORD_ACTIONS}}
```

### Prompt 来源

- **Text**：直接在 Inspector 中填写
- **File**：引用 `.md` 或 `.txt` 文件（`PromptSource.File`）

---

## Inspector 面板说明

### LLM 配置
- **TinaLLMGlobal**：手动拖入已有的全局配置对象（可选），否则自动创建

### System Prompt
- **Prompt Source**：`Text`（直接填写）或 `File`（引用文件）
- 支持 `{{ENVIRONMENT}}` / `{{KEYWORD_ACTIONS}}` / `{{TOOLS}}` 等模板占位符

### 环境信息注入 (Context Entries)
- 拖入组件，选择返回 `string` 的方法
- **更新模式**：
  - `Once`：仅首次注入（适合静态信息如角色设定）
  - `Turn`：每次对话回合都更新（适合动态信息如血量、位置）
- `ResetOnce()` 在每次 `Run()` 开始时调用，确保 Once 条目在下次运行时重新注入

### 流式输出处理器 (Stream Chunk Handlers)
- 拖入组件，选择 `void XXX(StreamChunk)` 方法
- **自动扫描**：无需配置，在 Agent 所在 GameObject 的父级或子级上定义 `OnTinaStreamChunk(StreamChunk)` 方法即可自动生效
- 两种方式可同时使用，互不干扰

### 行为 / 工具 (Actions / Tools)
- 每个行为 = 组件 + 方法 + 描述
- 方法参数自动反射：参数名 = JSON key，类型自动映射成 JSON Schema
- 命名空间自动生成：`{组件类名}_{方法名}`
- 可见性支持 `public` 和 `private`（通过反射调用）

### 条件组 (Condition Groups)
- 轮询触发机制，每帧评估所有条件
- 条件方法签名支持：
  - `bool MethodName()` — 纯布尔
  - `(bool, string) MethodName()` — 布尔 + 上下文信息
- 触发时所有条件结果组装为用户消息注入对话：
  ```
  [条件组: 战斗模式]
    ✅ 接近玩家 - 距离 3.2m
    ❌ 血量充足 - 血量 20
  ```

### 关键词动作 (Keyword Actions)
- AI 回复包含指定关键词时触发方法
- 支持 `Exact` / `Contains` 两种匹配模式
- 支持 `Show` / `Hide` 两种显示模式
- Hide 模式跨 chunk 工作：即使关键词被 SSE 分块切割也能正确过滤

### 运行控制

| 模式 | 说明 |
|---|---|
| Update | 每帧检查条件组 |
| FixedUpdate | 物理帧检查 |
| Timer | 每 N 秒检查一次（推荐） |
| Manual | 代码手动调用 `agent.Run()` |

- **最大循环次数**：0 = 一直执行直到无工具调用。设置数值可防止无限循环。
- **Temperature** / **Max Tokens**：直接映射到 LLM 参数

---

## 代码中使用

### 通过 TinaAgent 使用

```csharp
using Ximocy.Tina;

var agent = GetComponent<TinaAgent>();

// 事件监听
agent.OnResponse += response => Debug.Log($"Agent 回复: {response}");
agent.OnToolExecuted += (calls, results) => {
    foreach (var kv in results)
        Debug.Log($"{kv.Key}: {kv.Value}");
};
agent.OnError += err => Debug.LogError(err);

// 手动触发
agent.Run();
agent.RunWithInput("发现敌人！");

// 事件驱动触发（打断当前执行）
agent.FireTrigger("OnPlayerDeath", "玩家死亡！");

// 自定义模板占位符
agent.RegisterPlaceholder("CHARACTER_NAME", "Rossi");

// 重置对话
agent.ResetConversation();
```

### 直接使用 BaseAPI（不通过 Agent）

```csharp
var api = new BaseAPI("sk-xxx", "https://api.openai.com/v1/chat/completions", "gpt-4");
var messages = new List<LLMMessage> { new LLMMessage("user", "你好") };

StartCoroutine(api.StreamPredict(
    messages,
    onChunk: chunk => Debug.Log(chunk.content),      // 逐字输出
    onComplete: final => Debug.Log("完成"),           // 最终回调
    onError: err => Debug.LogError(err),
    temperature: 0.7f,
    maxTokens: 1024
));
```

### 流式 UI 显示

两种方式可同时使用：

**方式一：Inspector 配置**
在"流式输出处理器"中拖入 UI 脚本，选择 `void ShowText(StreamChunk)` 方法。

**方式二：自动扫描（推荐）**
在 Agent 所在 GameObject 的**父级或子级**上挂任意脚本，定义 `OnTinaStreamChunk` 方法即可自动生效，无需手动拖入：

```csharp
public class ChatBubble : MonoBehaviour
{
    public TMPro.TMP_Text bubbleText;
    private bool _pendingClear = true;

    void OnTinaStreamChunk(StreamChunk chunk)
    {
        if (bubbleText == null) return;

        if (_pendingClear)
        {
            bubbleText.text = "";
            _pendingClear = false;
        }

        if (!string.IsNullOrEmpty(chunk.content))
            bubbleText.text += chunk.content;
    }
}
```

> **注意**：方法需定义在与 Agent 相同的 GameObject 上，或其父 / 子 GameObject 上。兄弟节点（同一父级下的其他节点）也能通过父节点扫描覆盖到。

---

## 条件方法签名

支持两种返回类型：

```csharp
// 纯 bool
public bool IsAlive() { return health > 0; }

// (bool, string) 元组——携带上下文信息
public (bool, string) IsPlayerNear()
{
    float d = Vector3.Distance(transform.position, player.position);
    return (d < 10f, $"距离玩家 {d:F1}m");
}
```

触发时，所有条件的结果会组装为一条 user 消息注入对话：
```
[条件组: 战斗模式]
  ✅ 接近玩家 - 距离 3.2m
  ✅ 血量充足 - 血量 80
```

---

## 日志系统

Tina 提供统一日志接口 `TinaLogger`，通过 Unity 的 `Debug.Log` 系列输出，便于在 Console 中过滤：

```csharp
TinaLogger.Info("Agent 运行完成");
TinaLogger.Warn("环境注入失败: 组件未找到");
TinaLogger.Error($"LLM 请求失败: {err}");
```

所有 Tina 内部日志均通过此接口输出，方便调试。

---

## 场景物件系统 (TinaSceneObject)

`TinaSceneObject` 让没有脚本的场景物件也能被 AI 感知和交互。

### 概念

挂在任何 GameObject 上，填写物件的名称、类型、描述，AI 就能在上下文中看到它。如果配置了交互动作，AI 还能直接操作（开门、打开宝箱、拉动拉杆等）。

### 两种检测范围

| 范围 | 用途 | 可视化 |
|------|------|--------|
| **Observation（观察）** | 物件进入 AI 上下文的触发范围 | 蓝色半透明球 / Collider 线框 |
| **Interaction（交互）** | AI 可以执行交互动作的距离 | 黄色线框球（仅选中时可见） |

观察范围支持三种检测方式组合：
- **Sphere**：球形半径（Gizmo 蓝色）
- **Collider**：拖入 BoxCollider/SphereCollider 定义不规则区域（运行时自动禁用）
- **Sphere + Collider**：两者都要满足 / 任一满足
- 可选 **相机视锥体检测**（物件需在屏幕内才可见）

### Inspector 使用

1. 选中场景中的 GameObject（门、宝箱、开关等）
2. `Add Component → Tina → TinaSceneObject`
3. 填写：
   - **Display Name**：`生锈的铁门`
   - **Object Type**：`Door`（预设类型自动生成默认描述）
   - **Description**：`一扇半开的橡木门，门缝透出暖黄色的光`
   - **Properties**：运行时可变属性，如 `locked: true`, `hp: 100`
   - **Context Text Template**：`{name} | {desc} | 位置: {pos}`（支持 `{id}`, `{name}`, `{desc}`, `{type}`, `{pos}`, `{props}` 占位符）
4. 如果要支持 AI 交互：
   - 勾选 **Interactable**
   - 设置 **Interaction Range**（如 `3` 米）
   - 添加 **Actions**：`open → DoorController.Open()`

### 类型预设

| 类型 | 典型交互动作 | Gizmo 颜色 |
|------|------------|-----------|
| Door | open, close, break | 🟠 橙色 |
| Chest | open, loot | 🟡 黄色 |
| Switch | pull, press | 🔵 蓝紫 |
| NPC | talk, trade | 🟢 绿色 |
| Item | pick_up, use | 🔷 青色 |
| Decoration | — | ⚪ 灰色 |
| Custom | 自由定义 | 🟣 紫色 |

### 上下文注入

在 AI 上下文中自动显示观察范围内的所有物件：

```
[场景物件]
  MainScene_Door_01: 生锈的铁门 | 一扇半开的橡木门 | 位置: (12.0, 0.0, 5.0) | 可: open, break
  MainScene_Chest_01: 古老宝箱 | 布满灰尘 | 位置: (15.0, 0.0, 3.0) | 可: open
```

> 物件按类型自动排序：Door > Chest > Switch > NPC > Item > Decoration > Custom

### AI 交互流程

```
AI: "我要打开宝箱"
  ↓
调用 interact_with_object(object_id="MainScene_Chest_01", action="open")
  ↓
1. 查找物件 → 检查是否可交互
2. 检查距离 → interactionRange 内？
3. 反射调用 ChestController.Open()
4. 返回结果 → "成功打开古老宝箱"
```

### 编辑器工具

- **Object ID 自动生成**：`{SceneName}_{Type}_{序号}`，如 `MainScene_Door_01`
- **注册表浏览窗口**：`Window > Tina > Scene Object Registry`，支持搜索、按类型过滤、双击跳转
- **Gizmo 可视化**：蓝球 = 观察范围，黄球 = 交互范围

### 运行时 API

```csharp
var obj = GetComponent<TinaSceneObject>();

// 修改属性（游戏进程动态调整）
obj.SetProperty("locked", "false");
obj.SetProperty("hp", "50");

// 修改上下文模板（动态调整 AI 可见信息）
obj.contextTextate = "{name} | {desc} | {props}";

// 执行交互
obj.InvokeAction("open");

// 范围检测
bool canSee = obj.IsInObservationRange(playerTransform, Camera.main);
bool canTouch = obj.IsInInteractionRange(playerTransform);
```

---

## 依赖

- **无外部依赖**：全部基于 Unity 内置 `UnityWebRequest` + 手写 JSON 解析
- **Unity 版本**：2021.3+（需 TMP 和 UnityWebRequest 模块）
- **LLM 服务**：任意 OpenAI 兼容 Chat Completions API

---

## 常见问题

**Q: 可以不用 Python Tina 吗？**
可以。BaseAPI 只发标准 OpenAI 格式 HTTP 请求，直接连接 OpenAI / Ollama / vLLM / DeepSeek 等。

**Q: 多个 Agent 会互相干扰吗？**
不会。对话历史、System Prompt、行为、触发器都是各自独立的。只有底层 HTTP 连接共享。

**Q: 行为方法能传复杂参数吗？**
参数支持 `string`, `int`, `float`, `bool`, `Vector2`, `Vector3`。LLM 返回的 JSON 会自动解析并类型转换。

**Q: 条件组什么时候触发？**
取决于运行模式。Timer 模式下每 N 秒检查一次，检查时如果 Agent 正在运行：
- Interrupt → 打断并触发
- Queue → 等待当前执行完毕后自动消费

**Q: Hide 模式的关键词是怎么过滤的？**
Hide 关键词通过流式缓冲区处理：每个 SSE chunk 到达时，先检查是否包含 Hide 关键词，匹配则从显示文本中移除。如果关键词被 chunk 边界切割，未匹配部分暂存到缓冲区，与下一个 chunk 拼接后继续匹配。最终 AI 上下文保留完整原文，但 UI 上玩家看不到关键词。

**Q: 流式处理器扫描不到我的 OnTinaStreamChunk 方法？**
确保方法所在脚本挂载在 Agent 的父节点或子节点上。TinaAgent 在 `Awake()` 时扫描 `GetComponentsInChildren<MonoBehaviour>()` + `GetComponentsInParent<MonoBehaviour>()`，覆盖了父子两个方向。兄弟节点通过父节点扫描可间接覆盖。方法本身可以是 `public` 或 `private`。

**Q: FireTrigger 和条件组的区别是什么？**
- **条件组**：轮询机制，每帧自动评估，适合持续检测类需求（如"玩家在范围内 → 进入战斗"）
- **FireTrigger**：事件驱动，代码手动调用，适合一次性事件（如"玩家死亡 → 触发剧情对话"）

**Q: Prompt 文件支持哪些格式？**
支持 `.md`、`.txt` 等纯文本格式。文件内容支持 `{{KEY}}` 模板占位符，运行时自动渲染。