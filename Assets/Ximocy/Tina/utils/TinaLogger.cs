using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// Tina 框架统一日志工具。
    /// 所有组件通过此类输出日志，方便统一开关和控制详细程度。
    /// </summary>
    public static class TinaLogger
    {
        /// <summary>
        /// 总开关。设为 false 可关闭所有 Tina 日志
        /// </summary>
        public static bool Enabled = true;

        /// <summary>
        /// 详细模式。开启后输出每个流式 chunk 的内容
        /// </summary>
        public static bool Verbose = false;

        public static void Info(string msg)
        {
            if (Enabled) Debug.Log(msg);
        }

        public static void Warn(string msg)
        {
            if (Enabled) Debug.LogWarning(msg);
        }

        public static void Error(string msg)
        {
            Debug.LogError(msg); // Error 不受 Enabled 开关影响
        }

        /// <summary>
        /// 详细日志（仅在 Verbose = true 时输出）
        /// </summary>
        public static void Verb(string msg)
        {
            if (Verbose) Debug.Log(msg);
        }
    }
}