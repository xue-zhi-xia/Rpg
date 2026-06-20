using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Ximocy.Tina
{
    #region Enums

    public enum SceneObjectType
    {
        Door,
        Chest,
        Switch,
        NPC,
        Item,
        Decoration,
        Custom
    }

    public enum ObservationMode
    {
        /// <summary> 仅球形范围 </summary>
        Sphere,
        /// <summary> 仅 Collider bounds </summary>
        Collider,
        /// <summary> 两者都要满足 </summary>
        SphereAndCollider,
        /// <summary> 任一满足即可 </summary>
        SphereOrCollider
    }

    #endregion

    #region Supporting Types

    /// <summary>
    /// 物件属性键值对。public，运行时可通过代码修改以驱动游戏进程动态调整。
    /// </summary>
    [Serializable]
    public class ObjectProperty
    {
        public string key = "";
        public string value = "";

        public ObjectProperty() { }
        public ObjectProperty(string key, string value) { this.key = key; this.value = value; }
    }

    /// <summary>
    /// 交互动作条目：动作名 + 绑定的方法。
    /// AI 调用 interact_with_object(objectId, actionName) 时触发。
    /// </summary>
    [Serializable]
    public class ObjectActionEntry
    {
        public string actionName = "";
        public MonoBehaviour component;
        public string methodName;

        [NonSerialized] private MethodInfo _cachedMethod;
        [NonSerialized] private MonoBehaviour _cachedComponent;

        /// <summary>
        /// 反射调用绑定的方法。支持无参 / 返回 string / 返回 void。
        /// </summary>
        public string Invoke()
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return "未配置方法";

            if (_cachedMethod == null || _cachedComponent != component)
            {
                _cachedComponent = component;
                _cachedMethod = component.GetType().GetMethod(methodName,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }

            if (_cachedMethod == null) return $"方法 '{methodName}' 未找到";

            try
            {
                var ps = _cachedMethod.GetParameters();
                object result;
                if (ps.Length == 0)
                    result = _cachedMethod.Invoke(component, null);
                else
                    return $"方法 '{methodName}' 需要参数，无法自动调用";

                if (result is string s) return s;
                return result?.ToString() ?? $"已执行 {actionName}";
            }
            catch (Exception e)
            {
                return $"执行失败: {e.Message}";
            }
        }
    }

    /// <summary>
    /// 距离分级描述条目。
    /// 当 Agent 距离物件在 maxDistance 以内时，使用该描述。
    /// 多个条目中自动选择 maxDistance 最大但仍 >= 实际距离的条目。
    /// 例如：4m → "上面有一张纸"，1m → "上面有一封信"。
    /// </summary>
    [Serializable]
    public class RangeDescriptionEntry
    {
        [Tooltip("距离阈值（米）。Agent 距离物件在此距离以内时，使用该描述。")]
        public float maxDistance = 4f;

        [Tooltip("该距离范围内的描述文本。越近应越详细。")]
        [TextArea(1, 2)]
        public string description = "";
    }

    #endregion

    /// <summary>
    /// Tina 场景物件组件。
    /// 挂载于任何 GameObject，向 Tina AI 提供物件描述、交互能力与范围检测。
    /// 
    /// 两种检测范围：
    /// - Observation（观察范围）：物件进入 AI 上下文的触发范围
    /// - Interaction（交互范围）：AI 可以交互的近距离范围
    /// </summary>
    public class TinaSceneObject : MonoBehaviour
    {
        #region Identity

        [Header("Identity")]
        [Tooltip("AI 可见的名称")]
        public string displayName = "物件";

        [Tooltip("物件类型，影响默认描述和图标")]
        public SceneObjectType objectType = SceneObjectType.Decoration;

        [Tooltip("全局唯一 ID，格式: {SceneName}_{Type}_{序号}，自动生成")]
        [SerializeField] private string _objectId = "";

        /// <summary>
        /// 全局唯一物件 ID（只读）。
        /// </summary>
        public string ObjectId => _objectId;

        [TextArea(2, 4)]
        [Tooltip("物件的自然语言描述，AI 可见")]
        public string description = "";

        [Tooltip("运行时可变属性列表")]
        public List<ObjectProperty> properties = new List<ObjectProperty>();

        #endregion

        #region AI Context

        [Header("AI Context")]
        [Tooltip(@"上下文文本模板，控制 AI 看到的物件描述格式。
可用占位符:
  {name}  — 物件名称 (displayName)
  {desc}  — 物件描述（优先使用距离分级描述，无匹配时回退到 description 字段）
  {type}  — 物件类型 (Door/Chest/NPC 等)
  {id}    — 全局唯一 ID
  {pos}   — 世界坐标，如 (10.5, 0.0, -3.2)
  {dir}   — 相对角色的方位+距离，如 前方约5.0m
  {dist}  — 纯距离数值，如 5.0m
  {props} — 属性键值对列表，如 locked:true, color:red

示例: {name}: {desc}（{dir}）
输出: 宝箱: 一个古老的木箱（前方约5.0m）")]
        public string contextTextTemplate = "{name}: {desc}（{dir}）";

        [Header("Range-based Description")]
        [Tooltip(@"距离分级描述列表。Agent 距离物件越近，描述越详细。
配置多个条目，系统自动根据 Agent 实际距离选择最合适的描述。
例如：maxDistance=4m 描述='上面有一张纸'，maxDistance=1m 描述='上面有一封信'。")]
        public List<RangeDescriptionEntry> rangeDescriptions = new List<RangeDescriptionEntry>();

        #endregion

        #region Interaction

        [Header("Interaction — 如何交互")]
        [Tooltip("是否允许 AI 交互")]
        public bool interactable = false;

        [Tooltip("交互距离（米），Gizmo 黄色线框球")]
        public float interactionRange = 3f;

        [Tooltip("动作列表: 动作名 → 绑定的方法")]
        public List<ObjectActionEntry> actions = new List<ObjectActionEntry>();

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (string.IsNullOrEmpty(_objectId))
                AssignObjectId();

            // 注册到全局表
            if (TinaSceneRegistry.Instance != null)
                TinaSceneRegistry.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (TinaSceneRegistry.Instance != null)
                TinaSceneRegistry.Instance.Unregister(this);
        }

        #endregion

        #region Runtime API

        /// <summary>
        /// 根据观察者距离匹配最合适的距离分级描述。
        /// 在 rangeDescriptions 中查找 maxDistance >= 实际距离的条目，
        /// 选择其中 maxDistance 最大的（即最接近实际距离的阈值）。
        /// 若无匹配条目，返回默认 description。
        /// </summary>
        public string GetDistanceBasedDescription(Transform observer)
        {
            if (observer == null || rangeDescriptions == null || rangeDescriptions.Count == 0)
                return description;

            float dist = Vector3.Distance(observer.position, transform.position);

            RangeDescriptionEntry best = null;
            foreach (var entry in rangeDescriptions)
            {
                if (dist <= entry.maxDistance)
                {
                    if (best == null || entry.maxDistance > best.maxDistance)
                        best = entry;
                }
            }

            return best?.description ?? description;
        }

        /// <summary>
        /// 生成格式化上下文文本，使用 contextTextTemplate 模板。
        /// </summary>
        public string GetContextText()
        {
            return BuildContextText(null);
        }

        /// <summary>
        /// 生成格式化上下文文本（带观察者方向信息）。
        /// {dir} 展开为相对于观察者朝向的方向描述，{dist} 展开为距离。
        /// {desc} 优先使用距离分级描述。
        /// </summary>
        public string GetContextText(Transform observer)
        {
            return BuildContextText(observer);
        }

        private string BuildContextText(Transform observer)
        {
            string effectiveDesc = observer != null
                ? GetDistanceBasedDescription(observer)
                : description;

            if (string.IsNullOrEmpty(contextTextTemplate))
                return $"{displayName} - {effectiveDesc}";

            string result = contextTextTemplate;
            result = result.Replace("{id}", _objectId);
            result = result.Replace("{name}", displayName);
            result = result.Replace("{desc}", effectiveDesc);
            result = result.Replace("{type}", objectType.ToString());
            result = result.Replace("{pos}", $"{transform.position:F1}");

            // {dir} / {dist} — 需要 observer
            if (observer != null)
            {
                float dist = Vector3.Distance(observer.position, transform.position);
                string dir = GetRelativeDirection(observer.position, observer.forward, transform.position);
                result = result.Replace("{dir}", $"{dir}约{dist:F1}m");
                result = result.Replace("{dist}", $"{dist:F1}m");
            }
            else
            {
                result = result.Replace("{dir}", "");
                result = result.Replace("{dist}", "");
            }

            // {props} 展开为 key:value 列表
            if (result.Contains("{props}") && properties.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (var p in properties)
                {
                    if (!string.IsNullOrEmpty(p.key))
                        sb.Append($"{p.key}:{p.value}, ");
                }
                string propsText = sb.ToString().TrimEnd(',', ' ');
                result = result.Replace("{props}", propsText);
            }
            else
            {
                result = result.Replace("{props}", "");
            }

            return result.Trim();
        }

        /// <summary>
        /// 计算相对于观察者朝向的方位描述。
        /// </summary>
        private static string GetRelativeDirection(Vector3 fromPos, Vector3 forward, Vector3 toPos)
        {
            Vector3 dir = (toPos - fromPos).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            float dotForward = Vector3.Dot(forward, dir);
            float dotRight = Vector3.Dot(right, dir);

            string fwd = dotForward > 0.3f ? "前" : (dotForward < -0.3f ? "后" : "");
            string side = dotRight > 0.3f ? "右" : (dotRight < -0.3f ? "左" : "");

            string combined = side + fwd;
            return combined.Length > 0 ? combined + "方" : "附近";
        }

        /// <summary>
        /// 判断观察者是否在交互范围内。
        /// </summary>
        public bool IsInInteractionRange(Transform observer)
        {
            if (observer == null) return false;
            return Vector3.Distance(observer.position, transform.position) <= interactionRange;
        }

        /// <summary>
        /// 执行指定名称的交互动作。不指定则执行第一个。
        /// </summary>
        public string InvokeAction(string actionName)
        {
            if (actions.Count == 0) return $"物件 '{displayName}' 没有可执行的交互动作";

            if (string.IsNullOrEmpty(actionName))
                return actions[0].Invoke();

            foreach (var a in actions)
            {
                if (string.Equals(a.actionName, actionName, StringComparison.OrdinalIgnoreCase))
                    return a.Invoke();
            }

            return $"物件 '{displayName}' 没有 '{actionName}' 动作。" +
                   $"可用动作: {string.Join(", ", actions.ConvertAll(a => a.actionName))}";
        }

        /// <summary>
        /// 运行时修改属性值，自动查找或新增。
        /// </summary>
        public void SetProperty(string key, string value)
        {
            var existing = properties.Find(p => p.key == key);
            if (existing != null)
                existing.value = value;
            else
                properties.Add(new ObjectProperty(key, value));
        }

        /// <summary>
        /// 运行时获取属性值。
        /// </summary>
        public string GetProperty(string key)
        {
            return properties.Find(p => p.key == key)?.value;
        }

        #endregion

        #region ID Generation

        /// <summary>
        /// 场景加载时自动分配唯一 ID。
        /// 格式: {SceneName}_{ObjectType}_{该场景同类序号}
        /// </summary>
        private void AssignObjectId()
        {
            string sceneName = gameObject.scene.name;
            _objectId = $"{sceneName}_{objectType}_{GetNextIndex(sceneName, objectType):D2}";
        }

        private static Dictionary<string, int> _typeCounters = new Dictionary<string, int>();

        private static int GetNextIndex(string sceneName, SceneObjectType type)
        {
            string key = $"{sceneName}_{type}";
            if (!_typeCounters.ContainsKey(key))
                _typeCounters[key] = 0;
            _typeCounters[key]++;
            return _typeCounters[key];
        }

        /// <summary>
        /// 重置全局计数器（场景切换时由 TinaSceneRegistry 调用）。
        /// </summary>
        public static void ResetCounters()
        {
            _typeCounters.Clear();
        }

        #endregion

        #region Editor Helpers

#if UNITY_EDITOR
        /// <summary>
        /// 在编辑器中预览生成的 ID（不序列化）。
        /// </summary>
        public string PreviewObjectId()
        {
            string sceneName = gameObject.scene.name;
            if (string.IsNullOrEmpty(sceneName)) return "(未保存场景)";
            return $"{sceneName}_{objectType}_XX";
        }

        /// <summary>
        /// 编辑器中强制重新分配 ID。
        /// </summary>
        public void EditorAssignId()
        {
            _objectId = "";
            AssignObjectId();
        }
#endif

        #endregion
    }
}