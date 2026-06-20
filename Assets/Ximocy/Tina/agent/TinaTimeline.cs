using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 交互/意图时间线组件。
    /// 挂在与 TinaAgent 同 GameObject 上，记录玩家/AI 与场景物件的交互历史
    /// 以及 AI 表达的意图（express_intent），并在意图超时后非打断地提醒。
    /// </summary>
    public class TinaTimeline : MonoBehaviour
    {
        #region Inspector Fields

        [Header("Storage")]
        [Tooltip("最多保留多少条交互记录")]
        [SerializeField] private int maxEntries = 50;

        [Tooltip("交互记录保留时间（秒），超时自动清理")]
        [SerializeField] private float retentionTime = 600f;

        [Tooltip("意图超时提醒的触发事件名")]
        [SerializeField] private string intentReminderEventName = "intent_reminder";

        [Header("Debug")]
        [SerializeField] private bool verboseLog = false;

        #endregion

        #region Data Types

        /// <summary>
        /// 每物件的交互记录（per-objectId，每条物件只保留最新记录）。
        /// </summary>
        [Serializable]
        public class InteractionRecord
        {
            public string objectId;
            public string displayName;
            public float lastInteractTime;       // Time.time
            public int interactCount;
            public string lastInteractSource;    // "AI" / "玩家"
            public string lastInteractSummary;

            /// <summary> 当前是否有未完成的意图。 </summary>
            public IntentData intent;
        }

        /// <summary>
        /// AI 通过 express_intent 表达的意图，超时后触发提醒。
        /// </summary>
        [Serializable]
        public class IntentData
        {
            public string description;
            public float createdAt;              // Time.time
            public float deadlineTime;           // createdAt + urgencySeconds
            public bool reminderFired;
            public bool observedNotified;        // 物件进入观察范围时已提醒
            public bool inRangeNotified;         // 物件进入交互范围时已提醒
        }

        #endregion

        #region Runtime State

        private Dictionary<string, InteractionRecord> _entries = new Dictionary<string, InteractionRecord>();
        private TinaAgent _agent;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _agent = GetComponent<TinaAgent>();
        }

        private void Update()
        {
            CheckIntentProximity();
            CheckIntentDeadlines();
        }

        #endregion

        #region Public API

        /// <summary>
        /// 记录一次交互（玩家或 AI 操作了某物件）。
        /// 同一 objectId 多次调用会更新该记录（时间戳、次数、来源）。
        /// </summary>
        public void RecordInteraction(string objectId, string displayName, string source, string summary)
        {
            if (string.IsNullOrEmpty(objectId)) return;

            if (_entries.TryGetValue(objectId, out var record))
            {
                record.lastInteractTime = Time.time;
                record.interactCount++;
                record.lastInteractSource = source;
                record.lastInteractSummary = summary;

                // 如果该物件上有未完成的意图，标记为完成
                if (record.intent != null)
                {
                    if (verboseLog)
                        TinaLogger.Info($"[Timeline] 意图完成: {objectId} — {record.intent.description}");
                    record.intent = null;
                }
            }
            else
            {
                _entries[objectId] = new InteractionRecord
                {
                    objectId = objectId,
                    displayName = displayName,
                    lastInteractTime = Time.time,
                    interactCount = 1,
                    lastInteractSource = source,
                    lastInteractSummary = summary
                };
            }

            PruneIfNeeded();

            if (verboseLog)
                TinaLogger.Info($"[Timeline] 记录交互: {objectId} | {source} | {summary}");
        }

        /// <summary>
        /// 记录 AI 表达的意图（由 express_intent 工具调用）。
        /// </summary>
        public void RecordIntent(string objectId, string displayName, string intentDescription, float urgencySeconds)
        {
            if (string.IsNullOrEmpty(objectId)) return;

            if (!_entries.TryGetValue(objectId, out var record))
            {
                record = new InteractionRecord
                {
                    objectId = objectId,
                    displayName = displayName,
                    lastInteractTime = Time.time,
                    interactCount = 0,
                    lastInteractSource = "AI",
                    lastInteractSummary = $"表达了意图: {intentDescription}"
                };
                _entries[objectId] = record;
            }

            float deadlineTime = urgencySeconds > 0f ? Time.time + urgencySeconds : float.MaxValue;

            record.intent = new IntentData
            {
                description = intentDescription,
                createdAt = Time.time,
                deadlineTime = deadlineTime,
                reminderFired = false
            };

            if (verboseLog)
                TinaLogger.Info($"[Timeline] 记录意图: {objectId} — {intentDescription} (deadline: {urgencySeconds}s)");
        }

        /// <summary>
        /// 构建注入 system prompt 的时间线文本。
        /// </summary>
        public string BuildTimelineBlock()
        {
            CleanExpired();

            if (_entries.Count == 0) return "";

            var sb = new StringBuilder();
            foreach (var kv in _entries)
            {
                var rec = kv.Value;
                string timeAgo = FormatTimeAgo(rec.lastInteractTime);
                string name = string.IsNullOrEmpty(rec.displayName) ? rec.objectId : rec.displayName;
                string interactPart = rec.interactCount > 0
                    ? $"{timeAgo}{rec.lastInteractSource}交互过（共{rec.interactCount}次）"
                    : "";

                string intentPart = "";
                if (rec.intent != null && !rec.intent.reminderFired)
                {
                    string intentAgo = FormatTimeAgo(rec.intent.createdAt);
                    intentPart = $" | {intentAgo}说{rec.intent.description}（还没去）";
                }

                if (string.IsNullOrEmpty(interactPart) && string.IsNullOrEmpty(intentPart))
                    continue;

                sb.AppendLine($"  {name}: {interactPart}{intentPart}");
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// 获取交互记录数量（调试用）。
        /// </summary>
        public int Count => _entries.Count;

        /// <summary>
        /// 运行时获取具体物件的记录（调试用）。
        /// </summary>
        public InteractionRecord GetRecord(string objectId)
        {
            _entries.TryGetValue(objectId, out var rec);
            return rec;
        }

        #endregion

        #region Intent Proximity / Deadline Checking

        private void CheckIntentProximity()
        {
            if (_agent == null) return;

            var detected = _agent.RecentlyDetectedIds;
            var inRange = _agent.RecentlyInInteractRange;
            if (detected == null || inRange == null) return;

            foreach (var kv in _entries)
            {
                var rec = kv.Value;
                if (rec.intent == null) continue;
                if (rec.intent.reminderFired) continue;

                // 先检查交互范围（更具体）
                if (!rec.intent.inRangeNotified && inRange.Contains(rec.objectId))
                {
                    rec.intent.inRangeNotified = true;
                    rec.intent.observedNotified = true;

                    if (_agent.IsRunning) continue;

                    string name = string.IsNullOrEmpty(rec.displayName) ? rec.objectId : rec.displayName;
                    _agent.FireTrigger("intent_nearby",
                        $"到 {name} 旁边了！之前不是说{rec.intent.description}吗？");
                    break;
                }

                // 再检查观察范围
                if (!rec.intent.observedNotified && detected.Contains(rec.objectId))
                {
                    rec.intent.observedNotified = true;

                    if (_agent.IsRunning) continue;

                    string name = string.IsNullOrEmpty(rec.displayName) ? rec.objectId : rec.displayName;
                    _agent.FireTrigger("intent_observed",
                        $"{name} 就在附近！之前说{rec.intent.description}，我们过去看看？");
                    break;
                }
            }
        }

        private void CheckIntentDeadlines()
        {
            if (_agent == null) return;

            foreach (var kv in _entries)
            {
                var rec = kv.Value;
                if (rec.intent == null) continue;
                if (rec.intent.reminderFired) continue;
                if (rec.intent.deadlineTime > Time.time) continue;

                // 非打断：只在 Agent 空闲时才触发
                if (_agent.IsRunning) continue;

                string name = string.IsNullOrEmpty(rec.displayName) ? rec.objectId : rec.displayName;
                string timeAgo = FormatTimeAgo(rec.intent.createdAt);
                string message = $"提醒：你{timeAgo}前说{rec.intent.description} {name}";

                rec.intent.reminderFired = true;
                _agent.FireTrigger(intentReminderEventName, message);

                TinaLogger.Info($"[Timeline] 意图超时提醒: {rec.objectId} — {message}");
                break; // 一帧只触发一个提醒
            }
        }

        #endregion

        #region Maintenance

        private void CleanExpired()
        {
            var expired = new List<string>();
            foreach (var kv in _entries)
            {
                if (Time.time - kv.Value.lastInteractTime > retentionTime)
                    expired.Add(kv.Key);
            }
            foreach (var key in expired)
                _entries.Remove(key);
        }

        private void PruneIfNeeded()
        {
            if (_entries.Count <= maxEntries) return;

            // 按 lastInteractTime 排序，淘汰最旧的
            var sorted = new List<KeyValuePair<string, InteractionRecord>>(_entries);
            sorted.Sort((a, b) => a.Value.lastInteractTime.CompareTo(b.Value.lastInteractTime));

            int removeCount = _entries.Count - maxEntries;
            for (int i = 0; i < removeCount; i++)
                _entries.Remove(sorted[i].Key);

            if (verboseLog)
                TinaLogger.Info($"[Timeline] 裁剪了 {removeCount} 条旧记录");
        }

        private static string FormatTimeAgo(float timestamp)
        {
            float elapsed = Time.time - timestamp;
            if (elapsed < 60f) return $"{elapsed:F0}秒前";
            if (elapsed < 3600f) return $"{elapsed / 60f:F0}分钟前";
            return $"{elapsed / 3600f:F1}小时前";
        }

        #endregion
    }
}