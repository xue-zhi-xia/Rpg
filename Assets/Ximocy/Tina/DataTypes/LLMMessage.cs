using System;
using System.Collections.Generic;

namespace Ximocy.Tina
{
    [Serializable]
    public class LLMMessage
    {
        public string role;
        public string content;

        [NonSerialized] public string name;
        [NonSerialized] public string tool_call_id;
        [NonSerialized] public List<ToolCall> tool_calls;

        public LLMMessage() { }

        public LLMMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }
}