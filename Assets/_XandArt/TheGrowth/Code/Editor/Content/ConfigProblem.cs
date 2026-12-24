using System;

namespace TheGrowth.EditorTools.Content
{
    /// <summary>
    /// Ошибка или предупреждение (<see cref="IsWarning"/>) конфига, привязанное к полю: <see cref="PropertyPath"/> - путь
    /// сериализованного поля; null - относится ко всему конфигу. Валидатор контента переводит её в <see cref="ContentError"/>,
    /// инспектор показывает у поля.
    /// </summary>
    public readonly struct ConfigProblem
    {
        public ContentErrorKind Kind { get; }

        public string Message { get; }

        public string PropertyPath { get; }

        public bool IsWarning { get; }

        public ConfigProblem(ContentErrorKind kind, string message, string propertyPath = null, bool isWarning = false)
        {
            Kind = kind;
            Message = message;
            PropertyPath = propertyPath;
            IsWarning = isWarning;
        }

        // Относится к полю path или к вложенному в него
        public bool IsAt(string path)
        {
            return PropertyPath != null
                && (PropertyPath == path || PropertyPath.StartsWith($"{path}.", StringComparison.Ordinal));
        }

        public override string ToString()
        {
            return PropertyPath != null ? $"{PropertyPath}: {Message}" : Message;
        }
    }
}
