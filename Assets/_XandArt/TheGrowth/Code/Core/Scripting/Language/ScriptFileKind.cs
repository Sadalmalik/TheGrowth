namespace TheGrowth.Core.Scripting
{
    // Тип файла скрипта; определяет допустимые контексты команд (CommandContext)
    public enum ScriptFileKind
    {
        // .script - скрипты карт и общеигровые хуки
        Script,

        // .dialog - диалоги
        Dialog,
    }
}
