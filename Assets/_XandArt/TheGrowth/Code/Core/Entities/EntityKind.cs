using System;

namespace TheGrowth.Core.Entities
{
    // Вид сущности: где она лежит. Задается конфигом (EntityModel.Kind)
    public enum EntityKind
    {
        // Карта: лежит в слоте (клетка поля, колода, рука, инвентарь)
        Card = 0,

        // Модификатор: на карте или объекте механики (по сути статус, своя вьюха); в слотах не лежит
        Modifier = 1,

        // Объект механики: в слоте связи поля (стена, телепорт)
        Mechanic = 2,

        // Объект сцены: персонаж или предмет, вьюхи стоят в сценах; одна сущность на конфиг, в слотах не лежит
        SceneObject = 3,
    }

    public static class EntityKinds
    {
        // Вид в сообщениях: card, modifier, mechanic, scene object
        public static string ToText(this EntityKind kind)
        {
            return kind switch
            {
                EntityKind.Card => "card",
                EntityKind.Modifier => "modifier",
                EntityKind.Mechanic => "mechanic",
                EntityKind.SceneObject => "scene object",
                _ => kind.ToString(),
            };
        }

        // Сущность этого вида всегда лежит в слоте
        public static bool IsInSlot(this EntityKind kind)
        {
            return kind is EntityKind.Card or EntityKind.Mechanic;
        }

        public static bool IsDefined(EntityKind kind)
        {
            return Enum.IsDefined(typeof(EntityKind), kind);
        }
    }
}
