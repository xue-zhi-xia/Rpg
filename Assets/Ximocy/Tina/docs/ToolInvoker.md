# ToolInvoker

工具执行器，静态类。根据 LLM 返回的 ToolCall 列表，反射调用对应方法。

## 职责

- 接收 `List<ToolCall>` + `List<AgentToolEntry>` + 可选 `TinaAgent`
- 逐个执行工具：先匹配内置系统工具，再匹配用户注册的 AgentToolEntry
- 返回 `Dictionary<toolCallId, resultString>`

## 内置系统工具

| 工具名 | 处理方式 |
|--------|---------|
| `interact_with_object` | TinaSceneRegistry.ExecuteInteract()，成功后自动记录 TinaTimeline |
| `express_intent` | TinaTimeline.RecordIntent() |

## 用户注册工具

在 Inspector 中配置的 AgentToolEntry，通过反射调用：
- 支持 `string Method()` 无参
- 支持 `string Method(float x, string name, ...)` 多参数
- JSON 参数通过 Newtonsoft.Json.Linq 解析，类型自动转换

## 使用

```csharp
// 通常由 TinaAgent.HandleToolCalls() 间接调用
var results = ToolInvoker.Invoke(toolCalls, toolEntries, agent);

// 也可以直接调用
var results = ToolInvoker.Invoke(myToolCalls, myToolEntries);