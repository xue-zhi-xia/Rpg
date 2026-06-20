# TinaLLMGlobal

LLM 全局配置单例，跨场景保留（DontDestroyOnLoad）。

## 职责

- 持有全局 `BaseAPI` 实例（HTTP 流式客户端）
- 配置文件加载（`Assets/StreamingAssets/llm_config.json`）
- 所有 `TinaAgent` 共享同一连接

## Inspector 配置

| 字段 | 说明 |
|------|------|
| API Key | LLM 服务 API Key |
| Base URL | Chat Completions 端点 URL |
| Model | 模型名称（如 deepseek-chat, gpt-4） |
| Config File | 配置文件路径（非必选） |

## 使用

场景中会自动创建名为 `TinaLLMGlobal` 的 GameObject。也可手动创建并拖入 `TinaAgent.externalGlobal`。

```csharp
var global = TinaLLMGlobal.Instance;
Debug.Log($"Model: {global.API.Model}");
Debug.Log($"BaseURL: {global.API.BaseUrl}");
```

## 配置文件格式

`Assets/StreamingAssets/llm_config.json`：

```json
{
  "api_key": "sk-xxx",
  "base_url": "https://api.deepseek.com/v1/chat/completions",
  "model": "deepseek-chat",
  "temperature": 1.0,
  "max_input": 8000
}