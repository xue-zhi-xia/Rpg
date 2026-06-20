using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 场景物件全局注册表。
    /// 类似 TinaLLMGlobal，场景加载时自动创建，跨场景保留。
    /// 所有 TinaSceneObject.Awake() 时自动注册。
    /// 
    /// 提供：
    /// - 按 ID 查找
    /// - 按观察范围查询
    /// - list_scene_objects / interact_with_object 工具注册
    /// </summary>
    public class TinaSceneRegistry : MonoBehaviour
    {
        #region Singleton

        public static TinaSceneRegistry Instance { get; private set; }

        /// <summary>
        /// 确保场景中存在 TinaSceneRegistry 实例。
        /// </summary>
        public static void EnsureExists()
        {
            if (Instance != null) return;

            var go = new GameObject("TinaSceneRegistry");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TinaSceneRegistry>();
            TinaLogger.Info("TinaSceneRegistry 已创建");
        }

        #endregion

        #region Inspector Data

        [SerializeField] private List<RegistryEntry> _objects = new List<RegistryEntry>();

        #endregion

        #region Runtime Cache

        private Dictionary<string, TinaSceneObject> _idCache = new Dictionary<string, TinaSceneObject>();
        private bool _cacheDirty = true;

        #endregion

        #region Public API

        /// <summary>
        /// 注册物件。由 TinaSceneObject.Awake() 调用。
        /// </summary>
        public void Register(TinaSceneObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(obj.ObjectId)) return;

            // 避免重复注册
            if (_idCache.ContainsKey(obj.ObjectId))
            {
                // 可能已注册同一个实例（场景重载）
                if (_idCache[obj.ObjectId] == obj) return;
            }

            _idCache[obj.ObjectId] = obj;
            _objects.Add(new RegistryEntry { objectId = obj.ObjectId, reference = obj });
            _cacheDirty = true;
        }

        /// <summary>
        /// 注销物件。由 TinaSceneObject.OnDestroy() 调用。
        /// </summary>
        public void Unregister(TinaSceneObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(obj.ObjectId)) return;

            _idCache.Remove(obj.ObjectId);
            _objects.RemoveAll(e => e.reference == obj);
            _cacheDirty = true;
        }

        /// <summary>
        /// 按全局唯一 ID 查找物件。
        /// </summary>
        public TinaSceneObject FindById(string objectId)
        {
            if (string.IsNullOrEmpty(objectId)) return null;
            RebuildCacheIfNeeded();
            _idCache.TryGetValue(objectId, out var result);
            return result;
        }

        /// <summary>
        /// 查询所有已注册且在给定 ID 列表中的物件（类型排序）。
        /// Agent 通过 OverlapSphere 自行探测，此方法只做过滤和排序。
        /// </summary>
        public List<TinaSceneObject> FilterByIdList(HashSet<string> objectIds)
        {
            var results = new List<TinaSceneObject>();
            foreach (var entry in _objects)
            {
                if (entry.reference != null && objectIds.Contains(entry.reference.ObjectId))
                    results.Add(entry.reference);
            }
            results.Sort((a, b) => a.objectType.CompareTo(b.objectType));
            return results;
        }

        /// <summary>
        /// 获取所有已注册的物件（编辑器窗口用）。
        /// </summary>
        public List<TinaSceneObject> GetAllObjects()
        {
            var results = new List<TinaSceneObject>();
            foreach (var entry in _objects)
            {
                if (entry.reference != null)
                    results.Add(entry.reference);
            }
            return results;
        }

        /// <summary>
        /// 获取物件总数。
        /// </summary>
        public int Count => _objects.Count;

        /// <summary>
        /// 获取所有可交互的物件。
        /// </summary>
        public List<TinaSceneObject> GetInteractableObjects()
        {
            var results = new List<TinaSceneObject>();
            foreach (var entry in _objects)
            {
                if (entry.reference != null && entry.reference.interactable)
                    results.Add(entry.reference);
            }
            return results;
        }

        #endregion

        #region Tool Definitions

        /// <summary>
        /// 获取 interact_with_object 工具定义。
        /// 如果没有任何可交互物件，返回 null。
        /// </summary>
        public ToolDefinition GetInteractTool()
        {
            if (GetInteractableObjects().Count == 0) return null;

            return new ToolDefinition
            {
                type = "function",
                function = new ToolFunctionDefinition
                {
                    name = "interact_with_object",
                    description = "与指定场景物件交互，需要靠近到交互范围内",
                    parameters = "{\"type\":\"object\",\"required\":[\"object_id\"],\"properties\":{" +
                        "\"object_id\":{\"type\":\"string\",\"description\":\"物件ID，如 MainScene_Door_01\"}," +
                        "\"action\":{\"type\":\"string\",\"description\":\"可选，指定动作名。不填则执行默认动作\"}" +
                        "}}"
                }
            };
        }

        /// <summary>
        /// 执行 interact_with_object。
        /// </summary>
        public string ExecuteInteract(string objectId, string action, Transform observer)
        {
            if (string.IsNullOrEmpty(objectId))
                return "请指定物件ID。使用 list_scene_objects 查看可用的物件。";

            var obj = FindById(objectId);
            if (obj == null)
                return $"未找到物件 '{objectId}'。使用 list_scene_objects 查看可用的物件。";

            if (!obj.interactable)
                return $"物件 '{obj.displayName}' 不支持交互。";

            if (!obj.IsInInteractionRange(observer))
            {
                float dist = Vector3.Distance(observer.position, obj.transform.position);
                return $"距离 '{obj.displayName}' 太远（{dist:F1}m），需要靠近到 {obj.interactionRange}m 以内。";
            }

            return obj.InvokeAction(action);
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // 扫描已存在的 TinaSceneObject（场景加载时 Awake 顺序不确定）
            var existing = FindObjectsOfType<TinaSceneObject>();
            foreach (var obj in existing)
            {
                if (!string.IsNullOrEmpty(obj.ObjectId) && !_idCache.ContainsKey(obj.ObjectId))
                    Register(obj);
            }
        }

        private void Start()
        {
            // 二次保险：延迟一帧再扫描一次（某些对象可能在 Registry 之后 Awake）
            var existing = FindObjectsOfType<TinaSceneObject>();
            foreach (var obj in existing)
            {
                if (!string.IsNullOrEmpty(obj.ObjectId) && !_idCache.ContainsKey(obj.ObjectId))
                    Register(obj);
            }
        }

        #endregion

        #region Internal

        private void RebuildCacheIfNeeded()
        {
            if (!_cacheDirty) return;

            _idCache.Clear();
            foreach (var entry in _objects)
            {
                if (entry.reference != null && !string.IsNullOrEmpty(entry.objectId))
                    _idCache[entry.objectId] = entry.reference;
            }
            _cacheDirty = false;
        }

        #endregion

        #region Nested Types

        [Serializable]
        public class RegistryEntry
        {
            public string objectId;
            public TinaSceneObject reference;
        }

        #endregion
    }
}