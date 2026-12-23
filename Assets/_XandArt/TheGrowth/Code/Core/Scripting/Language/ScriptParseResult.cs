using System.Collections.Generic;
using System.Linq;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Результат разбора файла. При ошибках <see cref="File"/> содержит то, что удалось разобрать
    /// (для инспектора); исполнять его можно, только если <see cref="IsLoadable"/>.
    /// </summary>
    public sealed class ScriptParseResult
    {
        public ScriptFile File { get; }

        public ScriptFileKind Kind { get; }

        // Все ошибки файла в порядке строк
        public IReadOnlyList<ScriptError> Errors { get; }

        public bool HasErrors
            => Errors.Count > 0;

        // Файл можно исполнять и записывать: ошибок нет или все они - незаданные параметры
        public bool IsLoadable
            => Errors.All(error => error.Kind == ScriptErrorKind.UnsetParam);

        public ScriptParseResult(ScriptFile file, ScriptFileKind kind, IReadOnlyList<ScriptError> errors)
        {
            File = file;
            Kind = kind;
            Errors = errors;
        }

        public override string ToString()
        {
            return HasErrors ? string.Join("\n", Errors) : $"{File.Id}: ok";
        }
    }
}
