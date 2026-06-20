# TinaContextManager

上下文管理器，纯 C# 类（非 MonoBehaviour），由 `TinaAgent` 内部持有。

## 职责

- 消息列表（`Messages`）管理
- 系统提示词构建（`GetEffectivePrompt()`）
- 所有 `{{PLACEHOLDER}}` 模板渲染（ENVIRONMENT / SCENE_OBJECTS / TIMELINE / KEYWORD_ACTIONS / TOOLS）
- 场景感知管线（OverlapBox + 相机视锥 + 遮挡检测）
- 未来记忆系统的接入点

## 为什么独立

从 `TinaAgent.cs`（556 行）中提取上下文相关逻辑，使其成为独立的可扩展模块。`TinaAgent` 只保留 Agent 核心（循环、条件组、关键词），上下文管理完全委托给此组件。

## 依赖注入

通过 `Initialize()` 接收 `Func<>` 委托，从 `TinaAgent` 读取 Inspector 配置：

```csharp
_ctx.Initialize(
    agentTransform: transform,
    rawPromptProvider: () => promptFile?.text ?? systemPrompt,
    keywordActionsProvider: () => keywordActions,
    toolDefinitionsProvider: () => _toolDefinitions,
    contextEntriesProvider: () => contextEntries,
    contextBuilderProvider: () => contextBuilder?.Invoke(),
    obsBoxProvider: () => observationBox,
    interBoxProvider: () => interactionBox,
    sceneObjLayerProvider: () => sceneObjectLayer,
    obstacleLayerProvider: () => perceptionObstacleLayer,
    requireCameraViewProvider: () => requireInCameraView,
    perceptionCameraProvider: () => perceptionCamera,
    timelineProvider: () => Timeline
);
```

委托模式确保每次调用时读取最新值，而非缓存快照。

## 场景感知管线

```
BuildSceneObjectsBlock()
├── Phase 1: Physics.OverlapBox(observationBox) → detected
├── Phase 2: Camera.WorldToViewportPoint 遍历 → 并集追加
├── Fallback: observationBox 为空 && requireInCameraView=false → 返回全部
├── 排序: 按距离近→远
└── 输出: 每个物件调用 obj.GetContextText(origin)
```

## Prompt 模板结构

```
GetEffectivePrompt()
├── 读取 rawPrompt（Text 或 .md 文件）
├── 填充 {{ENVIRONMENT}}    → GetEnvironmentBlock()
├── 填充 {{SCENE_OBJECTS}}  → BuildSceneObjectsBlock()
├── 填充 {{TIMELINE}}        → timeline.BuildTimelineBlock()
├── 填充 {{KEYWORD_ACTIONS}} → PromptEngine.BuildKeywordActionsBlock()
├── 填充 {{TOOLS}}           → PromptEngine.BuildToolsBlock()
└── PromptEngine.Render() 返回
```

## 扩展点

```csharp
// 未来记忆系统
public void AttachMemorySystem(TinaMemorySystem memory) { _memory = memory; }

// BuildSceneObjectsBlock 将调用
// _memory?.UpdateFromPerception(detected);
// _memory?.BuildMemoryBlock()