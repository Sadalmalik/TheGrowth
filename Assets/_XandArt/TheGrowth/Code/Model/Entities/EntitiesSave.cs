using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace TheGrowth.Model.Entities
{
    // DTO секции entities (EntityRegistry). Имена полей - ключи JSON: переименование поля - миграция
    public sealed class EntitiesSave
    {
        // Следующий InstanceId (счетчик сессии)
        public int NextId = 1;

        // Карты, объекты механики и объекты сцены по возрастанию ID; модификаторы - внутри владельца
        public List<EntitySave> Entities = new List<EntitySave>();
    }

    /// <summary>
    /// Сущность в сейве: <c>InstanceId</c>, ID конфига, явно заданные переменные, состояния компонентов по ключу компонента
    /// (не по имени типа), модификаторы по порядку. Место карты - в секции <c>slots</c>.
    /// </summary>
    public sealed class EntitySave
    {
        public int Id;

        public string Model;

        // Явно заданные переменные { имя: значение }; нет - null
        public Dictionary<string, JToken> Variables;

        // Состояния компонентов { ключ: DTO }; нет - null
        public Dictionary<string, JToken> Components;

        // Модификаторы по порядку; нет - null
        public List<EntitySave> Modifiers;
    }
}
