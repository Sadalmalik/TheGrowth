using System.Collections.Generic;
using System.Linq;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Результат разбора файла. При ошибках <see cref="File"/> - для инспектора: неразобранные строки в нём исходным текстом
    /// (<see cref="BrokenCommand"/>, <see cref="ScriptProperty.BrokenText"/>). Исполнять его можно, только если
    /// <see cref="IsLoadable"/>, печатать в файл - если <see cref="IsWritable"/>.
    /// </summary>
    public sealed class ScriptParseResult
    {
        public ScriptFile File { get; }

        public ScriptFileKind Kind { get; }

        // Все ошибки файла в порядке строк
        public IReadOnlyList<ScriptError> Errors { get; }

        public bool HasErrors
            => Errors.Count > 0;

        public bool IsLoadable
            => Errors.All(error => error.Kind == ScriptErrorKind.UnsetParam);

        // Печать File не потеряет строк; с заглушками резолверов не гарантировано: их значения не напечатать
        public bool IsWritable
            => Errors.All(error => error.Kind != ScriptErrorKind.Structure);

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
