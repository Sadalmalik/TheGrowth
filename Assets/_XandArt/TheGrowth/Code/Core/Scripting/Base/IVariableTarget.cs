using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Параметр-переменная для записи (<see cref="ScriptValueKind.Variable"/>): <c>$имя</c> или <c>[узел].имя</c>.
    /// Значение создаёт <see cref="IScriptVariableResolver"/>; поле шаблона - тип, реализующий этот интерфейс.
    /// </summary>
    public interface IVariableTarget
    {
        // Тип значения переменной (int, bool, string)
        Type ValueType { get; }
    }
}
