namespace TheGrowth.EditorTools.Content
{
    // Кто вызывает секции файла скрипта: от этого зависят разрешенные секции и свойства
    public enum ScriptFileRole
    {
        // Только свои секции: общие скрипты, диалоги, скрипты шагов сюжета (игра их еще не исполняет, E09)
        Library,

        // Файл сущности: свойства и хуки
        Entity,

        // Game.script: только игровые события
        GameEvents,
    }
}
