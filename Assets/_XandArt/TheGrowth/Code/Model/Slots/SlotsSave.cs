using System.Collections.Generic;

namespace TheGrowth.Model.Slots
{
    /// <summary>
    /// DTO секции <c>slots</c> (<see cref="SlotSystem"/>): какие слоты есть (инвентарь - всегда, слоты экспедиции - по её
    /// локации) и порядок сущностей в непустых слотах. Имена полей - ключи JSON: переименование поля - миграция.
    /// </summary>
    public sealed class SlotsSave
    {
        // ID локации активной экспедиции: по ее графу восстанавливаются слоты экспедиции; нет экспедиции - null
        public string Expedition;

        // InstanceId карты героя экспедиции; героя нет (или сейв старее поля) - null
        public int? Hero;

        // Непустые слоты в порядке создания
        public List<SlotSave> Slots = new List<SlotSave>();
    }

    // Содержимое слота: ID слота и InstanceId сущностей по порядку
    public sealed class SlotSave
    {
        public string Id;

        public List<int> Entities = new List<int>();
    }
}
