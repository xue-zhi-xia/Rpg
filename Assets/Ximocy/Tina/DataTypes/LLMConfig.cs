using System;

namespace Ximocy.Tina
{
    [Serializable]
    public class LLMConfig
    {
        public string api_key;
        public string base_url;
        public string model;
        public int max_input = 8000;
        public float temperature = 1.0f;
    }
}