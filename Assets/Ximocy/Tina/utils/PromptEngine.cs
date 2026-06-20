using System.Collections.Generic;
using System.Text;

namespace Ximocy.Tina
{
    /// <summary>
    /// Jinja2 风格模板引擎。
    /// 使用 {{KEY}} 占位符语法，替换模板中的变量区域。
    /// 默认支持 {{ENVIRONMENT}}、{{KEYWORD_ACTIONS}}、{{TOOLS}} 等占位符。
    /// 开发者可通过 RegisterPlaceholder 注册自定义占位符。
    /// </summary>
    public class PromptEngine
    {
        private Dictionary<string, string> _placeholders = new Dictionary<string, string>();

        public PromptEngine()
        {
            // 默认占位符
            _placeholders["{{ENVIRONMENT}}"] = "";
            _placeholders["{{SCENE_OBJECTS}}"] = "";
            _placeholders["{{TIMELINE}}"] = "";
            _placeholders["{{KEYWORD_ACTIONS}}"] = "";
            _placeholders["{{TOOLS}}"] = "";
        }

        /// <summary>
        /// 注册或覆盖占位符值。
        /// key 不需要带 {{}}，引擎会自动包装。
        /// </summary>
        public void RegisterPlaceholder(string key, string value)
        {
            var wrappedKey = $"{{{{{key}}}}}";
            _placeholders[wrappedKey] = value ?? "";
        }

        /// <summary>
        /// 渲染模板：扫描模板文本，替换所有 {{KEY}} 占位符。
        /// </summary>
        public string Render(string template)
        {
            if (string.IsNullOrEmpty(template)) return template;

            var result = template;
            foreach (var kv in _placeholders)
                result = result.Replace(kv.Key, kv.Value);
            return result;
        }

        /// <summary>
        /// 根据关键词动作列表生成 AI 可读的自然语言描述块（注入 system prompt）。
        /// 使用 XML 标签 <keyword_actions> 包裹。
        /// - Contains: 当你说的话里面包括了"关键词"的时候会触发 描述
        /// - Exact:   当你说的话只有"关键词"的时候会触发 描述
        /// </summary>
        public static string BuildKeywordActionsBlock(List<KeywordActionEntry> entries)
        {
            if (entries == null || entries.Count == 0) return "";

            var sb = new StringBuilder();
            foreach (var entry in entries)
            {
                string desc = string.IsNullOrEmpty(entry.description)
                    ? $"执行 {entry.keyword} 相关动作"
                    : entry.description;

                if (entry.matchMode == KeywordMatchMode.Exact)
                    sb.AppendLine($"当你说的话只有\"{entry.keyword}\"的时候会触发 {desc}");
                else
                    sb.AppendLine($"当你说的话里面包括了\"{entry.keyword}\"的时候会触发 {desc}");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// 根据工具定义列表生成 AI 可读的描述块。
        /// 使用 XML 标签 <tools> 包裹。
        /// </summary>
        public static string BuildToolsBlock(List<ToolDefinition> tools)
        {
            if (tools == null || tools.Count == 0) return "";

            var sb = new StringBuilder();
            foreach (var tool in tools)
            {
                if (tool.function == null) continue;
                sb.AppendLine($"  <tool name=\"{tool.function.name}\">{tool.function.description}</tool>");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// 获取当前注册的占位符列表（用于调试和编辑器）。
        /// </summary>
        public IReadOnlyDictionary<string, string> GetPlaceholders() => _placeholders;
    }
}