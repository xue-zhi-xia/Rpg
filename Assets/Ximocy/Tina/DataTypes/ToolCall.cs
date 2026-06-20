using System;

namespace Ximocy.Tina
{
    [Serializable]
    public class ToolCall
    {
        public int index;
        public string id;
        public string type;
        public ToolCallFunction function;
    }

    [Serializable]
    public class ToolCallFunction
    {
        public string name;
        public string arguments;
    }
}