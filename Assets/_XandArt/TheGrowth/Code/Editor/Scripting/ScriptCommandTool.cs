using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    // Обход дерева команд
    public static class ScriptCommandTool
    {
        // Команды и вложенные в них, по порядку в тексте
        public static IEnumerable<Command> GetAll(ScriptRegistry registry, IEnumerable<Command> commands)
        {
            foreach (var command in commands ?? Array.Empty<Command>())
            {
                yield return command;
                foreach (var block in GetBlocks(registry, command))
                {
                    foreach (var child in GetAll(registry, (IEnumerable<Command>)block.Field.GetValue(command)))
                        yield return child;
                }
            }
        }

        // Блоки команды; у комментария и неразобранной строки шаблона нет
        public static IEnumerable<ScriptParam> GetBlocks(ScriptRegistry registry, Command command)
        {
            var template = registry.ChooseTemplate(command);
            return template != null ? template.Params.Where(param => param.IsBlock) : Array.Empty<ScriptParam>();
        }
    }
}
