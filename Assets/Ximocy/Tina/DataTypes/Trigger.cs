using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ximocy.Tina
{
    [Serializable]
    public class AgentTrigger
    {
        public string name = "Trigger";
        public TriggerMode mode = TriggerMode.AND;
        public TriggerPriority priority = TriggerPriority.Interrupt;
        public List<TriggerCondition> conditions = new List<TriggerCondition>();

        /// <summary>
        /// 瞬态缓存：EvaluateAndRun 评估后暂存各条件结果，
        /// 供 BuildTriggerMessage 使用，避免重复调用 Evaluate() 导致副作用（如 buffer 被清空）。
        /// </summary>
        [NonSerialized] internal List<(bool triggered, string message)> _cachedResults;
    }

    [Serializable]
    public class TriggerCondition
    {
        public string name = "Condition";
        public MonoBehaviour component;
        public string methodName;

        [NonSerialized] private System.Reflection.MethodInfo _cachedMethod;
        [NonSerialized] private MonoBehaviour _cachedComponent;

        public (bool triggered, string message) Evaluate()
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return (false, "未配置条件组件");
            if (_cachedMethod == null || _cachedComponent != component)
            {
                _cachedComponent = component;
                _cachedMethod = component.GetType().GetMethod(methodName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
            }

            if (_cachedMethod == null) return (true, $"方法 '{methodName}' 未找到但视为通过");

            // 检查参数：跳过有参数的方法，避免 TargetParameterCountException
            if (_cachedMethod.GetParameters().Length > 0)
                return (false, $"条件方法 '{methodName}' 需要参数，无法调用");

            var result = _cachedMethod.Invoke(component, null);

            if (result is ValueTuple<bool, string> tuple)
                return (tuple.Item1, tuple.Item2 ?? "");
            if (result is bool b)
                return (b, "");
            return (true, result?.ToString() ?? "");
        }
    }

    /// <summary>
    /// 轮询条件组。每个 Update/FixedUpdate/Timer 帧评估所有条件。
    /// 支持 AND / OR 模式，Interrupt / Queue 优先级。
    /// 与 AgentTrigger 结构相同，但语义上区分：条件组 = 轮询，FireTrigger = 事件驱动。
    /// </summary>
    [Serializable]
    public class AgentConditionGroup
    {
        public string name = "条件组";
        public TriggerMode mode = TriggerMode.AND;
        public TriggerPriority priority = TriggerPriority.Interrupt;
        public List<TriggerCondition> conditions = new List<TriggerCondition>();

        /// <summary>
        /// 缓存：EvaluateAndRun 评估后暂存各条件结果，
        /// 供 BuildTriggerMessage 使用，避免重复调用 Evaluate() 导致副作用（如 buffer 被清空）。
        /// </summary>
        [NonSerialized] internal List<(bool triggered, string message)> _cachedResults;
    }
}
