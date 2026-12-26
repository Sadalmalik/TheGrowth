using TheGrowth.Architecture.IOC;

namespace TheGrowth.Core.Variables
{
    /// <summary>
    /// Владелец переменных области "карта" (будущий экземпляр карты, E03): в скриптах - <c>[узел].имя</c>, где узел -
    /// эвалуатор, возвращающий владельца. Хранилище - <see cref="VariableScope.Card"/>, сохраняется вместе с владельцем.
    /// Чтение незаданной переменной - значение по умолчанию из объявления.
    /// </summary>
    public interface IVariableOwner
    {
        VariableStore Variables { get; }
    }

    // Переменные области "игра" (система сессии): $имя с областью VariableScope.Game
    public interface IGameVariables : ISharedInterface
    {
        VariableStore Variables { get; }
    }

    // Переменные области "профиль" (глобальная область): $имя с областью VariableScope.Profile
    public interface IProfileVariables : ISharedInterface
    {
        VariableStore Variables { get; }
    }

    /// <summary>
    /// Переменные области "экспедиция" (система сессии): <c>$имя</c> с областью <see cref="VariableScope.Expedition"/>. Вне
    /// экспедиции хранилища нет: чтение в скрипте - значение по умолчанию, запись ничего не делает (оба - с предупреждением).
    /// </summary>
    public interface IExpeditionVariables : ISharedInterface
    {
        // Переменные активной экспедиции; экспедиции нет - null
        VariableStore Variables { get; }
    }
}
