namespace TheGrowth.Core.Scripting
{
    public enum ScriptErrorKind
    {
        // Строку не разобрать: она остается исходным текстом, файл в игре недоступен
        Line,

        // Параметр не задан ([]): файл доступен, команда пропускается при исполнении
        UnsetParam,

        // Не разобрать структуру файла (отступы, секции, повторы, заголовки блоков): дерево неполное, записывать его нельзя
        Structure,
    }

    // Ошибка разбора скрипта: файл, строка, колонка (с 1; 0 - колонка неизвестна), сообщение
    public readonly struct ScriptError
    {
        public ScriptLocation Location { get; }

        public int Column { get; }

        public string Message { get; }

        public ScriptErrorKind Kind { get; }

        public string FileId => Location.FileId;

        public int Line => Location.Line;

        public ScriptError(ScriptLocation location, int column, string message, ScriptErrorKind kind = ScriptErrorKind.Line)
        {
            Location = location;
            Column = column;
            Message = message;
            Kind = kind;
        }

        public override string ToString()
        {
            return Column > 0 ? $"{FileId}:{Line}:{Column}: {Message}" : $"{FileId}:{Line}: {Message}";
        }
    }
}
