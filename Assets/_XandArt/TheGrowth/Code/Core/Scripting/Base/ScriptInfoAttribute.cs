using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Категория и описание команды, условия или эвалуатора для каталога: списки редактора скриптов, справка. Одно на класс,
    /// общее для всех его шаблонов <see cref="ScriptAttribute"/>. Описание - на русском, для того, кто собирает скрипт: что
    /// узел делает и что важно знать, одна-две фразы. Пустой текст здесь не проверяется: исключение в атрибуте остановило бы
    /// разбор всех скриптов; пропуски находит тест каталога.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class ScriptInfoAttribute : Attribute
    {
        // Константа ScriptCategory
        public string Category { get; }

        public string Description { get; }

        public ScriptInfoAttribute(string category, string description)
        {
            Category = category;
            Description = description;
        }
    }
}
