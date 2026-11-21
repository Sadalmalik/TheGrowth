using System.Collections.Generic;
using TheGrowth.Architecture.IOC;

namespace TheGrowth.Core.Entities
{
    /// <summary>
    /// Реестр экземпляров сущностей сессии (реализация - система сессии Model): поиск по <see cref="Entity.InstanceId"/>,
    /// жизнь сущности, модификаторы на владельце. Единственный источник этих данных: <see cref="Entity"/> только читает их через
    /// интерфейс, поэтому изменить их в обход реестра нельзя.
    /// </summary>
    public interface IEntityRegistry : ISharedInterface
    {
        bool TryGet(int instanceId, out Entity entity);

        // Сущность создана этим реестром и не уничтожена
        bool Contains(Entity entity);

        // Владелец модификатора; не модификатор или уничтожено - null
        Entity GetOwner(Entity entity);

        // Модификаторы сущности по порядку; нет - пустой список
        IReadOnlyList<Entity> GetModifiers(Entity entity);
    }
}
