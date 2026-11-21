using System;

namespace TheGrowth.Core.Entities
{
    /// <summary>
    /// Поведение компонента - runtime-часть компонента у экземпляра сущности: данные и API (логика - скрипты карты).
    /// Создаётся настройками (<see cref="ComponentSettings.CreateBehaviour"/>) вместе с сущностью. Состояние в сейве -
    /// <see cref="IComponentState"/> (база <see cref="ComponentBehaviour{TSettings,TState}"/>) под ключом настроек.
    /// </summary>
    public abstract class ComponentBehaviour
    {
        public Entity Entity { get; private set; }

        public ComponentSettings Settings { get; private set; }

        // Ключ компонента (ComponentKeyAttribute настроек)
        public string Key { get; private set; }

        internal void Attach(Entity entity, ComponentSettings settings, string key)
        {
            Entity = entity;
            Settings = settings;
            Key = key;
        }

        internal void NotifyCreated()
        {
            OnCreated();
        }

        // Все компоненты сущности созданы: здесь можно найти соседние. Состояние из сейва читается после
        protected virtual void OnCreated()
        {
        }

        public override string ToString()
        {
            return $"{GetType().Name} ({Key})";
        }
    }

    // Поведение с типизированными настройками
    public abstract class ComponentBehaviour<TSettings> : ComponentBehaviour where TSettings : ComponentSettings
    {
        public new TSettings Settings
            => (TSettings)base.Settings;
    }

    /// <summary>
    /// Состояние компонента в сейве сущности: DTO (только примитивы, ID и вложенные DTO) под ключом компонента, без имён
    /// .NET-типов. Реализация - через <see cref="ComponentBehaviour{TSettings,TState}"/>.
    /// </summary>
    public interface IComponentState
    {
        // Тип DTO для чтения
        Type StateType { get; }

        // DTO текущего состояния; null - сохранять нечего
        object WriteState();

        // Состояние из сейва: после создания сущности и ComponentBehaviour.OnCreated
        void ReadState(object state);
    }

    // Поведение с настройками TSettings и состоянием в сейве TState
    public abstract class ComponentBehaviour<TSettings, TState> : ComponentBehaviour<TSettings>, IComponentState
        where TSettings : ComponentSettings
        where TState : class, new()
    {
        Type IComponentState.StateType
            => typeof(TState);

        object IComponentState.WriteState()
        {
            return WriteState();
        }

        void IComponentState.ReadState(object state)
        {
            ReadState((TState)state);
        }

        protected abstract TState WriteState();

        protected abstract void ReadState(TState state);
    }
}
