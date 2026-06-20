# TinaSceneObject

场景物件组件，挂载于任何 GameObject，让物件可被 AI 感知和交互。

## 职责

- 物件身份注册（唯一 ObjectId + displayName + 类型）
- 距离分级描述（越近越详细，吸引 AI 靠近）
- 交互动作定义（AI 通过 `interact_with_object` 调用）
- 运行时属性修改（SetProperty / GetProperty）

## Inspector 配置

| 区域 | 字段 | 说明 |
|------|------|------|
| Identity | Display Name | AI 可见的名称 |
| Identity | Object Type | Door/Chest/Switch/NPC/Item/Decoration/Custom |
| Identity | Object ID | 自动生成（`{SceneName}_{Type}_{序号}`），只读 |
| Identity | Description | 默认描述文本（距离分级描述的兜底） |
| Identity | Properties | 运行时可变键值对 |
| AI Context | Context Text Template | 格式模板，`{name}` `{desc}` `{dir}` `{pos}` 等占位符 |
| Range-based Description | Range Descriptions | 距离分级描述列表 |

## 距离分级描述

```
Range Descriptions:
  maxDistance=10m  description="远处有一张桌子"
  maxDistance=4m   description="桌子上好像放着什么东西"
  maxDistance=1m   description="桌子上有一封信，收件人写着你的名字"
```

Agent 越近，`{desc}` 占位符显示越详细。系统自动选择 `maxDistance` 最大但仍 >= 实际距离的条目。无匹配时使用 `description` 字段。

## 交互

勾选 `Interactable`，添加 Actions：
- `actionName`: "open" / "pull" / "pick_up" 等
- `component` + `methodName`: 绑定的无参/返回 string 方法

AI 调用 `interact_with_object(object_id, action)` 时，通过反射调用对应方法。

## 使用示例

```csharp
var obj = GetComponent<TinaSceneObject>();

// 修改属性
obj.SetProperty("locked", "false");

// 获取距离分级描述
string desc = obj.GetDistanceBasedDescription(playerTransform);

// 执行交互
string result = obj.InvokeAction("open");