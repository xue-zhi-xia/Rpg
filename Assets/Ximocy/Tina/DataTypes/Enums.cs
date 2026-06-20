namespace Ximocy.Tina
{
    public enum UpdateMode
    {
        Update,
        FixedUpdate,
        Timer,
        Manual
    }

    public enum PromptSource
    {
        Text,
        File
    }

    public enum TriggerMode
    {
        AND,
        OR
    }

    public enum TriggerPriority
    {
        Interrupt,
        Queue
    }

    public enum KeywordMatchMode
    {
        Exact,
        Contains
    }

    public enum ContextUpdateMode
    {
        Once,
        Turn
    }

    public enum KeywordDisplayMode
    {
        Show,
        Hide
    }
}
