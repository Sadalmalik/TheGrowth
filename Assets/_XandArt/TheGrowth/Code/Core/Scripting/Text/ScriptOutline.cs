using System.Collections.Generic;

namespace TheGrowth.Core.Scripting.Text
{
    // Строка заголовка блока (/// текст); относится к следующей строке
    internal sealed class OutlineTitle
    {
        public int Line;
        public int Indent;
        public string Text;
    }

    // Строка секции с вложенными строками (по отступам). Пустые строки сюда не попадают
    internal sealed class OutlineNode
    {
        public readonly List<OutlineNode> Children = new List<OutlineNode>();

        // Номер строки с 1
        public int Line;

        // Отступ в пробелах
        public int Indent;

        // Код без отступа, ID строки и пробелов в конце; у комментария - текст после //
        public string Content;

        public bool IsComment;

        public OutlineTitle Title;

        public string LineId;

        // Колонка (с 1) символа # ID строки
        public int LineIdColumn;

        public List<Token> Tokens;
    }

    internal sealed class OutlineSection
    {
        public readonly List<OutlineNode> Nodes = new List<OutlineNode>();

        public string Name;

        public int Line;

        public OutlineTitle Title;

        // Секция с таким именем уже есть: разбирается ради ошибок, в файл не попадает
        public bool IsDuplicate;
    }
}
