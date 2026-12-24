using TheGrowth.Core.Scripting;
using TheGrowth.Core.Scripting.Text;

namespace TheGrowth.EditorTools.Scripting
{
    public enum ScriptOperatorKind
    {
        None,

        // or, and: операнды столбиком, цепочка - одним списком
        List,

        // except: левый операнд, строка except, под ней правый
        Except,
    }

    // Узлы, которые соединяют два значения своего типа: [A] or [B], [A] and [B], [A] except [B]
    public static class ScriptOperatorTool
    {
        private const string Or = "or";
        private const string And = "and";
        private const string Except = "except";

        public static ScriptOperatorKind GetKind(ScriptTemplate template)
        {
            if (!IsInfix(template) || template.Header.Elements.Count != 3 || template.Header.Params.Count != 2)
                return ScriptOperatorKind.None;

            var parameters = template.Header.Params;
            foreach (var param in parameters)
            {
                if (param.IsList || !param.FieldType.IsAssignableFrom(template.Type))
                    return ScriptOperatorKind.None;
            }

            var literal = template.Header.Elements[1].Literal;
            if (literal.Kind != TokenKind.Identifier)
                return ScriptOperatorKind.None;

            return literal.Text switch
            {
                Or or And => ScriptOperatorKind.List,
                Except => ScriptOperatorKind.Except,
                _ => ScriptOperatorKind.None,
            };
        }

        // Порядок в меню: or, and, except
        public static int GetOrder(ScriptTemplate template)
        {
            return template.Header.Elements[1].Literal.Text switch
            {
                Or => 0,
                And => 1,
                Except => 2,
                _ => int.MaxValue,
            };
        }

        // Строка начинается и кончается параметром: границы вложенного такого же узла без скобок не видны
        public static bool IsInfix(ScriptTemplate template)
        {
            if (template is not { Lines: { Count: 1 } } || template.Header.Block != null)
                return false;

            var elements = template.Header.Elements;
            return elements.Count > 2 && !elements[0].IsLiteral && !elements[elements.Count - 1].IsLiteral;
        }

        /// <summary>
        /// Строка узла кончается параметром, в котором мог бы стоять <paramref name="parent"/>: без скобок его продолжение
        /// читалось бы частью этого параметра (<c>random number from 1 to 3 - 1</c>).
        /// </summary>
        public static bool CanEndWith(ScriptTemplate template, ScriptTemplate parent)
        {
            var elements = template.Header.Elements;
            var param = elements[elements.Count - 1].Param;
            return param is { IsList: false } && param.FieldType.IsAssignableFrom(parent.Type);
        }
    }
}
