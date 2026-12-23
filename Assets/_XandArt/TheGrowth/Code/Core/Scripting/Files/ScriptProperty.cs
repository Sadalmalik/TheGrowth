using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Свойство файла скрипта <c>Имя -> [выражение]</c> (строка с нулевым отступом в файле сущности): имя из объявлений
    /// языка (<see cref="ScriptPropertyDeclaration"/>) и разобранное выражение. Вычисляется по запросу. <c>Имя -> []</c> -
    /// значение не задано: его смысл задаёт объявление (<see cref="ScriptPropertyDeclaration.Unset"/>).
    /// </summary>
    public sealed class ScriptProperty
    {
        public ScriptProperty(
            string name,
            IEvaluator value,
            ScriptLocation location = default,
            string title = null,
            bool isUnset = false,
            string unsetParamError = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Property name is empty", nameof(name));

            if (value == null && unsetParamError == null)
                throw new ArgumentNullException(nameof(value));

            Name = name;
            Value = value;
            Location = location;
            Title = title;
            IsUnset = isUnset;
            UnsetParamError = unsetParamError;
        }

        public string Name { get; }

        // null - вычислять нечего, причина в UnsetParamError
        public IEvaluator Value { get; }

        // В тексте []: печатается так же, что бы ни было в Value
        public bool IsUnset { get; }

        // Как Command.UnsetParamError: не null - выражение вычислять нельзя
        public string UnsetParamError { get; }

        // Строка свойства в исходном тексте
        public ScriptLocation Location { get; }

        // Заголовок блока (/// текст прямо над свойством); null - заголовка нет
        public string Title { get; }

        public override string ToString()
        {
            return $"{Name} -> {(IsUnset ? ScriptSyntax.UnsetValue : Value)}";
        }
    }
}
