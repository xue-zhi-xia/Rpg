# TinaAgent

核心 AI Agent 组件，挂载于任何 GameObject 即可赋予 AI 决策能力。

## 职责

- LLM 连接管理（通过 TinaLLMGlobal）
- 对话循环（StreamPredict → tool calls → 迭代）
- 条件组轮询评估（AND/OR 模式，Interrupt/Queue 优先级）
- 关键词动作匹配（Contains/Exact，Show/Hide 显示）
- 流式输出分发（Inspector 配置 + 反射自动扫描 OnTinaStreamChunk）
- Gizmo 可视化（ObservationBox / InteractionBox 半透明线框盒）

## 代码委托

上下文管理逻辑已委托给 `TinaContextManager`：
- `Messages` 消息列表 → `_ctx.Messages`
- `ResetConversation()` / `UpdateSystemMessage()` → `_ctx`
- `GetEffectivePrompt()` / `BuildSceneObjectsBlock()` → `_ctx`

公共 API 不变，外部调用方无需修改。

## Inspector 配置

| 区域 | 说明 |
|------|------|
| LLM 配置 | 手动指定 TinaLLMGlobal 或自动创建 |
| System Prompt | Text 直接填写 / File 引用 .md 文件，支持 `{{ENVIRONMENT}}` `{{SCENE_OBJECTS}}` `{{TIMELINE}}` `{{KEYWORD_ACTIONS}}` `{{TOOLS}}` 占位符 |
| 环境信息注入 | 反射调用返回 string 的方法（Once / Turn 更新模式） |
| 流式输出处理器 | 反射调用 `void XXX(StreamChunk)` 方法 |
| 行为 (Action) | 工具注册，LLM 可调用，支持参数反射 |
| 条件组 | 轮询触发，支持 bool / (bool, string) 返回值 |
| 关键词动作 | AI 回复匹配关键词时触发方法 |
| Scene Perception | ObservationBox / InteractionBox / Layer / 相机视锥 |
| 运行控制 | Update / FixedUpdate / Timer / Manual |

## 使用示例

```csharp
var agent = GetComponent<TinaAgent>();

// 手动触发
agent.Run();
agent.RunWithInput("你好！");
agent.FireTrigger("enemy_detected", "敌人出现！");

// 事件监听
agent.OnResponse += response => Debug.Log(response);
agent.OnToolExecuted += (calls, results) => { ... };
agent.OnError += err => Debug.LogError(err);

// 自定义占位符
agent.RegisterPlaceholder("PLAYER_NAME", "Rossi");