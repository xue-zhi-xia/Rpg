using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 上下文管理器 — 负责消息列表管理、系统提示词构建与维护，
    /// 以及未来的记忆系统对接。
    /// 非 MonoBehaviour，由 TinaAgent 内部持有并注入依赖。
    /// </summary>
    public class TinaContextManager
    {
        #region Messages

        public List<LLMMessage> Messages { get; private set; } = new List<LLMMessage>();

        /// <summary>
        /// 最后一次 BuildSceneObjectsBlock() 中检测到的物件 ID（observationBox 内 + 相机视野）。
        /// 供 TinaTimeline.CheckIntentProximity() 读取。
        /// </summary>
        public HashSet<string> CurrentlyDetectedIds { get; private set; } = new HashSet<string>();

        /// <summary>
        /// 最后一次 BuildSceneObjectsBlock() 中处于交互范围内的物件 ID。
        /// 供 TinaTimeline.CheckIntentProximity() 读取。
        /// </summary>
        public HashSet<string> CurrentlyInInteractRange { get; private set; } = new HashSet<string>();

        #endregion

        #region Dependencies (injected by TinaAgent)

        private PromptEngine _promptEngine;

        // --- Prompt ---
        private Func<string> _rawPromptProvider;
        private Func<List<KeywordActionEntry>> _keywordActionsProvider;
        private Func<List<ToolDefinition>> _toolDefinitionsProvider;

        // --- Environment ---
        private Func<List<AgentContextEntry>> _contextEntriesProvider;
        private Func<string> _contextBuilderProvider;

        // --- Scene Perception ---
        private Transform _agentTransform;
        private Func<Transform> _obsBoxProvider;
        private Func<Transform> _interBoxProvider;
        private Func<LayerMask> _sceneObjLayerProvider;
        private Func<LayerMask> _obstacleLayerProvider;
        private Func<bool> _requireCameraViewProvider;
        private Func<Camera> _perceptionCameraProvider;

        // --- Timeline ---
        private Func<TinaTimeline> _timelineProvider;

        // --- Perception Cache ---
        private Vector3 _obsHalfExtents;
        private Vector3 _obsCenter;
        private Vector3 _interHalfExtents;
        private Vector3 _interCenter;

        #endregion

        #region Initialization

        /// <summary>
        /// 由 TinaAgent.Awake() 调用，注入所有依赖。
        /// </summary>
        public void Initialize(
            Transform agentTransform,
            Func<string> rawPromptProvider,
            Func<List<KeywordActionEntry>> keywordActionsProvider,
            Func<List<ToolDefinition>> toolDefinitionsProvider,
            Func<List<AgentContextEntry>> contextEntriesProvider,
            Func<string> contextBuilderProvider,
            Func<Transform> obsBoxProvider,
            Func<Transform> interBoxProvider,
            Func<LayerMask> sceneObjLayerProvider,
            Func<LayerMask> obstacleLayerProvider,
            Func<bool> requireCameraViewProvider,
            Func<Camera> perceptionCameraProvider,
            Func<TinaTimeline> timelineProvider = null)
        {
            _promptEngine = new PromptEngine();
            _agentTransform = agentTransform;
            _rawPromptProvider = rawPromptProvider;
            _keywordActionsProvider = keywordActionsProvider;
            _toolDefinitionsProvider = toolDefinitionsProvider;
            _contextEntriesProvider = contextEntriesProvider;
            _contextBuilderProvider = contextBuilderProvider;
            _obsBoxProvider = obsBoxProvider;
            _interBoxProvider = interBoxProvider;
            _sceneObjLayerProvider = sceneObjLayerProvider;
            _obstacleLayerProvider = obstacleLayerProvider;
            _requireCameraViewProvider = requireCameraViewProvider;
            _perceptionCameraProvider = perceptionCameraProvider;
            _timelineProvider = timelineProvider;
        }

        #endregion

        #region Public API

        /// <summary>
        /// 重置对话：清空消息列表，插入新的 system prompt。
        /// </summary>
        public void ResetConversation()
        {
            Messages.Clear();
            Messages.Add(new LLMMessage("system", GetEffectivePrompt()));
        }

        /// <summary>
        /// 注册自定义占位符到 PromptEngine。
        /// </summary>
        public void RegisterPlaceholder(string key, string value)
        {
            _promptEngine?.RegisterPlaceholder(key, value);
        }

        /// <summary>
        /// 重新计算 system prompt 并替换第一条 system 消息。
        /// </summary>
        public void UpdateSystemMessage()
        {
            var prompt = GetEffectivePrompt();
            if (Messages.Count > 0 && Messages[0].role == "system")
                Messages[0].content = prompt;
            else
                Messages.Insert(0, new LLMMessage("system", prompt));
        }

        /// <summary>
        /// 构建条件组的 user 消息文本。
        /// </summary>
        public string BuildConditionGroupMessage(AgentConditionGroup group)
        {
            var lines = new System.Text.StringBuilder();
            lines.AppendLine($"[系统通知] 条件组: {group.name}");
            foreach (var cond in group.conditions)
            {
                var (ok, msg) = cond.Evaluate();
                lines.AppendLine($"  {(ok ? "✅" : "❌")} {cond.name}{(string.IsNullOrEmpty(msg) ? "" : $" - {msg}")}");
            }
            return lines.ToString();
        }

        /// <summary>
        /// 构建完整的 system prompt（填充所有占位符）。
        /// </summary>
        public string GetEffectivePrompt()
        {
            string rawPrompt = _rawPromptProvider?.Invoke() ?? "";
            _promptEngine.RegisterPlaceholder("ENVIRONMENT", GetEnvironmentBlock());
            _promptEngine.RegisterPlaceholder("SCENE_OBJECTS", BuildSceneObjectsBlock());
            _promptEngine.RegisterPlaceholder("TIMELINE", BuildTimelineBlock());
            _promptEngine.RegisterPlaceholder("KEYWORD_ACTIONS", PromptEngine.BuildKeywordActionsBlock(_keywordActionsProvider?.Invoke()));
            _promptEngine.RegisterPlaceholder("TOOLS", PromptEngine.BuildToolsBlock(_toolDefinitionsProvider?.Invoke()));
            return _promptEngine.Render(rawPrompt);
        }

        private string BuildTimelineBlock()
        {
            var timeline = _timelineProvider?.Invoke();
            return timeline != null ? timeline.BuildTimelineBlock() : "";
        }

        #endregion

        #region Environment Block

        private string GetEnvironmentBlock()
        {
            var sb = new System.Text.StringBuilder();
            var entries = _contextEntriesProvider?.Invoke();
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    try
                    {
                        string val = entry.Evaluate();
                        if (!string.IsNullOrEmpty(val))
                        {
                            if (sb.Length > 0) sb.AppendLine();
                            sb.Append(val);
                        }
                    }
                    catch (Exception e)
                    {
                        TinaLogger.Warn($"环境注入 '{entry.name}' 失败: {e.Message}");
                    }
                }
            }

            var builder = _contextBuilderProvider;
            if (builder != null)
            {
                try
                {
                    string val = builder.Invoke();
                    if (!string.IsNullOrEmpty(val))
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append(val);
                    }
                }
                catch (Exception e)
                {
                    TinaLogger.Warn($"contextBuilder 失败: {e.Message}");
                }
            }

            return sb.ToString();
        }

        #endregion

        #region Scene Perception

        private Transform ObservationBox => _obsBoxProvider?.Invoke();
        private Transform InteractionBox => _interBoxProvider?.Invoke();
        private LayerMask SceneObjectLayer => _sceneObjLayerProvider?.Invoke() ?? -1;
        private LayerMask ObstacleLayer => _obstacleLayerProvider?.Invoke() ?? -1;
        private bool RequireCameraView => _requireCameraViewProvider?.Invoke() ?? true;
        private Camera PerceptionCamera => _perceptionCameraProvider?.Invoke();

        private void CacheBoxData()
        {
            var obsBox = ObservationBox;
            if (obsBox != null)
            {
                _obsHalfExtents = obsBox.lossyScale * 0.5f;
                _obsCenter = obsBox.position;
            }
            else
            {
                _obsHalfExtents = Vector3.zero;
                _obsCenter = _agentTransform.position;
            }

            var interBox = InteractionBox;
            if (interBox != null)
            {
                _interHalfExtents = interBox.lossyScale * 0.5f;
                _interCenter = interBox.position;
            }
            else
            {
                _interHalfExtents = Vector3.zero;
                _interCenter = _agentTransform.position;
            }
        }

        private bool IsBlockedByObstacle(TinaSceneObject obj)
        {
            LayerMask obsLayer = ObstacleLayer;
            if (obsLayer == 0 || obsLayer == -1) return false;

            Vector3 origin = _agentTransform.position;
            Vector3 dir = (obj.transform.position - origin).normalized;
            float dist = Vector3.Distance(origin, obj.transform.position);

            if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, obsLayer))
            {
                if (hit.transform != obj.transform && !hit.transform.IsChildOf(obj.transform))
                    return true;
            }
            return false;
        }

        private bool IsInCameraView(TinaSceneObject obj)
        {
            Camera cam = PerceptionCamera;
            if (cam == null) cam = Camera.main;
            if (cam == null) return false;

            Vector3 vp = cam.WorldToViewportPoint(obj.transform.position);
            return vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
        }

        private bool TryAddToDetected(List<TinaSceneObject> detected, HashSet<string> processed, TinaSceneObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(obj.ObjectId)) return false;
            if (!processed.Add(obj.ObjectId)) return false;
            if (IsBlockedByObstacle(obj)) return false;
            detected.Add(obj);
            return true;
        }

        public string BuildSceneObjectsBlock()
        {
            TinaSceneRegistry.EnsureExists();
            var reg = TinaSceneRegistry.Instance;
            if (reg == null) { TinaLogger.Warn("[SceneObjects] Registry is null"); return ""; }

            var allObjects = reg.GetAllObjects();
            TinaLogger.Info($"[SceneObjects] Registry has {allObjects.Count} total objects");

            var detected = new List<TinaSceneObject>();
            var processed = new HashSet<string>();

            // ====== Phase 1: 感知范围 (OverlapBox) ======
            CacheBoxData();
            var obsBox = ObservationBox;
            if (_obsHalfExtents != Vector3.zero && obsBox != null)
            {
                Quaternion obsRot = obsBox.rotation;
                Collider[] hits = Physics.OverlapBox(_obsCenter, _obsHalfExtents, obsRot, SceneObjectLayer);
                TinaLogger.Info($"[SceneObjects] OverlapBox hit {hits.Length} colliders");
                foreach (Collider col in hits)
                {
                    var obj = col.GetComponentInParent<TinaSceneObject>();
                    if (obj != null)
                        TinaLogger.Info($"[SceneObjects]   → {obj.ObjectId}: {obj.displayName}");
                    TryAddToDetected(detected, processed, obj);
                }
            }
            else
            {
                TinaLogger.Warn("[SceneObjects] observationBox is null or zero-size — Phase 1 skipped");
            }

            // ====== Phase 2: 相机视野 (并集) ======
            if (RequireCameraView)
            {
                Camera cam = PerceptionCamera;
                if (cam == null) cam = Camera.main;
                if (cam != null)
                {
                    foreach (var obj in allObjects)
                    {
                        if (obj == null) continue;
                        if (processed.Contains(obj.ObjectId)) continue;
                        if (IsInCameraView(obj))
                            TryAddToDetected(detected, processed, obj);
                    }
                }
            }
            else
            {
                // 兜底：observationBox 为空且 requireInCameraView 关闭时，返回所有注册物件
                if (obsBox == null)
                {
                    TinaLogger.Info("[SceneObjects] Fallback: returning all objects (no obsBox, no camera filter)");
                    foreach (var obj in allObjects)
                    {
                        if (obj == null) continue;
                        TryAddToDetected(detected, processed, obj);
                    }
                }
            }

            TinaLogger.Info($"[SceneObjects] Final detected count: {detected.Count}");

            // 暴露检测结果供 Timeline 读取
            CurrentlyDetectedIds = new HashSet<string>(processed);
            CurrentlyInInteractRange = new HashSet<string>();

            if (detected.Count == 0) return "";

            Transform origin = _agentTransform;
            detected.Sort((a, b) =>
            {
                float dA = Vector3.Distance(origin.position, a.transform.position);
                float dB = Vector3.Distance(origin.position, b.transform.position);
                return dA.CompareTo(dB);
            });

            var sb = new System.Text.StringBuilder();
            foreach (var obj in detected)
            {
                bool inInteractRange;
                var interBox = InteractionBox;
                if (_interHalfExtents == Vector3.zero || interBox == null)
                {
                    inInteractRange = false;
                }
                else
                {
                    Vector3 localPos = interBox.InverseTransformPoint(obj.transform.position);
                    inInteractRange = Mathf.Abs(localPos.x) <= _interHalfExtents.x &&
                                      Mathf.Abs(localPos.y) <= _interHalfExtents.y &&
                                      Mathf.Abs(localPos.z) <= _interHalfExtents.z;
                }
                if (inInteractRange)
                    CurrentlyInInteractRange.Add(obj.ObjectId);

                var actions = obj.interactable && obj.actions.Count > 0 && inInteractRange
                    ? $" | 可: {string.Join(", ", obj.actions.ConvertAll(a => a.actionName))}" : "";
                sb.AppendLine($"  {obj.ObjectId}: {obj.GetContextText(origin)}{actions}");
            }
            return sb.ToString().TrimEnd();
        }

        #endregion
    }
}