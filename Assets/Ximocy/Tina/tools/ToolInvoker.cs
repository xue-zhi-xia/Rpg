using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 反射调用工具执行器。
    /// 根据 ToolCall 信息，反射找到对应组件的对应方法并执行。
    /// </summary>
    public class ToolInvoker
    {
        /// <summary>
        /// 根据 toolCalls 列表批量执行工具。
        /// 返回 (toolCallId → 结果字符串) 的映射。
        /// </summary>
        public static Dictionary<string, string> Invoke(
            List<ToolCall> toolCalls,
            List<AgentToolEntry> toolEntries,
            TinaAgent agent = null)
        {
            var results = new Dictionary<string, string>();

            foreach (var tc in toolCalls)
            {
                string toolName = tc.function?.name;

                // 特殊工具：interact_with_object
                if (toolName == "interact_with_object" && agent != null)
                {
                    var args = ParseArguments(tc.function?.arguments ?? "{}");
                    string objectId = args.ContainsKey("object_id") ? args["object_id"] : "";
                    string action = args.ContainsKey("action") ? args["action"] : "";

                    var reg = TinaSceneRegistry.Instance;
                    if (reg != null)
                    {
                        var origin = agent.transform;
                        string result = reg.ExecuteInteract(objectId, action, origin);

                        // 记录到 Timeline
                        var obj = reg.FindById(objectId);
                        if (obj != null && agent.Timeline != null)
                        {
                            string summary = string.IsNullOrEmpty(action) ? "交互了" : $"执行了{action}";
                            agent.Timeline.RecordInteraction(objectId, obj.displayName, "AI", summary);
                        }

                        results[tc.id] = result;
                    }
                    else
                    {
                        results[tc.id] = "场景物件注册表未初始化";
                    }
                    continue;
                }

                // 特殊工具：express_intent
                if (toolName == "express_intent" && agent != null)
                {
                    var args = ParseArguments(tc.function?.arguments ?? "{}");
                    string objectId = args.ContainsKey("object_id") ? args["object_id"] : "";
                    string intentDescription = args.ContainsKey("intent_description") ? args["intent_description"] : "";
                    float urgencySeconds = 0f;
                    if (args.ContainsKey("urgency_seconds"))
                        float.TryParse(args["urgency_seconds"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out urgencySeconds);

                    var reg = TinaSceneRegistry.Instance;
                    string displayName = objectId;
                    if (reg != null)
                    {
                        var obj = reg.FindById(objectId);
                        if (obj != null) displayName = obj.displayName;
                    }

                    // 有 UI 监听器 → 发射事件暂停等待玩家决策；无监听器 → 直接记录意图
                    if (agent.FireIntentProposal(new IntentProposal
                    {
                        objectId = objectId,
                        objectDisplayName = displayName,
                        intentDescription = intentDescription,
                        urgencySeconds = urgencySeconds
                    }))
                    {
                        results[tc.id] = $"正在等待玩家回应：\"{intentDescription}\"（{displayName}）";
                    }
                    else
                    {
                        if (agent.Timeline == null)
                        {
                            results[tc.id] = "Timeline 组件未挂载，无法记录意图";
                            continue;
                        }

                        agent.Timeline.RecordIntent(objectId, displayName, intentDescription, urgencySeconds);
                        string urgencyInfo = urgencySeconds > 0f ? $"，{urgencySeconds:F0}秒后如果还没去会提醒你" : "";
                        results[tc.id] = $"好的，你记下了——\"{intentDescription}\"（{displayName}）{urgencyInfo}";
                    }
                    continue;
                }

                var entry = FindEntry(toolEntries, toolName);
                if (entry == null)
                {
                    results[tc.id] = $"工具 '{toolName}' 未在 AgentToolEntries 中找到";
                    continue;
                }

                var method = entry.GetMethod();
                if (method == null)
                {
                    results[tc.id] = $"方法 '{entry.methodName}' 未找到";
                    continue;
                }

                try
                {
                    string result = InvokeSingle(entry.component, method, tc.function?.arguments ?? "{}");
                    results[tc.id] = result;
                    TinaLogger.Info($"工具执行: {tc.function?.name} → {result}");
                }
                catch (Exception ex)
                {
                    results[tc.id] = $"执行失败: {ex.Message}";
                    TinaLogger.Error($"工具执行异常: {tc.function?.name} - {ex.Message}");
                }
            }

            return results;
        }

        private static AgentToolEntry FindEntry(List<AgentToolEntry> entries, string toolName)
        {
            foreach (var e in entries)
            {
                if (e.ToolName == toolName) return e;
            }
            return null;
        }

        private static string InvokeSingle(MonoBehaviour component, MethodInfo method, string argumentsJson)
        {
            var parameters = method.GetParameters();

            if (parameters.Length == 0)
            {
                var ret = method.Invoke(component, null);
                return ret?.ToString() ?? "执行完成（无返回值）";
            }

            // 使用 Newtonsoft.Json.Linq 解析 JSON 参数
            var parsedArgs = ParseArguments(argumentsJson);
            var invokeArgs = new object[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                if (parsedArgs.TryGetValue(p.Name, out string rawValue))
                {
                    invokeArgs[i] = ConvertValue(rawValue, p.ParameterType);
                }
                else if (p.IsOptional)
                {
                    invokeArgs[i] = p.DefaultValue;
                }
                else
                {
                    throw new ArgumentException($"缺少必需参数: {p.Name}");
                }
            }

            var ret2 = method.Invoke(component, invokeArgs);
            return ret2?.ToString() ?? "执行完成（无返回值）";
        }

        /// <summary>
        /// JSON 参数解析，使用 Newtonsoft.Json.Linq 确保健壮性。
        /// 支持 {"key":"value", "key2":123, ...} 格式。
        /// </summary>
        private static Dictionary<string, string> ParseArguments(string json)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json) || json == "{}") return result;

            try
            {
                var obj = JObject.Parse(json);
                foreach (var prop in obj.Properties())
                {
                    result[prop.Name] = prop.Value.ToString();
                }
            }
            catch (Exception)
            {
                TinaLogger.Error($"解析工具参数失败: {json}");
            }

            return result;
        }

        private static object ConvertValue(string value, Type targetType)
        {
            if (targetType == typeof(string)) return value;
            if (targetType == typeof(int)) { int.TryParse(value, out int v); return v; }
            if (targetType == typeof(float)) { float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v); return v; }
            if (targetType == typeof(double)) { double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v); return v; }
            if (targetType == typeof(bool)) { bool.TryParse(value, out bool v); return v; }
            if (targetType == typeof(long)) { long.TryParse(value, out long v); return v; }
            return value;
        }
    }
}