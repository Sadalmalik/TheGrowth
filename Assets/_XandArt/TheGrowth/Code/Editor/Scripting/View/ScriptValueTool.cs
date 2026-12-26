using System;
using System.Text;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Shapes;
using TheGrowth.Model.Slots;

namespace TheGrowth.EditorTools.Scripting
{
    // Цвет и имя значения по типу параметра
    public static class ScriptValueTool
    {
        public static ScriptSegmentKind GetKind(ScriptValueType type)
        {
            return type.Kind switch
            {
                ScriptValueKind.Section => ScriptSegmentKind.Link,
                ScriptValueKind.Variable => ScriptSegmentKind.Variable,
                ScriptValueKind.Enum => ScriptSegmentKind.Enum,
                ScriptValueKind.Evaluator or ScriptValueKind.Owner => GetKind(type.ResultType),
                _ => GetKind(type.Type),
            };
        }

        public static ScriptSegmentKind GetKind(Type type)
        {
            if (type == typeof(Entity)
                || type == typeof(CardSet)
                || type == typeof(EntityModel)
                || type == typeof(IVariableOwner))
                return ScriptSegmentKind.Card;

            if (type == typeof(Slot) || type == typeof(SlotSet) || type == typeof(Shape))
                return ScriptSegmentKind.Slot;

            if (type == typeof(Tag))
                return ScriptSegmentKind.Tag;

            if (type == typeof(int) || type == typeof(long) || type == typeof(float) || type == typeof(double))
                return ScriptSegmentKind.Number;

            return type.IsEnum || type == typeof(bool) ? ScriptSegmentKind.Enum : ScriptSegmentKind.Word;
        }

        // Набор или фигура: выражение такого параметра - блоком под строкой
        public static bool IsSet(Type type)
        {
            return type == typeof(CardSet) || type == typeof(SlotSet) || type == typeof(Shape);
        }

        // Знак сравнения одним символом, как на экране
        public static string FormatSign(string text)
        {
            return text switch
            {
                "<=" => "≤",
                ">=" => "≥",
                _ => text,
            };
        }

        // Имя параметра в строке: ScaleX - scale x; у операндов (A, B) и свойств - имя типа
        public static string GetName(ScriptPlace place)
        {
            var name = place.IsVariableOwner ? null : place.Param?.Name;
            return GetName(name, place.Type);
        }

        // Имя параметра в шаблоне узла, которого еще нет
        public static string GetName(ScriptParam param)
        {
            return GetName(param.Name, param.Value);
        }

        private static string GetName(string paramName, ScriptValueType type)
        {
            return paramName is { Length: > 1 } ? SplitWords(paramName) : GetTypeName(type);
        }

        // Что здесь стоит, одним словом: card, slots, condition
        public static string GetTypeName(ScriptValueType type)
        {
            switch (type.Kind)
            {
                case ScriptValueKind.Condition:
                    return "condition";
                case ScriptValueKind.Section:
                    return "section";
                case ScriptValueKind.Variable:
                    return "variable";
            }

            var result = type.ResultType ?? type.Type;
            if (result == typeof(Entity) || result == typeof(IVariableOwner))
                return "card";

            if (result == typeof(CardSet))
                return "cards";

            if (result == typeof(SlotSet))
                return "slots";

            if (result == typeof(Slot) || result == typeof(Shape))
                return SplitWords(result.Name);

            return GetKind(type) switch
            {
                ScriptSegmentKind.Number => "number",
                ScriptSegmentKind.Tag => "tag",
                _ => "value",
            };
        }

        private static string SplitWords(string name)
        {
            var builder = new StringBuilder();
            foreach (var c in name)
            {
                if (char.IsUpper(c) && builder.Length > 0)
                    builder.Append(' ');

                builder.Append(char.ToLowerInvariant(c));
            }

            return builder.ToString();
        }
    }
}
