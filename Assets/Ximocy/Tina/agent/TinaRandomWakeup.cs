using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 随机唤醒组件 — 挂在与 TinaAgent 同 GameObject 上。
    /// 在设定时间范围内随机倒计时，到时自动调用 TinaAgent.FireTrigger()。
    /// 适合让 AI 自主说话的场景（如 NPC 闲聊）。
    /// </summary>
    public class TinaRandomWakeup : MonoBehaviour
    {
        [Header("Time Range")]
        [Tooltip("最小间隔（秒）")]
        [SerializeField] private float minInterval = 20f;

        [Tooltip("最大间隔（秒）")]
        [SerializeField] private float maxInterval = 40f;

        [Header("Trigger")]
        [Tooltip("触发事件名，传递给 TinaAgent.FireTrigger(eventName, message)")]
        [SerializeField] private string triggerName = "random_wakeup";

        [Tooltip("触发消息内容（留空则使用 triggerName）。可用 {time} 占位符替换为当前时间。")]
        [SerializeField] private string triggerMessage = "";

        [Header("Behavior")]
        [Tooltip("是否在 Start 时立即触发一次，还是等第一次倒计时")]
        [SerializeField] private bool triggerOnStart = false;

        [Tooltip("是否激活自动唤醒")]
        [SerializeField] private bool autoWakeup = true;

        [Header("Debug")]
        [SerializeField] private bool verboseLog = false;

        private float _countdown;
        private TinaAgent _agent;

        void Start()
        {
            _agent = GetComponent<TinaAgent>();

            if (triggerOnStart)
            {
                Fire();
            }

            RollNewInterval();
        }

        void Update()
        {
            if (!autoWakeup || _agent == null) return;

            _countdown -= Time.deltaTime;
            if (_countdown <= 0f)
            {
                Fire();
                RollNewInterval();
            }
        }

        private void Fire()
        {
            if (_agent == null)
            {
                Debug.LogWarning("[TinaRandomWakeup] 未找到同 GameObject 上的 TinaAgent 组件。");
                return;
            }

            string message = string.IsNullOrEmpty(triggerMessage) ? triggerName : triggerMessage;
            message = message.Replace("{time}", System.DateTime.Now.ToString("HH:mm"));

            if (verboseLog)
                Debug.Log($"[TinaRandomWakeup] 触发: {triggerName} — {message}");

            _agent.FireTrigger(triggerName, message);
        }

        private void RollNewInterval()
        {
            _countdown = Random.Range(minInterval, maxInterval);

            if (verboseLog)
                Debug.Log($"[TinaRandomWakeup] 下次触发: {_countdown:F1}s 后");
        }

        /// <summary>
        /// 外部可调用：手动立即唤醒一次（不影响倒计时）
        /// </summary>
        public void WakeNow()
        {
            Fire();
        }

        /// <summary>
        /// 外部可调用：重置倒计时
        /// </summary>
        public void ResetTimer()
        {
            RollNewInterval();
        }
    }
}