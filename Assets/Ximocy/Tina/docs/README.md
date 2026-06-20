# Tina 组件文档

## 核心组件

| 组件 | 文件 | 说明 |
|------|------|------|
| [TinaAgent](TinaAgent.md) | `agent/TinaAgent.cs` | 核心 AI Agent，对话循环、条件组、关键词动作 |
| [TinaContextManager](TinaContextManager.md) | `agent/TinaContextManager.cs` | 消息管理 + 系统提示词 + 场景感知（纯 C# 类） |
| [TinaTimeline](TinaTimeline.md) | `agent/TinaTimeline.cs` | 交互/意图时间线，记录玩家/AI 操作历史 |
| [TinaRandomWakeup](TinaRandomWakeup.md) | `agent/TinaRandomWakeup.cs` | 随机唤醒，让 AI 自主说话 |

## 场景物件系统

| 组件 | 文件 | 说明 |
|------|------|------|
| [TinaSceneObject](TinaSceneObject.md) | `DataTypes/TinaSceneObject.cs` | 场景物件，距离分级描述 + 交互 |
| [TinaSceneRegistry](TinaSceneRegistry.md) | `DataTypes/TinaSceneRegistry.cs` | 全局注册表，单例 |

## 基础设施

| 组件 | 文件 | 说明 |
|------|------|------|
| [TinaLLMGlobal](TinaLLMGlobal.md) | `llm/TinaLLMGlobal.cs` | LLM 连接配置，全局单例 |
| [PromptEngine](PromptEngine.md) | `utils/PromptEngine.cs` | `{{KEY}}` 模板引擎 |
| [ToolInvoker](ToolInvoker.md) | `tools/ToolInvoker.cs` | 工具调用反射执行器 |

## 架构图

```
TinaAgent (Inspector 配置)
├── TinaContextManager (_ctx)
│   ├── Messages (List<LLMMessage>)
│   ├── PromptEngine ({{KEY}} 渲染)
│   │   ├── {{ENVIRONMENT}}    ← contextEntries + contextBuilder
│   │   ├── {{SCENE_OBJECTS}}  ← OverlapBox + 相机视锥
│   │   ├── {{TIMELINE}}        ← TinaTimeline
│   │   ├── {{KEYWORD_ACTIONS}} ← keywordActions
│   │   └── {{TOOLS}}           ← toolEntries + interact_with_object + express_intent
│   └── Scene Perception (OverlapBox + Raycast + Camera)
├── TinaTimeline (同 GameObject)
│   ├── RecordInteraction()  ← ToolInvoker 调用
│   ├── RecordIntent()       ← express_intent 工具
│   └── CheckIntentDeadlines() ← Update() 中非打断提醒
├── TinaRandomWakeup (同 GameObject)
│   └── 随机倒计时 → FireTrigger()
├── ToolInvoker (静态)
│   ├── interact_with_object → TinaSceneRegistry
│   ├── express_intent       → TinaTimeline
│   └── AgentToolEntry       → 反射调用用户方法
└── TinaLLMGlobal (全局单例)
    └── BaseAPI (HTTP 流式客户端)