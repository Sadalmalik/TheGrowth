using System;

namespace TheGrowth.Core.Entities
{
    /// <summary>
    /// Настройки компонента сущности - элемент списка <c>[SerializeReference]</c> конфига (<see cref="EntityModel"/>): данные
    /// конфига и создание поведения (<see cref="ComponentBehaviour"/>) для каждого экземпляра. Конкретный тип -
    /// <c>[Serializable]</c>, не абстрактный, с конструктором без параметров и ключом <see cref="ComponentKeyAttribute"/>.
    /// Типы объявляются в любом слое (визуал - Presentation): конфиг хранит их, не зная типа. Переименование класса -
    /// <c>[MovedFrom]</c>, иначе Unity теряет тип в конфигах.
    /// </summary>
    [Serializable]
    public abstract class ComponentSettings
    {
        // Ключ из ComponentKeyAttribute; атрибута нет - null
        public string Key
            => ComponentKeyAttribute.GetKey(GetType());

        // Новое поведение для экземпляра сущности
        public abstract ComponentBehaviour CreateBehaviour();
    }

    // Настройки, создающие поведение TBehaviour
    [Serializable]
    public abstract class ComponentSettings<TBehaviour> : ComponentSettings where TBehaviour : ComponentBehaviour, new()
    {
        public sealed override ComponentBehaviour CreateBehaviour()
        {
            return new TBehaviour();
        }
    }
}
