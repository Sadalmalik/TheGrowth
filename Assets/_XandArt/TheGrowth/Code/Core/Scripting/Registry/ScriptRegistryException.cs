using System;
using System.Collections.Generic;

namespace TheGrowth.Core.Scripting
{
    // Ошибки шаблонов ScriptAttribute: собраны все сразу, реестр не создан
    public sealed class ScriptRegistryException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public ScriptRegistryException(IReadOnlyList<string> errors)
            : base($"Script registry is invalid ({errors.Count} problem(s)):\n" + string.Join("\n", errors))
        {
            Errors = errors;
        }
    }
}
