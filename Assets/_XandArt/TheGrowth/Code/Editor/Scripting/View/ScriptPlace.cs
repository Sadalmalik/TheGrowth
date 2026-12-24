using System;
using System.Collections;
using System.Runtime.CompilerServices;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Variables;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Место в дереве скрипта, где стоит команда, значение или список команд: родитель, его параметр и номер в списке. Родитель -
    /// узел, <see cref="ScriptSection"/> (команды секции) или <see cref="ScriptProperty"/> (выражение свойства); у двух последних
    /// параметра нет. По <see cref="Container"/> поднимаются до секции или свойства.
    /// </summary>
    public sealed class ScriptPlace : IEquatable<ScriptPlace>
    {
        private ScriptPlace(
            ScriptPlace container,
            object parent,
            ScriptParam param,
            ScriptValueType type,
            int? index,
            bool isVariableOwner = false)
        {
            Container = container;
            Parent = parent;
            Param = param;
            Type = type;
            Index = index;
            IsVariableOwner = isVariableOwner;
        }

        // Где стоит узел-родитель: Container.GetNode() == Parent; null - родитель - секция или свойство
        public ScriptPlace Container { get; }

        public object Parent { get; }

        public ScriptParam Param { get; }

        // Что здесь может стоять (Candidates - узлы), с учетом ScriptTypeOf; null у команд
        public ScriptValueType Type { get; }

        // Номер в списке параметра или секции; null - значение не в списке или место всего списка
        public int? Index { get; }

        // Владелец переменной ([узел].имя), которая стоит на этом месте: своего параметра у него нет
        public bool IsVariableOwner { get; }

        public bool IsUnset => Parent switch
        {
            _ when IsVariableOwner => GetValue() is UnsetOwner,
            ScriptNode node => Param != null && node.IsUnset(Param),
            ScriptProperty property => property.IsUnset,
            _ => false,
        };

        // Команда секции; без номера - все ее команды
        public static ScriptPlace InSection(ScriptSection section, int? index = null)
        {
            return new ScriptPlace(null, section, null, null, index);
        }

        public static ScriptPlace InProperty(ScriptProperty property, ScriptValueType type)
        {
            return new ScriptPlace(null, property, null, type, null);
        }

        // Место параметра у узла, который стоит здесь
        public ScriptPlace GetChild(ScriptParam param, int? index = null)
        {
            var node = (ScriptNode)GetNode();
            return new ScriptPlace(this, node, param, param.GetValueType(node), index);
        }

        public ScriptPlace GetVariableOwner(ScriptValueType type)
        {
            return new ScriptPlace(Container, Parent, Param, type, Index, isVariableOwner: true);
        }

        // Место самой переменной, если это место ее владельца
        public ScriptPlace GetVariable()
        {
            return IsVariableOwner ? new ScriptPlace(Container, Parent, Param, GetParamType(), Index) : this;
        }

        // Место всего списка, в котором стоит команда; у остальных - оно само
        public ScriptPlace GetList()
        {
            return Index != null ? new ScriptPlace(Container, Parent, Param, Type, null, IsVariableOwner) : this;
        }

        // Место внутри того, что стоит в place: у списка блока команды - внутри этой команды
        public bool IsInside(ScriptPlace place)
        {
            for (var current = Container; current != null; current = current.Container)
            {
                if (current.Equals(place))
                    return true;
            }

            return false;
        }

        // Значение как в дереве, вместе с обертками преобразований; у места всего списка - список
        public object GetValue()
        {
            var value = Parent switch
            {
                ScriptSection section => Index is { } index ? section.Commands[index] : section.Commands,
                ScriptProperty property => property.Value,
                _ => GetParamValue(),
            };
            return IsVariableOwner ? (value as IVariableNode)?.Owner : value;
        }

        // Узел, который написан в тексте: без оберток, которые добавил парсер
        public object GetNode()
        {
            return Unwrap(GetValue());
        }

        public static object Unwrap(object value)
        {
            while (true)
            {
                switch (value)
                {
                    case ConditionValue { Condition: { } condition }:
                        value = condition;
                        break;
                    case IConversionValue { Source: { } source }:
                        value = source;
                        break;
                    default:
                        return value;
                }
            }
        }

        private object GetParamValue()
        {
            var value = Param.Field.GetValue(Parent);
            return Index is { } index ? ((IList)value)[index] : value;
        }

        private ScriptValueType GetParamType()
        {
            return Param?.GetValueType((ScriptNode)Parent);
        }

        // Container не сравнивается: узел стоит в дереве один раз
        public bool Equals(ScriptPlace other)
        {
            return other != null
                && ReferenceEquals(Parent, other.Parent)
                && Param == other.Param
                && Index == other.Index
                && IsVariableOwner == other.IsVariableOwner;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ScriptPlace);
        }

        public override int GetHashCode()
        {
            return (RuntimeHelpers.GetHashCode(Parent), Param, Index, IsVariableOwner).GetHashCode();
        }
    }
}
