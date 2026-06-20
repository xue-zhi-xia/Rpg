using System.IO;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// 全局 LLM 配置单例。
    /// 场景中第一个 TinaAgent 会自动创建此对象（名称为 "TinaLLMGlobal"）。
    /// 后续所有 TinaAgent 共享同一个 BaseAPI 实例。
    /// 跨场景保留（DontDestroyOnLoad）。
    /// </summary>
    public class TinaLLMGlobal : MonoBehaviour
    {
        #region Inspector

        [Header("LLM 配置")]
        [SerializeField] private string apiKey;
        [SerializeField] private string baseUrl;
        [SerializeField] private string model;
        [SerializeField] private string configFile = "llm_config.json";
        [SerializeField] private float temperature = 1.0f;
        [SerializeField] private int maxInput = 8000;
        [SerializeField] private int timeout = 180;

        #endregion

        #region Singleton

        public static TinaLLMGlobal Instance { get; private set; }

        /// <summary>
        /// 共享的 BaseAPI 实例（懒加载，由第一个请求触发创建）
        /// </summary>
        public BaseAPI API { get; private set; }

        /// <summary>
        /// 确保场景中存在 TinaLLMGlobal 实例。
        /// 在 TinaAgent.Awake() 中调用。
        /// </summary>
        public static TinaLLMGlobal EnsureExists()
        {
            if (Instance != null) return Instance;

            Instance = FindObjectOfType<TinaLLMGlobal>();
            if (Instance != null) return Instance;

            var go = new GameObject("TinaLLMGlobal");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TinaLLMGlobal>();
            TinaLogger.Info("自动创建 TinaLLMGlobal 单例");
            return Instance;
        }

        /// <summary>
        /// 由 TinaAgent 调用：覆盖为手动指定的外部实例
        /// </summary>
        public static void OverrideInstance(TinaLLMGlobal external)
        {
            if (external == null) return;
            Instance = external;
        }

        #endregion

        #region Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadConfig();
            CreateAPI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        #endregion

        #region Config

        private void LoadConfig()
        {
            string configPath = null;

            string streamingPath = Path.Combine(Application.streamingAssetsPath, configFile);
            if (File.Exists(streamingPath))
            {
                configPath = streamingPath;
            }
            else
            {
                string dataPath = Path.Combine(Application.dataPath, configFile);
                if (File.Exists(dataPath))
                    configPath = dataPath;
            }

            if (configPath != null)
            {
                try
                {
                    string json = File.ReadAllText(configPath);
                    var config = JsonUtility.FromJson<LLMConfig>(json);
                    if (config != null)
                    {
                        if (string.IsNullOrEmpty(apiKey)) apiKey = config.api_key;
                        if (string.IsNullOrEmpty(baseUrl)) baseUrl = config.base_url;
                        if (string.IsNullOrEmpty(model)) model = config.model;
                        if (Mathf.Approximately(temperature, 1.0f) && config.temperature > 0)
                            temperature = config.temperature;
                        if (config.max_input > 0) maxInput = config.max_input;
                    }
                }
                catch (System.Exception e)
                {
                    TinaLogger.Warn($"读取配置文件失败 ({configPath}): {e.Message}");
                }
            }
            else
            {
                TinaLogger.Info($"未找到配置文件 '{configFile}'，将使用 Inspector 参数");
            }
        }

        private void CreateAPI()
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                TinaLogger.Error("TinaLLMGlobal 未配置 API Key！");
                return;
            }
            if (string.IsNullOrEmpty(baseUrl))
            {
                TinaLogger.Error("TinaLLMGlobal 未配置 Base URL！");
                return;
            }
            if (string.IsNullOrEmpty(model))
            {
                TinaLogger.Error("TinaLLMGlobal 未配置 Model！");
                return;
            }

            API = new BaseAPI(apiKey, baseUrl, model, temperature, maxInput, timeout);
            TinaLogger.Info($"BaseAPI 已创建 - {API}");
        }

        #endregion
    }
}