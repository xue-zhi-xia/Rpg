# TinaRandomWakeup

随机唤醒组件，挂在与 `TinaAgent` 同 GameObject 上。

## 职责

在设定时间范围内随机倒计时，到时自动调用 `TinaAgent.FireTrigger()` 触发对话。适合让 AI 自主说话（如 NPC 闲聊、环境评论）。

## Inspector 配置

| 字段 | 默认值 | 说明 |
|------|--------|------|
| Min Interval | 20 | 最小间隔（秒） |
| Max Interval | 40 | 最大间隔（秒） |
| Trigger Name | random_wakeup | FireTrigger 事件名 |
| Trigger Message | (空) | 消息内容，`{time}` 替换为当前时间 |
| Trigger On Start | false | 是否启动时立即触发一次 |
| Auto Wakeup | true | 是否激活自动唤醒 |
| Verbose Log | false | 调试日志 |

## 使用示例

```csharp
var wakeup = GetComponent<TinaRandomWakeup>();

// 手动唤醒
wakeup.WakeNow();

// 重置倒计时
wakeup.ResetTimer();

// 暂停/恢复
wakeup.autoWakeup = false;  // 暂停
wakeup.autoWakeup = true;   // 恢复
```

## 与 TinaTimeline 的区别

| | TinaRandomWakeup | TinaTimeline |
|---|---|---|
| 触发条件 | 随机间隔 | AI 意图超时 |
| 目的 | 闲聊、环境评论 | 提醒 AI 未完成的目标 |
| 可预测性 | 随机 | 确定性（deadline 到达） |