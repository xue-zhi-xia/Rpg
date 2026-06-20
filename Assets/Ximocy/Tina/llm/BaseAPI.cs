using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Ximocy.Tina
{
    /// <summary>
    /// Tina LLM 客户端（纯 C# 类）。
    /// 对应 Python tina.llm.base_api.BaseAPI + stream_generator_parser。
    /// 
    /// 只支持流式调用，内置工具参数增量聚合。
    /// </summary>
    public class BaseAPI
    {
        #region Fields

        public string ApiKey { get; private set; }
        public string BaseUrl { get; private set; }
        public string Model { get; private set; }
        public float DefaultTemperature { get; set; } = 1.0f;
        public int MaxInput { get; set; } = 8000;
        public int Timeout { get; set; } = 180;

        public int TotalTokens { get; private set; } = 0;

        // 缓存请求头，对应 Python 的 aclient（连接复用优化）
        private Dictionary<string, string> _cachedHeaders;

        #endregion

        #region Constructor

        /// <summary>
        /// 创建 BaseAPI 实例。
        /// </summary>
        public BaseAPI(
            string apiKey,
            string baseUrl,
            string model,
            float temperature = 1.0f,
            int maxInput = 8000,
            int timeout = 180)
        {
            if (string.IsNullOrEmpty(apiKey))
                throw new ArgumentNullException(nameof(apiKey));
            if (string.IsNullOrEmpty(baseUrl))
                throw new ArgumentNullException(nameof(baseUrl));
            if (string.IsNullOrEmpty(model))
                throw new ArgumentNullException(nameof(model));

            ApiKey = apiKey;
            BaseUrl = baseUrl;
            Model = model;
            DefaultTemperature = temperature;
            MaxInput = maxInput;
            Timeout = timeout;

            TinaLogger.Info($"BaseAPI 初始化 - 模型: {model}");
        }

        #endregion

        #region Public API

        /// <summary>
        /// 流式预测（唯一入口）。
        /// 内部固定 stream=true，自动聚合工具调用参数。
        /// </summary>
        public IEnumerator StreamPredict(
            List<LLMMessage> messages,
            Action<StreamChunk> onChunk,
            Action<StreamChunk> onComplete,
            Action<string> onError,
            List<ToolDefinition> tools = null,
            float? temperature = null,
            float topP = 0.9f,
            int? topK = null,
            float? minP = null,
            int? maxTokens = null,
            float? presencePenalty = null,
            float? frequencyPenalty = null)
        {
            string payloadJson = BuildPayload(
                messages, tools,
                temperature ?? DefaultTemperature, topP,
                topK, minP, maxTokens, presencePenalty, frequencyPenalty);

            TinaLogger.Info($"流式请求 - 模型: {Model}");
            TinaLogger.Verb($"请求 payload: {payloadJson}");

            using (var request = new UnityWebRequest(BaseUrl, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(payloadJson);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new StreamingDownloadHandler();

                var headers = GetHeaders();
                foreach (var kv in headers)
                    request.SetRequestHeader(kv.Key, kv.Value);
                request.timeout = Timeout;

                var operation = request.SendWebRequest();

                // ——— 对应 Python stream_generator_parser 的缓冲区 ———
                var toolCallsBuffer = new Dictionary<int, ToolCall>();
                var receivedIds = new HashSet<int>();
                var toolNameSent = new HashSet<int>();
                int? usage = null;
                List<ToolCall> finalToolCalls = null;

                var streamingHandler = request.downloadHandler as StreamingDownloadHandler;
                string lineBuffer = "";

                bool exitLoop = false;
                while (!exitLoop)
                {
                    if (streamingHandler != null && !operation.isDone)
                    {
                        string newData = streamingHandler.GetNewData();
                        if (!string.IsNullOrEmpty(newData))
                            lineBuffer += newData;
                    }

                    bool processedLine = false;
                    while (lineBuffer.Contains("\n"))
                    {
                        processedLine = true;
                        int nlIndex = lineBuffer.IndexOf('\n');
                        string line = lineBuffer.Substring(0, nlIndex).Trim();
                        lineBuffer = lineBuffer.Substring(nlIndex + 1);

                        if (!line.StartsWith("data: ")) continue;
                        string dataStr = line.Substring(6);
                        if (dataStr == "[DONE]") continue;

                        // —— usage 缓存 ——
                        if (dataStr.Contains("\"usage\""))
                        {
                            try
                            {
                                var root = JObject.Parse(dataStr);
                                var tok = root["usage"]?["total_tokens"]?.Value<int>();
                                if (tok.HasValue) usage = tok.Value;
                            }
                            catch { }
                        }

                        JObject delta = TinaJson.ExtractDeltaJson(dataStr);
                        if (delta != null)
                        {
                            // —— content ——
                            if (TinaJson.DeltaHasKey(delta, "content"))
                            {
                                string ct = TinaJson.GetStringValue(delta, "content");
                                if (!string.IsNullOrEmpty(ct))
                                {
                                    onChunk?.Invoke(new StreamChunk { role = "assistant", content = ct });
                                    yield return null;
                                }
                            }

                            // —— reasoning_content ——
                            if (TinaJson.DeltaHasKey(delta, "reasoning_content"))
                            {
                                string rc = TinaJson.GetStringValue(delta, "reasoning_content");
                                if (!string.IsNullOrEmpty(rc))
                                {
                                    onChunk?.Invoke(new StreamChunk
                                    {
                                        role = "assistant",
                                        reasoning_content = rc,
                                        content = ""
                                    });
                                    yield return null;
                                }
                            }

                            // —— tool_calls ——
                            if (TinaJson.DeltaHasKey(delta, "tool_calls"))
                            {
                                List<Dictionary<string, object>> tcDeltas;
                                int parseResult = TinaJson.ParseDeltaToolCalls(delta, out tcDeltas);

                                if (parseResult == -1)
                                    continue; // tool_calls is null

                                foreach (var tcDict in tcDeltas)
                                {
                                    int index = Convert.ToInt32(tcDict["index"]);

                                    if (!toolCallsBuffer.ContainsKey(index))
                                    {
                                        toolCallsBuffer[index] = new ToolCall
                                        {
                                            index = index,
                                            function = new ToolCallFunction { arguments = "" }
                                        };
                                    }

                                    if (tcDict.ContainsKey("id") && !receivedIds.Contains(index))
                                    {
                                        receivedIds.Add(index);
                                        toolCallsBuffer[index].id = (string)tcDict["id"];
                                    }

                                    var current = toolCallsBuffer[index];
                                    if (tcDict.ContainsKey("type") && tcDict["type"] != null)
                                        current.type = (string)tcDict["type"];

                                    if (tcDict.ContainsKey("function"))
                                    {
                                        var funcDict = (Dictionary<string, object>)tcDict["function"];
                                        if (funcDict.ContainsKey("name") && funcDict["name"] != null)
                                            current.function.name = (string)funcDict["name"];

                                        // tool_name 去重
                                        if (!string.IsNullOrEmpty(current.function.name) &&
                                            !toolNameSent.Contains(index))
                                        {
                                            toolNameSent.Add(index);
                                            onChunk?.Invoke(new StreamChunk
                                            {
                                                role = "assistant",
                                                content = "",
                                                tool_name = current.function.name
                                            });
                                            yield return null;
                                        }

                                        // 增量 arguments
                                        if (funcDict.ContainsKey("arguments") && funcDict["arguments"] != null)
                                        {
                                            string newArgs = (string)funcDict["arguments"];
                                            if (!string.IsNullOrEmpty(newArgs))
                                            {
                                                current.function.arguments += newArgs;
                                                onChunk?.Invoke(new StreamChunk
                                                {
                                                    role = "assistant",
                                                    content = "",
                                                    tool_arguments = newArgs,
                                                    tool_name = current.function.name,
                                                    tool_index = index
                                                });
                                                yield return null;
                                            }
                                        }
                                    }
                                }

                                // 更新聚合结果
                                finalToolCalls = new List<ToolCall>();
                                var sortedKeys = new List<int>(toolCallsBuffer.Keys);
                                sortedKeys.Sort();
                                foreach (var key in sortedKeys)
                                    finalToolCalls.Add(toolCallsBuffer[key]);
                            }
                        }
                    }

                    if (operation.isDone)
                    {
                        // 请求已完成，处理缓冲区中最后一个不完整的 SSE 行
                        if (!string.IsNullOrEmpty(lineBuffer))
                        {
                            string line = lineBuffer.Trim();
                            if (line.StartsWith("data: ") && line.Substring(6) != "[DONE]")
                            {
                                string dataStr = line.Substring(6);
                                if (dataStr.Contains("\"usage\""))
                                {
                                    try
                                    {
                                        var root = JObject.Parse(dataStr);
                                        var tok = root["usage"]?["total_tokens"]?.Value<int>();
                                        if (tok.HasValue) usage = tok.Value;
                                    }
                                    catch { }
                                }
                                JObject delta = TinaJson.ExtractDeltaJson(dataStr);
                                if (delta != null && TinaJson.DeltaHasKey(delta, "content"))
                                {
                                    string ct = TinaJson.GetStringValue(delta, "content");
                                    if (!string.IsNullOrEmpty(ct))
                                    {
                                        onChunk?.Invoke(new StreamChunk { role = "assistant", content = ct });
                                    }
                                }
                            }
                        }
                        exitLoop = true;
                    }
                    else if (!processedLine)
                    {
                        yield return null;
                    }
                }

                // ——— 请求结束时处理 ———
                if (request.result == UnityWebRequest.Result.ConnectionError ||
                    request.result == UnityWebRequest.Result.ProtocolError)
                {
                    string errMsg = request.downloadHandler?.text ?? "未知错误";
                    TinaLogger.Error($"流式请求失败 - 状态码: {request.responseCode}");
                    onError?.Invoke(errMsg);
                    yield break;
                }

                if (finalToolCalls != null || usage.HasValue)
                {
                    var lastChunk = new StreamChunk { role = "assistant", content = "" };

                    if (finalToolCalls != null && finalToolCalls.Count > 0)
                    {
                        lastChunk.tool_calls = finalToolCalls;
                        lastChunk.id = finalToolCalls[0].id;
                        TinaLogger.Info($"最终工具调用: {lastChunk.id}");
                    }

                    if (usage.HasValue)
                    {
                        lastChunk.total_tokens = usage.Value;
                        TotalTokens += usage.Value;
                        TinaLogger.Info($"总 tokens: {TotalTokens}");
                    }

                    onComplete?.Invoke(lastChunk);
                }
                else
                {
                    onComplete?.Invoke(new StreamChunk { role = "assistant", content = "" });
                }
            }
        }

        #endregion

        #region Private Helpers

        /// <summary>
        /// 缓存请求头（对应 Python 的 aclient 延迟创建）
        /// </summary>
        private Dictionary<string, string> GetHeaders()
        {
            if (_cachedHeaders == null)
            {
                _cachedHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {ApiKey}",
                    ["Content-Type"] = "application/json"
                };
            }
            return _cachedHeaders;
        }

        /// <summary>
        /// 构建请求 payload JSON。
        /// 使用 Newtonsoft.Json.Linq 确保序列化正确性。
        /// </summary>
        private string BuildPayload(
            List<LLMMessage> messages,
            List<ToolDefinition> tools,
            float temperature,
            float topP,
            int? topK,
            float? minP,
            int? maxTokens,
            float? presencePenalty,
            float? frequencyPenalty)
        {
            var payload = new JObject
            {
                ["model"] = Model,
                ["messages"] = TinaJson.SerializeMessages(messages),
                ["temperature"] = temperature,
                ["top_p"] = topP,
                ["stream"] = true
            };

            if (topK.HasValue)
                payload["top_k"] = topK.Value;
            if (minP.HasValue)
                payload["min_p"] = minP.Value;
            if (maxTokens.HasValue)
                payload["max_tokens"] = maxTokens.Value;
            if (presencePenalty.HasValue)
                payload["presence_penalty"] = presencePenalty.Value;
            if (frequencyPenalty.HasValue)
                payload["frequency_penalty"] = frequencyPenalty.Value;

            if (tools != null && tools.Count > 0)
                payload["tools"] = TinaJson.SerializeToolDefinitions(tools);

            return payload.ToString(Formatting.None);
        }

        #endregion

        #region Debug

        public override string ToString()
            => $"<TinaBaseAPI model={Model} base_url={BaseUrl}>";

        #endregion
    }
}