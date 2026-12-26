using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TheGrowth.Core.Scripting
{
    // Параметр шаблона: [Field], [Field...] или блок {Field}
    public sealed class ScriptParam
    {
        public string Name
            => Field.Name;

        public FieldInfo Field { get; }

        public Type FieldType
            => Field.FieldType;

        // {Field} - блок команд (List&lt;Command&gt;)
        public bool IsBlock { get; }

        // [Field...] - текст до конца строки
        public bool IsRest { get; }

        // Список значений через запятую; Value - тип элемента
        public bool IsList { get; }

        // Тип значения (элемента списка); null у блока
        public ScriptValueType Value { get; }

        // Параметр той же строки, от которого берется тип значения (ScriptTypeOfAttribute); null - тип свой
        public ScriptParam TypeSource { get; internal set; }

        // Ограничения значения - атрибуты поля, реализующие IScriptValueFilter; проверяет парсер
        public IReadOnlyList<IScriptValueFilter> Filters { get; }

        // Значение у нового узла (ScriptDefaultAttribute); null - параметр не задан
        public object Default { get; }

        internal ScriptParam(
            FieldInfo field,
            bool isBlock,
            bool isRest,
            bool isList,
            ScriptValueType value)
        {
            Field = field;
            IsBlock = isBlock;
            IsRest = isRest;
            IsList = isList;
            Value = value;
            Default = field.GetCustomAttribute<ScriptDefaultAttribute>()?.Value;
            Filters = field.GetCustomAttributes(true).OfType<IScriptValueFilter>().ToArray();
        }

        /// <summary>
        /// Тип значения параметра у узла. С <see cref="TypeSource"/> - по источнику: тип переменной, результат значения или
        /// эвалуатора; источник не задан или его тип неизвестен (заглушка резолвера) - <see cref="Value"/>. null - значения типа
        /// источника здесь не поддерживаются (или параметр - блок).
        /// </summary>
        public ScriptValueType GetValueType(ScriptNode node)
        {
            var sourceType = GetSourceType(node);
            if (sourceType == null)
                return Value;

            return Value.Typed.TryGetValue(sourceType, out ScriptValueType type) ? type : null;
        }

        internal Type GetSourceType(ScriptNode node)
        {
            return TypeSource?.Field.GetValue(node) switch
            {
                IVariableTarget variable => variable.ValueType,
                IEvaluator evaluator => evaluator.ResultType,
                _ => null,
            };
        }

        // Подходит ли Default типу параметра: литерал параметра или константа эвалуатора
        internal bool IsDefaultValid()
        {
            if (Default == null)
                return true;

            if (IsRest || IsList)
                return false;

            var literal = Value.Kind == ScriptValueKind.Evaluator ? Value.Constant : Value;
            return literal is { IsNode: false } && literal.Type.IsInstanceOfType(Default);
        }

        internal void SetDefault(ScriptNode node)
        {
            var value = Value.Kind == ScriptValueKind.Evaluator
                ? Activator.CreateInstance(Value.ConstantType, Default)
                : Default;
            node.SetValue(this, value);
        }

        public string Describe()
        {
            if (IsBlock)
                return "block";

            if (IsRest)
                return "text";

            return IsList ? $"list of {Value.Describe()}" : Value.Describe();
        }

        public override string ToString()
        {
            if (IsBlock)
                return $"{{{Name}}}";

            return IsRest ? $"[{Name}...]" : $"[{Name}]";
        }
    }
}
