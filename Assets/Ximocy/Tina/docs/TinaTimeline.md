# TinaTimeline

交互/意图时间线组件，挂在与 `TinaAgent` 同 GameObject 上。

## 职责

- 记录玩家/AI 与场景物件的交互历史（按 objectId 聚合，每物件一条最新记录）
- 记录 AI 通过 `express_intent` 工具表达的意图
- 意图超时后非打断提醒（仅在 Agent 空闲时触发 FireTrigger）

## Inspector 配置

| 字段 | 默认值 | 说明 |
|------|--------|------|
| Max Entries | 50 | 最多保留的交互记录数 |
| Retention Time | 600s | 超时自动清理 |
| Intent Reminder Event Name | intent_reminder | FireTrigger 的事件名 |
| Verbose Log | false | 调试日志 |

## 数据模型

```
InteractionRecord (per objectId):
  objectId, displayName
  lastInteractTime      — 最后交互时间
  interactCount         — 累计交互次数
  lastInteractSource    — "AI" / "玩家"
  lastInteractSummary   — 交互摘要
  intent                — 当前意图数据（可空）

IntentData:
  description            — "想去看看"
  createdAt              — 创建时间
  deadlineTime           — 超时时间
  reminderFired          — 是否已提醒
```

## 工作流程

### 交互记录

```csharp
// AI 调用 interact_with_object 成功后自动记录
timeline.RecordInteraction(objectId, displayName, "AI", "打开了宝箱");

// 玩家脚本操作物件时手动记录
timeline.RecordInteraction(objectId, displayName, "玩家", "拉开了拉杆");
```

同一 objectId 多次调用会更新（不追加），保留最新状态。

### 意图追踪

```csharp
// AI 调用 express_intent 后自动记录
timeline.RecordIntent(objectId, displayName, "想去看看", urgencySeconds: 180);

// Timeline.Update() 每帧检查：
// 1. deadline 到了？
// 2. Agent 空闲？
// 3. 意图已完成？（物件被交互 或 在感知范围内）
// → 未完成 → FireTrigger("intent_reminder", "...")
```

意图完成条件：
- 该物件在设下意图后被交互过 → 自动标记完成
- 该物件当前在感知范围内 → 视为完成

## Prompt 输出

注入 system prompt 的格式：

```
<timeline>
  Chair_01: 2分钟前AI交互过（共1次） | 5分钟前说想去看看（还没去）
  Switch_01: 10分钟前玩家拉开了拉杆（共1次）
</timeline>
```

## 使用示例

```csharp
var timeline = GetComponent<TinaTimeline>();

// 手动记录玩家交互
timeline.RecordInteraction("Door_01", "生锈的铁门", "玩家", "推开了门");

// 查看记录
var record = timeline.GetRecord("Door_01");
Debug.Log($"最后交互: {record.lastInteractSource}, 次数: {record.interactCount}");