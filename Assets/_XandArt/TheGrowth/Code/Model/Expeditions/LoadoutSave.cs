using System.Collections.Generic;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// DTO секции <c>loadout</c> (<see cref="LoadoutSystem"/>): <c>InstanceId</c> карты героя и карт способностей по позициям руки
    /// (<c>null</c> - позиция пуста), ID локации (<c>null</c> - не выбрана). Имена полей - ключи JSON: переименование поля - миграция.
    /// </summary>
    public sealed class LoadoutSave
    {
        public int? Hero;

        public List<int?> Hand = new List<int?>();

        public string Location;
    }
}
