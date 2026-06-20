using System;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 环境信息注入条目。
    /// 每个条目绑定一个返回 string 的方法，支持 Once / Turn 更新模式。
    /// - Once: 只在首次填充（Run 开始时调用一次，之后不再调用）
    /// - Turn: 每次 LLM 回复完成后都会重新获取
    /// </summary>
    [Serializable]
    public class AgentContextEntry
    {
        public string name = "环境信息";
        public MonoBehaviour component;
        public string methodName;
        public ContextUpdateMode updateMode = ContextUpdateMode.Turn;

        [NonSerialized] private System.Reflection.MethodInfo _cachedMethod;
        [NonSerialized] private MonoBehaviour _cachedComponent;
        [NonSerialized] private bool _hasEvaluatedOnce;

        /// <summary>
        /// 获取环境信息文本。Once 模式仅第一次返回非空，之后返回 ""。
        /// </summary>
        public string Evaluate()
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return "";
            if (updateMode == ContextUpdateMode.Once && _hasEvaluatedOnce) return "";

            if (_cachedMethod == null || _cachedComponent != component)
            {
                _cachedComponent = component;
                _cachedMethod = component.GetType().GetMethod(methodName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
            }

            if (_cachedMethod == null) return "";

            // 必须返回 string
            if (_cachedMethod.ReturnType != typeof(string))
            {
                TinaLogger.Warn($"环境注入 '{name}' 方法 '{methodName}' 返回类型不是 string");
                return "";
            }

            var result = _cachedMethod.Invoke(component, null) as string;
            _hasEvaluatedOnce = true;
            return result ?? "";
        }

        /// <summary>
        /// 重置 Once 状态（在 ResetConversation 时调用）。
        /// </summary>
        public void ResetOnce()
        {
            _hasEvaluatedOnce = false;
        }
    }
}