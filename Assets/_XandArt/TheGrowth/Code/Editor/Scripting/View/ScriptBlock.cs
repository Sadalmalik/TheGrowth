using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// То, что в редакторе подсвечивается и выбирается целиком: команда, комментарий, неразобранная строка, узел выражения или
    /// операнд. Строки с вложенными блоками - в <see cref="Rows"/>.
    /// </summary>
    public sealed class ScriptBlock
    {
        private readonly List<ScriptRow> m_Rows = new List<ScriptRow>();
        private readonly List<ScriptMissingLine> m_MissingLines = new List<ScriptMissingLine>();

        internal ScriptBlock(ScriptSectionBlock section, ScriptBlock parent, ScriptPlace place, string path)
        {
            Section = section;
            Parent = parent;
            Place = place;
            Path = path;
        }

        public ScriptSectionBlock Section { get; }

        // null - блок верхнего уровня секции
        public ScriptBlock Parent { get; }

        public ScriptPlace Place { get; }

        // null - узел выражения
        public Command Command { get; internal set; }

        // Место в структуре файла (OnPlaced/1/OnTrue/0); меняется, если блоки добавили или убрали
        public string Path { get; }

        // Заголовок ///; null - нет
        public string Title => Command?.Title;

        // Ключ свернутости блока с заголовком: секция, текст заголовка и его номер среди одинаковых; null - заголовка нет
        public string FoldKey { get; internal set; }

        // Левый операнд except: рисуется над строкой except на том же уровне; null у остальных блоков
        public ScriptBlock Lead { get; internal set; }

        // except среди операндов or / and: рисуется с отступом и своей линией
        public bool IsIndented { get; internal set; }

        // Есть кнопка ✕: команда, неразобранное свойство или выражение, которое можно убрать (ScriptTreeEditing.CanDelete)
        public bool CanDelete { get; internal set; }

        // Есть хэндл: команда или операнд or / and
        public bool CanMove { get; internal set; }

        public IReadOnlyList<ScriptRow> Rows => m_Rows;

        // Продолжения команды, которых в тексте нет (else)
        public IReadOnlyList<ScriptMissingLine> MissingLines => m_MissingLines;

        // Почему строка не разобрана; у остальных блоков пусто
        public IReadOnlyList<ScriptError> Errors { get; internal set; } = Array.Empty<ScriptError>();

        public bool IsBroken => Command is BrokenCommand || Errors.Count > 0;

        // Строк на экране, если развернуть все; без заголовка ///
        public int LineCount => (Lead?.LineCount ?? 0) + (IsBroken ? CountLines(Text) : Rows.Sum(row => row.LineCount));

        // Первая строка словами
        public string Text => Rows[0].Text;

        internal void Add(ScriptRow row)
        {
            m_Rows.Add(row);
        }

        internal void Add(ScriptMissingLine line)
        {
            m_MissingLines.Add(line);
        }

        // Path блока, который стоит в параметре этого
        public string GetChildPath(ScriptParam param, int? index = null)
        {
            return index != null ? $"{Path}/{param.Name}/{index}" : $"{Path}/{param.Name}";
        }

        // Блок и все вложенные, сверху вниз
        public IEnumerable<ScriptBlock> GetBlocks()
        {
            if (Lead != null)
            {
                foreach (var block in Lead.GetBlocks())
                    yield return block;
            }

            yield return this;
            var children = Rows.SelectMany(row => row.Groups).SelectMany(group => group.Blocks);
            foreach (var block in children.SelectMany(child => child.GetBlocks()))
                yield return block;
        }

        public override string ToString()
        {
            return $"{Path}: {Text}";
        }

        private static int CountLines(string text)
        {
            return text.Count(c => c == '\n') + 1;
        }
    }

    // Строка-продолжение с пустым блоком: в файл не пишется, пока в блоке нет команд
    public sealed class ScriptMissingLine
    {
        internal ScriptMissingLine(string text, ScriptPlace place)
        {
            Text = text;
            Place = place;
        }

        public string Text { get; }

        // Список команд, который появится под строкой
        public ScriptPlace Place { get; }
    }

    // Строка блока и то, что под ней
    public sealed class ScriptRow
    {
        private readonly List<ScriptSegment> m_Segments = new List<ScriptSegment>();
        private readonly List<ScriptGroup> m_Groups = new List<ScriptGroup>();

        internal ScriptRow(ScriptBlock block)
        {
            Block = block;
        }

        public ScriptBlock Block { get; }

        public IReadOnlyList<ScriptSegment> Segments => m_Segments;

        // Выражения параметров, показанных в строке именем, затем блок команд
        public IReadOnlyList<ScriptGroup> Groups => m_Groups;

        public bool HasError => m_Segments.Any(item => item.Kind is ScriptSegmentKind.Unset or ScriptSegmentKind.Broken);

        public int LineCount => 1 + m_Groups.SelectMany(group => group.Blocks).Sum(block => block.LineCount);

        public string Text
        {
            get
            {
                var builder = new StringBuilder();
                foreach (var segment in m_Segments)
                {
                    if (builder.Length > 0 && !segment.IsGlued)
                        builder.Append(' ');

                    builder.Append(segment);
                }

                return builder.ToString();
            }
        }

        internal void Add(ScriptSegment segment)
        {
            m_Segments.Add(segment);
        }

        internal void Add(ScriptGroup group)
        {
            m_Groups.Add(group);
        }

        public override string ToString()
        {
            return Text;
        }
    }

    public enum ScriptGroupKind
    {
        // Команды секции или блока команды
        Commands,

        // Одно выражение: свойство, параметр, правая часть except
        Value,

        // Операнды or / and, цепочка - одним списком: место каждого - в своем узле цепочки
        Operands,
    }

    // Блоки с общей линией слева: под плиткой секции или под строкой
    public sealed class ScriptGroup
    {
        private readonly List<ScriptBlock> m_Blocks = new List<ScriptBlock>();

        internal ScriptGroup(ScriptGroupKind kind, ScriptPlace place)
        {
            Kind = kind;
            Place = place;
        }

        public ScriptGroupKind Kind { get; }

        // Весь список команд, выражение или узел or / and целиком
        public ScriptPlace Place { get; }

        public IReadOnlyList<ScriptBlock> Blocks => m_Blocks;

        internal void Add(ScriptBlock block)
        {
            m_Blocks.Add(block);
        }
    }
}
