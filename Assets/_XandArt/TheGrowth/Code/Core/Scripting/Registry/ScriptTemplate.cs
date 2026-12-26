using System;
using System.Collections.Generic;
using TheGrowth.Core.Scripting.Text;

namespace TheGrowth.Core.Scripting
{
    public enum ScriptNodeKind
    {
        Command,
        Condition,
        Evaluator,
    }

    /// <summary>
    /// Скомпилированный шаблон <see cref="ScriptAttribute"/>: строки (заголовок, продолжения, замыкающая),
    /// параметры, скелет для проверки уникальности.
    /// </summary>
    public sealed class ScriptTemplate
    {
        public string Name { get; }

        public Type Type { get; }

        // Исходный текст шаблона из атрибута
        public string Text { get; }

        public ScriptNodeKind NodeKind { get; }

        // T эвалуатора; null у команд и кондишенов
        public Type ResultType { get; }

        public CommandContext Context { get; }

        // Из ScriptInfoAttribute; null - у класса его нет (только тестовые узлы)
        public string Category { get; }

        public string Description { get; }

        // Строки: [0] - заголовок, далее продолжения; последняя без блока - замыкающая
        public IReadOnlyList<TemplateLine> Lines { get; }

        // Все параметры шаблона по порядку, включая блоки
        public IReadOnlyList<ScriptParam> Params { get; }

        // Литеральные токены и места параметров: if [] {} else {}
        public string Skeleton { get; }

        public TemplateLine Header
            => Lines[0];

        // Сколько элементов (литералы и параметры) во всех строках: вторичный ключ "подробности"
        public int ElementCount { get; }

        internal ScriptTemplate(
            string name,
            Type type,
            string text,
            ScriptNodeKind nodeKind,
            Type resultType,
            CommandContext context,
            ScriptInfoAttribute info,
            IReadOnlyList<TemplateLine> lines,
            IReadOnlyList<ScriptParam> parameters,
            string skeleton)
        {
            Name = name;
            Type = type;
            Text = text;
            NodeKind = nodeKind;
            ResultType = resultType;
            Context = context;
            Category = info?.Category;
            Description = info?.Description;
            Lines = lines;
            Params = parameters;
            Skeleton = skeleton;

            foreach (var line in lines)
                ElementCount += line.Elements.Count;
        }

        /// <summary>
        /// Новый узел по этому шаблону: у параметров - значения <see cref="ScriptDefaultAttribute"/>, остальные не заданы. Блоки и
        /// текст до конца строки - как их создал конструктор (пустые).
        /// </summary>
        public ScriptNode CreateNode()
        {
            var node = (ScriptNode)Activator.CreateInstance(Type);
            foreach (var param in Params)
            {
                if (param.IsBlock || param.IsRest)
                    continue;

                if (param.Default != null)
                    param.SetDefault(node);
                else
                    node.MarkUnset(param);
            }

            return node;
        }

        public override string ToString()
        {
            return $"'{Name}' ({Type.Name}): {Text}";
        }
    }

    // Строка шаблона: элементы для разбора, части для печати, блок после строки
    public sealed class TemplateLine
    {
        public int Index { get; }

        // Элементы для сопоставления: литеральные токены и параметры
        public IReadOnlyList<TemplateElement> Elements { get; }

        // Части для печати: литеральный текст как в шаблоне и параметры
        public IReadOnlyList<TemplatePart> Parts { get; }

        // Параметры строки по порядку; индекс - TemplateElement.Slot
        public IReadOnlyList<ScriptParam> Params { get; }

        // Блок после строки; null - строка замыкающая (или единственная)
        public ScriptParam Block { get; }

        // Продолжение без параметров с блоком: при пустом блоке не печатается, при разборе необязательно
        public bool IsOptional
            => Index > 0 && Params.Count == 0 && Block != null;

        internal TemplateLine(
            int index,
            IReadOnlyList<TemplateElement> elements,
            IReadOnlyList<TemplatePart> parts,
            IReadOnlyList<ScriptParam> parameters,
            ScriptParam block)
        {
            Index = index;
            Elements = elements;
            Parts = parts;
            Params = parameters;
            Block = block;
        }

        // Первый литеральный токен строки, если строка с него начинается
        public bool TryGetFirstLiteral(out Token token)
        {
            if (Elements.Count > 0 && Elements[0].IsLiteral)
            {
                token = Elements[0].Literal;
                return true;
            }

            token = default;
            return false;
        }

        public override string ToString()
        {
            var text = string.Concat(Parts).Trim();
            return Block == null ? text : $"{text} {Block}";
        }
    }

    public sealed class TemplateElement
    {
        // Параметр; null - литерал
        public ScriptParam Param { get; }

        public Token Literal { get; }

        // Индекс параметра в TemplateLine.Params; -1 у литерала
        public int Slot { get; }

        public bool IsLiteral
            => Param == null;

        internal TemplateElement(Token literal)
        {
            Literal = literal;
            Slot = -1;
        }

        internal TemplateElement(ScriptParam param, int slot)
        {
            Param = param;
            Slot = slot;
        }

        public override string ToString()
        {
            return IsLiteral ? Literal.Text : Param.ToString();
        }
    }

    public sealed class TemplatePart
    {
        // Литеральный текст как в шаблоне; null - параметр
        public string Text { get; }

        public ScriptParam Param { get; }

        internal TemplatePart(string text)
        {
            Text = text;
        }

        internal TemplatePart(ScriptParam param)
        {
            Param = param;
        }

        public override string ToString()
        {
            return Text ?? Param.ToString();
        }
    }
}
