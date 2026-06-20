# PromptEngine

Jinja2 风格模板引擎，使用 `{{KEY}}` 语法。

## 职责

- 模板渲染：扫描模板文本，替换所有 `{{KEY}}` 占位符
- 内置占位符注册（ENVIRONMENT / SCENE_OBJECTS / TIMELINE / KEYWORD_ACTIONS / TOOLS）
- 生成 AI 可读的工具描述块（`BuildToolsBlock`）和关键词动作块（`BuildKeywordActionsBlock`）

## 占位符

| 占位符 | 填充来源 | 说明 |
|--------|---------|------|
| `{{ENVIRONMENT}}` | TinaContextManager | 环境信息注入结果 |
| `{{SCENE_OBJECTS}}` | TinaContextManager | 场景感知物件列表 |
| `{{TIMELINE}}` | TinaTimeline | 交互/意图时间线 |
| `{{KEYWORD_ACTIONS}}` | TinaAgent | 关键词动作描述 |
| `{{TOOLS}}` | TinaAgent | 工具列表 XML |

## 使用

```csharp
var engine = new PromptEngine();

// 注册自定义占位符
engine.RegisterPlaceholder("PLAYER_NAME", "Rossi");
engine.RegisterPlaceholder("CURRENT_TIME", DateTime.Now.ToString("HH:mm"));

// 渲染
string result = engine.Render("<role>你是 {{PLAYER_NAME}}</role>");
// → "<role>你是 Rossi</role>"