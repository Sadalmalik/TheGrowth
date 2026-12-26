namespace TheGrowth.Core.Scripting
{
    // Где разрешена команда (кондишен, эвалуатор). Проверяется парсером по типу файла (ScriptFileKind)
    public enum CommandContext
    {
        // В любых файлах
        Any,

        // Только в диалогах (.dialog): реплики, выборы, сцена диалога
        DialogOnly,

        // Только вне диалогов (.script): перемещение карт, анимации
        GameplayOnly,
    }
}
