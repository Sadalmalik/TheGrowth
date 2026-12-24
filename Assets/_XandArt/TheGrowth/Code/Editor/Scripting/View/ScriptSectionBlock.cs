using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    // Секция или свойство файла в редакторе: плитка-заголовок и блоки под ней
    public sealed class ScriptSectionBlock
    {
        internal ScriptSectionBlock(ScriptSection section)
        {
            Section = section;
            Name = section.Name;
            Title = section.Title;
            Key = section.Name;
            Group = new ScriptGroup(ScriptGroupKind.Commands, ScriptPlace.InSection(section));
        }

        internal ScriptSectionBlock(ScriptProperty property, ScriptValueType type)
        {
            Property = property;
            Name = property.Name;
            Title = property.Title;
            Key = $"{property.Name} {ScriptSyntax.PropertyArrow}";
            Group = new ScriptGroup(ScriptGroupKind.Value, ScriptPlace.InProperty(property, type));
        }

        // Ровно одно из двух не null
        public ScriptSection Section { get; }

        public ScriptProperty Property { get; }

        public string Name { get; }

        // Заголовок ///; null - нет
        public string Title { get; }

        // Имя в пределах файла: у секции и свойства с одинаковыми именами разное
        public string Key { get; }

        // Команды секции или выражение свойства
        public ScriptGroup Group { get; }

        // Фигура выражения свойства; null - нет или не показать
        public ShapePreview Preview { get; internal set; }

        public int LineCount => Group.Blocks.Sum(block => block.LineCount);

        public IEnumerable<ScriptBlock> GetBlocks()
        {
            return Group.Blocks.SelectMany(block => block.GetBlocks());
        }

        public override string ToString()
        {
            return Key;
        }
    }
}
