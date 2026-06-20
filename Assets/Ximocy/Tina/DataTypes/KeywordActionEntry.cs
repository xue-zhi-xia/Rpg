using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 单个方法绑定：组件 + 方法名。
    /// 一个关键词可绑定多个方法。
    /// </summary>
    [Serializable]
    public class ComponentMethodPair
    {
        public MonoBehaviour component;
        public string methodName;

        [NonSerialized] private MethodInfo _cachedMethod;
        [NonSerialized] private MonoBehaviour _cachedComponent;

        public void Invoke()
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return;
            if (_cachedMethod == null || _cachedComponent != component)
            {
                _cachedComponent = component;
                _cachedMethod = component.GetType().GetMethod(methodName,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }
            if (_cachedMethod == null) return;

            var ps = _cachedMethod.GetParameters();
            if (ps.Length == 0)
                _cachedMethod.Invoke(component, null);
            else
                TinaLogger.Warn($"关键词动作 '{methodName}' 需要参数，无法自动调用。");
        }
    }

    /// <summary>
    /// 关键词动作条目。
    /// 当 AI 回复中包含指定关键词时，自动触发绑定的多个方法。
    /// </summary>
    [Serializable]
    public class KeywordActionEntry
    {
        public string keyword = "";
        public KeywordMatchMode matchMode = KeywordMatchMode.Contains;
        public KeywordDisplayMode displayMode = KeywordDisplayMode.Show;
        public string description = "";
        public List<ComponentMethodPair> actions = new List<ComponentMethodPair>();

        /// <summary>
        /// 检查文本是否匹配关键词。
        /// </summary>
        public bool Matches(string text)
        {
            if (string.IsNullOrEmpty(keyword) || string.IsNullOrEmpty(text)) return false;
            if (matchMode == KeywordMatchMode.Exact)
                return text.Trim().Equals(keyword.Trim(), StringComparison.OrdinalIgnoreCase);
            return text.Contains(keyword, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 执行所有绑定的方法。
        /// </summary>
        public void ExecuteAll()
        {
            foreach (var action in actions)
            {
                try { action.Invoke(); }
                catch (Exception e) { TinaLogger.Error($"关键词动作执行失败 [{keyword}]: {e.Message}"); }
            }
        }
    }
}