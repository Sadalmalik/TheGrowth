using System;
using System.Collections.Generic;
using System.Linq;

namespace TheGrowth.Core.Scripting
{
    public enum ScriptValueKind
    {
        Integer,
        Long,
        Float,
        Double,
        Boolean,
        String,
        Enum,

        // SectionRef: Section или file.Section
        Section,

        // Конфиг (наследник UnityEngine.Object) по ID через IScriptContentResolver
        Content,

        // Вложенный Scripting.Condition: [...], $переменная или [узел].переменная
        Condition,

        // Вложенный Evaluator{T}: [...], $переменная, [узел].переменная или литерал T (константа)
        Evaluator,

        /// <summary>
        /// Значение одного из типов <see cref="ScriptValueType.Typed"/> (<c>int</c>, <c>bool</c>, <c>string</c>) - поле
        /// <see cref="IEvaluator"/>: формы всех трёх эвалуаторов. Тип - по литералу, переменной или узлу, либо от другого
        /// параметра (<see cref="ScriptTypeOfAttribute"/>).
        /// </summary>
        Value,

        // Переменная для записи (IVariableTarget): $имя или [узел].имя
        Variable,

        /// <summary>
        /// Узел владельца переменных в <c>[узел].имя</c>: эвалуатор с результатом
        /// <see cref="IScriptVariableResolver.OwnerType"/>. В шаблонах не встречается, строится парсером.
        /// </summary>
        Owner,
    }

    // Тип значения параметра шаблона (для списка - тип элемента): как его записывать и читать
    public sealed class ScriptValueType
    {
        private static readonly IReadOnlyDictionary<Type, ScriptValueType> EmptyTyped = new Dictionary<Type, ScriptValueType>();

        public ScriptValueKind Kind { get; }

        public Type Type { get; }

        // Значения enum (ScriptValueKind.Enum)
        public ScriptEnum Enum { get; }

        // T эвалуатора (ScriptValueKind.Evaluator), тип владельца (ScriptValueKind.Owner)
        public Type ResultType { get; }

        // Тип литерала-константы для эвалуатора; null - литерал недопустим
        public ScriptValueType Constant { get; }

        // Constant&lt;T&gt; для литерала эвалуатора
        public Type ConstantType { get; }

        // Эвалуаторы по типу результата (ScriptValueKind.Value); пусто у остальных
        public IReadOnlyDictionary<Type, ScriptValueType> Typed { get; }

        // Шаблоны вложенных узлов, присваиваемых параметру (кондишен, эвалуатор, значение, владелец)
        public IReadOnlyList<ScriptTemplate> Candidates { get; internal set; } = Array.Empty<ScriptTemplate>();

        public bool IsNode => Kind is ScriptValueKind.Condition or ScriptValueKind.Evaluator or ScriptValueKind.Value;

        public bool IsNumber
            => Kind is ScriptValueKind.Integer or ScriptValueKind.Long or ScriptValueKind.Float or ScriptValueKind.Double;

        internal ScriptValueType(ScriptValueKind kind, Type type, ScriptEnum scriptEnum = null)
        {
            Kind = kind;
            Type = type;
            Enum = scriptEnum;
            Typed = EmptyTyped;
        }

        internal ScriptValueType(Type type, Type resultType, ScriptValueType constant, Type constantType)
        {
            Kind = ScriptValueKind.Evaluator;
            Type = type;
            ResultType = resultType;
            Constant = constant;
            ConstantType = constantType;
            Typed = EmptyTyped;
        }

        // ScriptValueKind.Value
        internal ScriptValueType(Type type, IReadOnlyDictionary<Type, ScriptValueType> typed)
        {
            Kind = ScriptValueKind.Value;
            Type = type;
            Typed = typed;
        }

        // ScriptValueKind.Owner
        internal ScriptValueType(Type ownerType, IReadOnlyList<ScriptTemplate> candidates)
        {
            Kind = ScriptValueKind.Owner;
            Type = ownerType;
            ResultType = ownerType;
            Typed = EmptyTyped;
            Candidates = candidates;
        }

        // Что ожидается в тексте: для сообщений об ошибках и каталога
        public string Describe()
        {
            return Kind switch
            {
                ScriptValueKind.Integer => "integer",
                ScriptValueKind.Long => "integer",
                ScriptValueKind.Float => "number",
                ScriptValueKind.Double => "number",
                ScriptValueKind.Boolean => "true or false",
                ScriptValueKind.String => "string in quotes",
                ScriptValueKind.Enum => string.Join(" or ", Enum.Members.Select(member => member.PrintText)),
                ScriptValueKind.Section => "section reference",
                ScriptValueKind.Content => $"{Type.Name} id",
                ScriptValueKind.Condition => "[condition] or $variable",
                ScriptValueKind.Evaluator => Constant != null
                    ? $"[{ResultType.Name} expression], $variable or {Constant.Describe()}"
                    : $"[{ResultType.Name} expression] or $variable",
                ScriptValueKind.Value => "[expression], $variable, integer, string in quotes, true or false",
                ScriptValueKind.Variable => "$variable or [owner].variable",
                ScriptValueKind.Owner => $"[{Type.Name} expression]",
                _ => Kind.ToString(),
            };
        }

        public override string ToString()
        {
            return $"{Kind} {Type.Name}";
        }
    }
}
