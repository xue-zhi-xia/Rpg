using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ximocy.Tina
{
    [Serializable]
    public class StreamChunkHandlerEntry
    {
        public MonoBehaviour component;
        public string methodName;
        [NonSerialized] private System.Reflection.MethodInfo _cachedMethod;
        [NonSerialized] private MonoBehaviour _cachedComponent;
        public void Invoke(StreamChunk chunk)
        {
            if (component == null || string.IsNullOrEmpty(methodName)) return;
            if (_cachedMethod == null || _cachedComponent != component)
            {
                _cachedComponent = component;
                _cachedMethod = component.GetType().GetMethod(methodName,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
            }
            if (_cachedMethod == null) return;
            _cachedMethod.Invoke(component, new object[] { chunk });
        }
    }

    /// <summary>
    /// express_intent 工具触发的玩家决策提案。UI 层可监听 OnIntentProposed 事件来弹窗询问。
    /// </summary>
    public class IntentProposal
    {
        public string objectId;
        public string objectDisplayName;
        public string intentDescription;
        public float urgencySeconds;
    }

    public class TinaAgent : MonoBehaviour
    {
        #region Inspector Fields

        [Header("LLM 配置")]
        [Tooltip("可选：手动拖入场景中的 TinaLLMGlobal。若为空则自动查找或创建。")]
        [SerializeField] private TinaLLMGlobal externalGlobal;

        [Header("System Prompt")]
        [SerializeField] private PromptSource promptSource = PromptSource.Text;
        [SerializeField] [TextArea(3, 10)] private string systemPrompt = "你是一个智能游戏AI助手。";
        [SerializeField] private TextAsset promptFile;

        [Header("环境信息注入")]
        [SerializeField] private List<AgentContextEntry> contextEntries = new List<AgentContextEntry>();
        public Func<string> contextBuilder;

        [Header("流式输出处理器")]
        [SerializeField] private List<StreamChunkHandlerEntry> streamChunkHandlers = new List<StreamChunkHandlerEntry>();

        [Header("行为 (Action)")]
        [SerializeField] private List<AgentToolEntry> toolEntries = new List<AgentToolEntry>();

        [Header("条件组 (轮询)")]
        [SerializeField] private List<AgentConditionGroup> conditionGroups = new List<AgentConditionGroup>();

        [Header("关键词动作")]
        [SerializeField] private List<KeywordActionEntry> keywordActions = new List<KeywordActionEntry>();

        [Header("Scene Perception")]
        [Tooltip("观察范围检测盒（子物体 Cube，默认不激活）。TinaSceneObject 进入此盒则自动注入 AI 上下文。支持非均匀缩放。")]
        [SerializeField] private Transform observationBox;

        [Tooltip("交互范围检测盒（子物体 Cube，默认不激活）。物件进入此盒范围才可以 interact_with_object。支持非均匀缩放。")]
        [SerializeField] private Transform interactionBox;

        [Tooltip("TinaSceneObject 所在的 Layer")]
        [SerializeField] private LayerMask sceneObjectLayer = -1;

        [Tooltip("阻挡物的 Layer（用于视线检测，墙后物件不被感知）")]
        [SerializeField] private LayerMask perceptionObstacleLayer = -1;

        [Tooltip("是否需要物件在相机视锥体内（玩家看见 = 角色感知）")]
        [SerializeField] private bool requireInCameraView = true;

        [Tooltip("用于视锥体检测的相机（不填则用 Camera.main）")]
        [SerializeField] private Camera perceptionCamera;

        [Header("Debug")]
        [SerializeField] private bool showPerceptionGizmos = true;
        [SerializeField] private Color obsBoxColor = new Color(0f, 0.5f, 1f, 0.15f);
        [SerializeField] private Color interBoxColor = new Color(1f, 0.8f, 0f, 0.2f);

        [Header("运行控制")]
        [SerializeField] private UpdateMode updateMode = UpdateMode.Manual;
        [SerializeField] private float timerInterval = 2f;
        [SerializeField] private int maxIterations = 10;
        [SerializeField] private float temperature = 1.0f;
        [SerializeField] private int maxTokens = 4096;
        private float _timerAccumulator;

        #endregion

        #region Runtime State

        private TinaContextManager _ctx;
        public List<LLMMessage> Messages => _ctx?.Messages;
        public bool IsRunning { get; private set; }
        public string LastResponse { get; private set; }
        public int TotalTokens { get; private set; }
        private int _iterationCount;
        private AgentConditionGroup _pendingConditionGroup;
        private List<System.Reflection.MethodInfo> _streamChunkHandlers;
        private List<object> _streamChunkTargets;
        private string _keywordBuffer = "";

        /// <summary> 同 GameObject 上的 TinaTimeline 组件（自动查找）。 </summary>
        public TinaTimeline Timeline { get; private set; }

        /// <summary> 最近一次场景感知中检测到的物件 ID（供 Timeline 读取）。 </summary>
        public HashSet<string> RecentlyDetectedIds => _ctx?.CurrentlyDetectedIds;

        /// <summary> 最近一次场景感知中处于交互范围内的物件 ID（供 Timeline 读取）。 </summary>
        public HashSet<string> RecentlyInInteractRange => _ctx?.CurrentlyInInteractRange;

        public event Action<string> OnResponse;
        public event Action<List<ToolCall>, Dictionary<string, string>> OnToolExecuted;
        public event Action<string> OnError;
        [NonSerialized] private List<ToolDefinition> _toolDefinitions;

        /// <summary> 当 AI 调用 express_intent 时触发，UI 可监听此事件弹出决策选项。 </summary>
        public event Action<IntentProposal> OnIntentProposed;

        /// <summary> 当前等待玩家回应的提案。 </summary>
        [NonSerialized] private IntentProposal _pendingProposal;

        /// <summary>
        /// 触发意图提案暂停。由 ToolInvoker 调用，不应直接从外部调用。
        /// </summary>
        internal bool FireIntentProposal(IntentProposal proposal)
        {
            if (OnIntentProposed == null) return false;
            _pendingProposal = proposal;
            OnIntentProposed.Invoke(proposal);
            return true;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (externalGlobal != null)
                TinaLLMGlobal.OverrideInstance(externalGlobal);
            else
                TinaLLMGlobal.EnsureExists();

            Timeline = GetComponent<TinaTimeline>();
            RefreshTools();
            FindStreamChunkHandlers();

            _ctx = new TinaContextManager();
            _ctx.Initialize(
                agentTransform: transform,
                rawPromptProvider: () => promptSource == PromptSource.File && promptFile != null ? promptFile.text : systemPrompt,
                keywordActionsProvider: () => keywordActions,
                toolDefinitionsProvider: () => _toolDefinitions,
                contextEntriesProvider: () => contextEntries,
                contextBuilderProvider: () => contextBuilder?.Invoke(),
                obsBoxProvider: () => observationBox,
                interBoxProvider: () => interactionBox,
                sceneObjLayerProvider: () => sceneObjectLayer,
                obstacleLayerProvider: () => perceptionObstacleLayer,
                requireCameraViewProvider: () => requireInCameraView,
                perceptionCameraProvider: () => perceptionCamera,
                timelineProvider: () => Timeline
            );
        }

        private void FindStreamChunkHandlers()
        {
            _streamChunkHandlers = new List<System.Reflection.MethodInfo>();
            _streamChunkTargets = new List<object>();
            var seen = new HashSet<MonoBehaviour>();
            foreach (var mb in GetComponentsInChildren<MonoBehaviour>())
            { if (seen.Add(mb)) TryAddHandler(mb); }
            foreach (var mb in GetComponentsInParent<MonoBehaviour>())
            { if (seen.Add(mb)) TryAddHandler(mb); }
        }

        private void TryAddHandler(MonoBehaviour mb)
        {
            var method = mb.GetType().GetMethod("OnTinaStreamChunk",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            if (method != null && method.GetParameters().Length == 1 &&
                method.GetParameters()[0].ParameterType == typeof(StreamChunk))
            {
                _streamChunkHandlers.Add(method);
                _streamChunkTargets.Add(mb);
            }
        }

        private void Start()
        {
            _ctx?.ResetConversation();
        }

        private void Update()
        {
            if (updateMode == UpdateMode.Update) EvaluateAndRun();
            else if (updateMode == UpdateMode.Timer)
            {
                _timerAccumulator += Time.deltaTime;
                if (_timerAccumulator >= timerInterval)
                { _timerAccumulator = 0f; EvaluateAndRun(); }
            }
        }

        private void FixedUpdate()
        { if (updateMode == UpdateMode.FixedUpdate) EvaluateAndRun(); }

        #endregion

        #region Public API

        public void Run() { TryStartRun(null, null); }
        public void RunWithInput(string userInput) { _ctx?.Messages.Add(new LLMMessage("user", userInput)); Run(); }

        public void FireTrigger(string eventName, string eventMessage)
        {
            if (string.IsNullOrEmpty(eventMessage)) eventMessage = eventName;
            if (IsRunning) { StopAllCoroutines(); IsRunning = false; }
            _pendingConditionGroup = null;
            var triggerMsg = $"[系统通知] {eventName}";
            if (!string.IsNullOrEmpty(eventMessage) && eventMessage != eventName)
                triggerMsg += $"\n{eventMessage}";
            _ctx?.Messages.Add(new LLMMessage("user", triggerMsg));
            _ctx?.UpdateSystemMessage();
            TryStartRun(null, null);
        }

        public void RefreshTools()
        {
            _toolDefinitions = new List<ToolDefinition>();
            foreach (var entry in toolEntries)
            { var def = entry.BuildToolDefinition(); if (def != null) _toolDefinitions.Add(def); }
            TinaSceneRegistry.EnsureExists();
            var reg = TinaSceneRegistry.Instance;
            if (reg != null)
            { var interactTool = reg.GetInteractTool(); if (interactTool != null) _toolDefinitions.Add(interactTool); }

            // express_intent — AI 表达意图、想去看看某物件
            _toolDefinitions.Add(new ToolDefinition
            {
                type = "function",
                function = new ToolFunctionDefinition
                {
                    name = "express_intent",
                    description = "表达一个意图或愿望。当你想去某处看看、想调查某个物件、或者期望在一段时间内完成某件事时使用。系统会在超时后提醒你。",
                    parameters = "{\"type\":\"object\",\"required\":[\"object_id\",\"intent_description\"],\"properties\":{" +
                        "\"object_id\":{\"type\":\"string\",\"description\":\"物件ID，如 Chair_01\"}," +
                        "\"intent_description\":{\"type\":\"string\",\"description\":\"你想做什么，如'想去看看'、'想调查'等\"}," +
                        "\"urgency_seconds\":{\"type\":\"number\",\"description\":\"可选，期望多长时间内完成（秒），不填则不催促\"}" +
                        "}}"
                }
            });
        }

        public void ResetConversation()
        {
            _keywordBuffer = "";
            _ctx?.ResetConversation();
            _iterationCount = 0;
        }

        public void RegisterPlaceholder(string key, string value)
        {
            _ctx?.RegisterPlaceholder(key, value);
        }

        /// <summary>
        /// 向 Agent 发送一条玩家消息（打断式）。
        /// 会中止当前对话，插入消息到队首，立即触发 AI 回复。
        /// </summary>
        public void SendMessageToAgent(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (IsRunning) { StopAllCoroutines(); IsRunning = false; }
            _pendingConditionGroup = null;
            _ctx?.Messages.Add(new LLMMessage("user", message));
            _ctx?.UpdateSystemMessage();
            TryStartRun(null, null);
        }

        /// <summary>
        /// 玩家对 AI 意图提案的回应。UI 应在 OnIntentProposed 事件后调用。
        /// accepted=true → 记录意图 + 启动超时检测 + 注入玩家同意消息。
        /// accepted=false → 记录拒绝 + 注入玩家拒绝/自定义消息。
        /// </summary>
        public void RespondToIntent(bool accepted, string playerMessage = null)
        {
            if (_pendingProposal == null) return;

            var proposal = _pendingProposal;
            _pendingProposal = null;

            string userMsg;
            if (accepted)
            {
                // 记录意图到 Timeline
                if (Timeline != null)
                    Timeline.RecordIntent(proposal.objectId, proposal.objectDisplayName,
                                          proposal.intentDescription, proposal.urgencySeconds);

                string extra = string.IsNullOrEmpty(playerMessage)
                    ? "" : $" — \"{playerMessage}\"";
                userMsg = $"[玩家回应: 好]{extra}";
            }
            else
            {
                // 作废但仍记录到 Timeline
                if (Timeline != null)
                    Timeline.RecordInteraction(proposal.objectId, proposal.objectDisplayName,
                                               "玩家", $"拒绝了意图: {proposal.intentDescription}");

                string extra = string.IsNullOrEmpty(playerMessage)
                    ? "" : $" — \"{playerMessage}\"";
                userMsg = $"[玩家回应: 不好]{extra}";
            }

            // 注入到对话，继续 Agent 循环
            _ctx?.Messages.Add(new LLMMessage("user", userMsg));
            _ctx?.UpdateSystemMessage();
            TryStartRun(null, null);
        }

        #endregion

        #region Condition Group Evaluation

        private void EvaluateAndRun()
        {
            if (conditionGroups.Count == 0) return;
            foreach (var group in conditionGroups)
            {
                if (group.conditions.Count == 0) continue;
                bool pass = group.mode == TriggerMode.AND
                    ? group.conditions.TrueForAll(c => c.Evaluate().triggered)
                    : group.conditions.Exists(c => c.Evaluate().triggered);
                if (!pass) continue;
                if (group.priority == TriggerPriority.Interrupt)
                { _pendingConditionGroup = null; TryStartRun(group, null); }
                else _pendingConditionGroup = group;
                return;
            }
        }

        private void TryStartRun(AgentConditionGroup conditionGroup, string triggerEventName)
        { StartCoroutine(RunAgent(conditionGroup, triggerEventName)); }

        #endregion

        #region Core Agent Loop

        private BaseAPI GetAPI()
        {
            var global = TinaLLMGlobal.Instance;
            if (global == null || global.API == null) { OnError?.Invoke("TinaLLMGlobal 未初始化"); return null; }
            return global.API;
        }

        private IEnumerator RunAgent(AgentConditionGroup conditionGroup, string triggerEventName)
        {
            if (IsRunning) yield break;
            var api = GetAPI(); if (api == null) yield break;
            IsRunning = true; _iterationCount = 0;
            foreach (var entry in contextEntries) entry.ResetOnce();
            _keywordBuffer = "";
            if (conditionGroup != null)
                _ctx?.Messages.Add(new LLMMessage("user", _ctx.BuildConditionGroupMessage(conditionGroup)));
            _ctx?.UpdateSystemMessage();

            while (maxIterations == 0 || _iterationCount < maxIterations)
            {
                bool toolCalled = false, loopDone = false; string assistantContent = "";
                yield return api.StreamPredict(
                    _ctx.Messages,
                    onChunk: chunk =>
                    {
                        var displayChunk = new StreamChunk { role = chunk.role, content = StripHiddenKeywords(chunk.content), reasoning_content = chunk.reasoning_content, tool_name = chunk.tool_name, tool_arguments = chunk.tool_arguments, tool_index = chunk.tool_index };
                        if (!string.IsNullOrEmpty(displayChunk.content)) InvokeStreamChunkHandlers(displayChunk);
                        if (!string.IsNullOrEmpty(chunk.content)) assistantContent += chunk.content;
                    },
                    onComplete: final =>
                    {
                        if (final.tool_calls != null && final.tool_calls.Count > 0) { toolCalled = true; HandleToolCalls(final); }
                        else
                        {
                            LastResponse = assistantContent;
                            if (!string.IsNullOrWhiteSpace(LastResponse))
                                _ctx?.Messages.Add(new LLMMessage("assistant", LastResponse));
                            CheckKeywordActions(LastResponse);
                            var flushContent = FlushKeywordBuffer();
                            if (!string.IsNullOrEmpty(flushContent))
                                InvokeStreamChunkHandlers(new StreamChunk { role = "assistant", content = flushContent });
                            if (final.total_tokens.HasValue) TotalTokens += final.total_tokens.Value;
                            loopDone = true;
                        }
                    },
                    onError: err => { TinaLogger.Error($"Agent LLM 错误: {err}"); OnError?.Invoke(err); loopDone = true; },
                    tools: _toolDefinitions, temperature: temperature, maxTokens: maxTokens
                );
                if (loopDone) break;
                if (toolCalled) _iterationCount++; else break;
            }
            IsRunning = false; OnResponse?.Invoke(LastResponse);
            TinaLogger.Info($"运行完成，迭代 {_iterationCount}，tokens: {TotalTokens}");
            if (_pendingConditionGroup != null) { var t = _pendingConditionGroup; _pendingConditionGroup = null; TryStartRun(t, null); }
        }

        private void HandleToolCalls(StreamChunk final)
        {
            _ctx?.Messages.Add(new LLMMessage("assistant", "") { tool_calls = final.tool_calls });
            var results = ToolInvoker.Invoke(final.tool_calls, toolEntries, this);
            foreach (var tc in final.tool_calls)
            {
                string resultContent = results.ContainsKey(tc.id) ? results[tc.id] : "执行失败：无结果";
                _ctx?.Messages.Add(new LLMMessage("tool", resultContent) { tool_call_id = tc.id, name = tc.function?.name });
            }
            OnToolExecuted?.Invoke(final.tool_calls, results);
        }

        private void CheckKeywordActions(string text)
        {
            if (string.IsNullOrEmpty(text) || keywordActions.Count == 0) return;
            foreach (var entry in keywordActions) { if (entry.Matches(text)) { TinaLogger.Info($"关键词动作触发: \"{entry.keyword}\""); entry.ExecuteAll(); } }
        }

        private string StripHiddenKeywords(string content)
        {
            if (string.IsNullOrEmpty(content)) return "";
            string fullText = _keywordBuffer + content; _keywordBuffer = "";
            int len = fullText.Length, pos = 0;
            var sb = new System.Text.StringBuilder();
            while (pos < len)
            {
                bool matched = false;
                foreach (var entry in keywordActions)
                {
                    if (entry.displayMode != KeywordDisplayMode.Hide || string.IsNullOrEmpty(entry.keyword)) continue;
                    string kw = entry.keyword; int kwLen = kw.Length;
                    if (pos + kwLen <= len && fullText.Substring(pos, kwLen) == kw) { pos += kwLen; matched = true; break; }
                }
                if (!matched && IsPrefixOfHiddenKeyword(fullText, pos, len)) { _keywordBuffer = fullText.Substring(pos); break; }
                if (!matched) { sb.Append(fullText[pos]); pos++; }
            }
            return sb.ToString();
        }

        private bool IsPrefixOfHiddenKeyword(string text, int pos, int len)
        {
            string suffix = text.Substring(pos);
            foreach (var entry in keywordActions) { if (entry.displayMode != KeywordDisplayMode.Hide || string.IsNullOrEmpty(entry.keyword)) continue; if (entry.keyword.StartsWith(suffix)) return true; }
            return false;
        }

        private string FlushKeywordBuffer() { if (string.IsNullOrEmpty(_keywordBuffer)) return ""; string result = _keywordBuffer; _keywordBuffer = ""; return result; }

        #endregion

        #region Stream Handlers

        private void InvokeStreamChunkHandlers(StreamChunk chunk)
        {
            for (int i = 0; i < _streamChunkHandlers.Count; i++)
            { try { _streamChunkHandlers[i].Invoke(_streamChunkTargets[i], new object[] { chunk }); } catch { } }
            foreach (var handler in streamChunkHandlers) { try { handler.Invoke(chunk); } catch { } }
        }

        #endregion

        #region Gizmo

        private void OnDrawGizmos()
        {
            if (!showPerceptionGizmos) return;

            if (observationBox != null && observationBox.lossyScale != Vector3.zero)
            {
                Gizmos.color = obsBoxColor;
                Gizmos.matrix = Matrix4x4.TRS(observationBox.position, observationBox.rotation, Vector3.one);
                Gizmos.DrawWireCube(Vector3.zero, observationBox.lossyScale);
                Gizmos.color = new Color(obsBoxColor.r, obsBoxColor.g, obsBoxColor.b, 0.08f);
                Gizmos.DrawCube(Vector3.zero, observationBox.lossyScale);
                Gizmos.matrix = Matrix4x4.identity;
            }

            if (interactionBox != null && interactionBox.lossyScale != Vector3.zero)
            {
                Gizmos.color = interBoxColor;
                Gizmos.matrix = Matrix4x4.TRS(interactionBox.position, interactionBox.rotation, Vector3.one);
                Gizmos.DrawWireCube(Vector3.zero, interactionBox.lossyScale);
                Gizmos.color = new Color(interBoxColor.r, interBoxColor.g, interBoxColor.b, 0.1f);
                Gizmos.DrawCube(Vector3.zero, interactionBox.lossyScale);
                Gizmos.matrix = Matrix4x4.identity;
            }
        }

        #endregion
    }
}