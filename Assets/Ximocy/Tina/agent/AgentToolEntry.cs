using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 单个工具条目（Inspector 可编辑）。
    /// 开发者拖入 MonoBehaviour 组件，选择方法，手动填写描述。
    /// 参数类型和必需性通过反射自动获取。
    /// </summary>
    [Serializable]
    public class AgentToolEntry
    {
        /// <summary>
        /// 工具组件引用（拖入 Inspector）
        /// </summary>
        public MonoBehaviour component;

        /// <summary>
        /// 方法名称（Editor 下拉选择）
        /// </summary>
        public string methodName;

        /// <summary>
        /// 工具描述（手动填写）
        /// </summary>
        public string description = "";

        /// <summary>
        /// 工具命名空间（自动生成：组件类名_方法名）
        /// </summary>
        public string ToolName =>
            component != null && !string.IsNullOrEmpty(methodName)
                ? $"{component.GetType().Name}_{methodName}"
                : "";

        /// <summary>
        /// 获取方法信息
        /// </summary>
        public MethodInfo GetMethod()
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return null;
            return component.GetType().GetMethod(methodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        }

        /// <summary>
        /// 自动反射生成 ToolDefinition（用于 LLM tools 参数）
        /// </summary>
        public ToolDefinition BuildToolDefinition()
        {
            var method = GetMethod();
            if (method == null) return null;

            var funcDef = new ToolFunctionDefinition
            {
                name = ToolName,
                description = description
            };

            // 反射参数 → 直接构建 JSON 字符串，避免 Dictionary 序列化问题
            var parameters = method.GetParameters();
            var sb = new System.Text.StringBuilder();
            sb.Append("{\"type\":\"object\",\"required\":[");
            bool firstReq = true;
            foreach (var p in parameters)
            {
                if (!p.IsOptional)
                {
                    if (!firstReq) sb.Append(",");
                    sb.Append($"\"{p.Name}\"");
                    firstReq = false;
                }
            }
            sb.Append("],\"properties\":{");
            bool firstProp = true;
            foreach (var p in parameters)
            {
                if (!firstProp) sb.Append(",");
                string jsonType = MapToJsonType(p.ParameterType);
                sb.Append($"\"{p.Name}\":{{\"type\":\"{jsonType}\",\"description\":\"{p.Name}\"}}");
                firstProp = false;
            }
            sb.Append("}}");

            funcDef.parameters = sb.ToString();

            return new ToolDefinition
            {
                type = "function",
                function = funcDef
            };
        }

        private static string MapToJsonType(Type t)
        {
            if (t == typeof(string)) return "string";
            if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)) return "integer";
            if (t == typeof(float) || t == typeof(double) || t == typeof(decimal)) return "number";
            if (t == typeof(bool)) return "boolean";
            if (t.IsArray || (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))) return "array";
            if (t == typeof(Vector2) || t == typeof(Vector3) || t == typeof(Vector4)) return "object";
            return "string";
        }
    }
}