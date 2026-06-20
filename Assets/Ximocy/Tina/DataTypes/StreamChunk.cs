using System.Collections.Generic;

namespace Ximocy.Tina
{
    public class StreamChunk
    {
        public string role = "assistant";
        public string content;
        public string reasoning_content;
        public string tool_name;
        public string tool_arguments;
        public int? tool_index;
        public List<ToolCall> tool_calls;
        public string id;
        public int? total_tokens;
    }
}