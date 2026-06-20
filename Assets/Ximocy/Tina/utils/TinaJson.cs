using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ximocy.Tina
{
    /// <summary>
    /// Tina JSON 工具类，基于 Newtonsoft.Json。
    /// 提供 LLM API 交互所需的序列化/解析能力。
    /// </summary>
    internal static class TinaJson
    {
        #region Serialization (Payload 构建)

        /// <summary>
        /// 序列化消息列表。
        /// </summary>
        public static JArray SerializeMessages(List<LLMMessage> messages)
        {
            var arr = new JArray();
            if (messages == null) return arr;
            foreach (var msg in messages)
                arr.Add(SerializeMessage(msg));
            return arr;
        }

        private static JObject SerializeMessage(LLMMessage msg)
        {
            var obj = new JObject
            {
                ["role"] = msg.role,
                ["content"] = msg.content ?? ""
            };

            if (!string.IsNullOrEmpty(msg.tool_call_id))
                obj["tool_call_id"] = msg.tool_call_id;
            if (!string.IsNullOrEmpty(msg.name))
                obj["name"] = msg.name;
            if (msg.tool_calls != null && msg.tool_calls.Count > 0)
                obj["tool_calls"] = SerializeToolCalls(msg.tool_calls);

            return obj;
        }

        private static JArray SerializeToolCalls(List<ToolCall> toolCalls)
        {
            var arr = new JArray();
            foreach (var tc in toolCalls)
            {
                var funcObj = new JObject();
                if (!string.IsNullOrEmpty(tc.function?.name))
                    funcObj["name"] = tc.function.name;
                if (!string.IsNullOrEmpty(tc.function?.arguments))
                    funcObj["arguments"] = tc.function.arguments;
                else
                    funcObj["arguments"] = "{}";

                var item = new JObject();
                if (!string.IsNullOrEmpty(tc.id))
                    item["id"] = tc.id;
                item["type"] = tc.type ?? "function";
                item["function"] = funcObj;

                arr.Add(item);
            }
            return arr;
        }

        /// <summary>
        /// 序列化工具定义列表。
        /// </summary>
        public static JArray SerializeToolDefinitions(List<ToolDefinition> tools)
        {
            var arr = new JArray();
            if (tools == null) return arr;

            foreach (var td in tools)
            {
                var funcObj = new JObject();
                if (!string.IsNullOrEmpty(td.function?.name))
                    funcObj["name"] = td.function.name;
                if (!string.IsNullOrEmpty(td.function?.description))
                    funcObj["description"] = td.function.description;

                // parameters 可能是 string 或 JObject/Dictionary
                var paramStr = td.function?.parameters as string;
                if (paramStr != null)
                {
                    try { funcObj["parameters"] = JToken.Parse(paramStr); }
                    catch { funcObj["parameters"] = paramStr; }
                }
                else if (td.function?.parameters != null)
                {
                    funcObj["parameters"] = JToken.FromObject(td.function.parameters);
                }

                var item = new JObject
                {
                    ["type"] = td.type ?? "function",
                    ["function"] = funcObj
                };
                arr.Add(item);
            }
            return arr;
        }

        #endregion

        #region SSE / Delta Parsing

        /// <summary>
        /// 从 SSE 行 JSON 中提取 choices[0].delta 对象。
        /// 返回 null 表示本行无 delta。
        /// </summary>
        public static JObject ExtractDeltaJson(string lineJson)
        {
            if (string.IsNullOrEmpty(lineJson)) return null;
            try
            {
                var root = JObject.Parse(lineJson);
                var delta = root["choices"]?[0]?["delta"] as JObject;
                return delta;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 精准判断 delta JSON 中是否包含某个 key（如 "content", "tool_calls"）
        /// </summary>
        public static bool DeltaHasKey(JObject deltaJson, string key)
        {
            return deltaJson != null && deltaJson.ContainsKey(key);
        }

        /// <summary>
        /// 解析 delta 中的 tool_calls 数组，返回工具调用增量字典列表。
        /// 返回 -1 表示 tool_calls 为 null（对应 Python: if delta["tool_calls"] is None: continue）
        /// 返回 0 表示没有 tool_calls 字段。
        /// </summary>
        public static int ParseDeltaToolCalls(
            JObject deltaJson,
            out List<Dictionary<string, object>> toolCallDeltas)
        {
            toolCallDeltas = new List<Dictionary<string, object>>();

            var tcToken = deltaJson["tool_calls"];
            if (tcToken == null) return 0;
            if (tcToken.Type == JTokenType.Null) return -1;

            var tcArray = tcToken as JArray;
            if (tcArray == null) return 0;

            foreach (var item in tcArray)
            {
                var tcDict = new Dictionary<string, object>();

                var indexVal = item["index"];
                if (indexVal != null) tcDict["index"] = indexVal.Value<int>();

                var idVal = item["id"];
                if (idVal != null) tcDict["id"] = idVal.Value<string>();

                var typeVal = item["type"];
                if (typeVal != null) tcDict["type"] = typeVal.Value<string>();

                var funcToken = item["function"] as JObject;
                if (funcToken != null)
                {
                    var funcDict = new Dictionary<string, object>();

                    if (funcToken.ContainsKey("name") && funcToken["name"] != null)
                        funcDict["name"] = funcToken["name"].Value<string>();

                    var argsToken = funcToken["arguments"];
                    if (argsToken != null && argsToken.Type != JTokenType.Null)
                    {
                        // arguments 是 JSON 字符串，直接取 string 值
                        if (argsToken.Type == JTokenType.String)
                            funcDict["arguments"] = argsToken.Value<string>();
                        else
                            funcDict["arguments"] = argsToken.ToString(Formatting.None);
                    }

                    tcDict["function"] = funcDict;
                }

                toolCallDeltas.Add(tcDict);
            }
            return toolCallDeltas.Count;
        }

        #endregion

        #region Value Extraction

        /// <summary>
        /// 从 JObject 中提取字符串值。
        /// </summary>
        public static string GetStringValue(JObject obj, string key)
        {
            var token = obj?[key];
            if (token == null || token.Type == JTokenType.Null) return null;
            return token.Value<string>();
        }

        /// <summary>
        /// 从 JObject 中提取整数值。
        /// </summary>
        public static int? GetIntValue(JObject obj, string key)
        {
            var token = obj?[key];
            if (token == null || token.Type == JTokenType.Null) return null;
            return token.Value<int>();
        }

        #endregion
    }
}