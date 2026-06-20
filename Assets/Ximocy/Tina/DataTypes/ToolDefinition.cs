using System;

namespace Ximocy.Tina
{
    [Serializable]
    public class ToolDefinition
    {
        public string type = "function";
        public ToolFunctionDefinition function;
    }

    [Serializable]
    public class ToolFunctionDefinition
    {
        public string name;
        public string description;
        public object parameters;
    }
}