namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// Система сессии с секцией сейва. Сессия при создании вызывает <see cref="Read"/> у всех систем по
    /// <see cref="LoadOrder"/> (после <c>Init</c>, до <c>ISessionReady</c>), при записи собирает <see cref="Write"/>.
    /// Сохранение - только в точке сохранения (<c>GameFlow.CanSave</c>): Dirty-флагов и своих разрешений нет.
    /// Не наследует <c>ISharedInterface</c>: иначе контейнер регистрировал бы его ключом и вторая система дала бы конфликт.
    /// </summary>
    public interface ISaveable
    {
        // Стабильный ключ секции (cards, slots, ...), см. SaveSection.IsValidKey
        string SaveKey { get; }

        // Текущая версия схемы секции; старые версии приводятся миграциями
        int SaveVersion { get; }

        // Порядок чтения: меньше - раньше (cards раньше slots); при равных - порядок регистрации
        int LoadOrder { get; }

        // DTO секции: только примитивы, ID и вложенные DTO, без ссылок на runtime-объекты
        object Write();

        // Прочитать секцию; null - секции нет (новая игра или система новее сейва), значения по умолчанию
        void Read(SaveSection section);
    }
}
