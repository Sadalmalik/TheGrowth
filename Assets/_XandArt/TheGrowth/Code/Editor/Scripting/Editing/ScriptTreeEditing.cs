using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правки дерева скрипта: файл и место (<see cref="ScriptPlace"/>) - в новый файл. Исходный файл не меняется: копируются узлы
    /// от места до секции или свойства, остальные общие, поэтому на месте не меняют и новое дерево. Записывает результат
    /// <see cref="ScriptFileView.Edit"/>.
    /// </summary>
    public sealed class ScriptTreeEditing
    {
        private readonly ScriptProjectLanguage m_Language;

        public ScriptTreeEditing(ScriptProjectLanguage language)
        {
            m_Language = language ?? throw new ArgumentNullException(nameof(language));
        }

        private ScriptRegistry Registry => m_Language.Parser.Registry;

#region Replacing

        /// <summary>
        /// Поставить на место узел, значение или команду вместо прежней (списки команд - <see cref="ScriptCommandEditing"/>).
        /// Обертки преобразований добавляются сами. Параметры, тип которых задавало прежнее значение
        /// (<see cref="ScriptTypeOfAttribute"/>), если больше не подходят, становятся незаданными.
        /// </summary>
        /// <param name="value">null - не задано (<c>[]</c>); элемент списка параметра - удаляется; команде нельзя.</param>
        public ScriptFile Replace(ScriptFile file, ScriptPlace place, object value)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));

            if (place == null)
                throw new ArgumentNullException(nameof(place));

            while (true)
            {
                value = Convert(place, value);
                if (place.IsVariableOwner)
                {
                    place = place.GetVariable();
                    value = CreateOwnedVariable(place, value);
                    continue;
                }

                switch (place.Parent)
                {
                    case ScriptSection section:
                        return ReplaceSection(file, section, SetCommand(section.Commands, place, value));
                    case ScriptProperty property:
                        return ReplaceProperty(file, property, (IEvaluator)value);
                }

                value = CreateParent(place, value);
                place = place.Container;
            }
        }

        // Узел по шаблону вместо того, что стоит на месте: подходящие параметры прежнего узла сохраняются
        public ScriptFile SetNode(ScriptFile file, ScriptPlace place, ScriptTemplate template)
        {
            var current = place.IsUnset ? null : place.GetNode();
            return Replace(file, place, CreateNode(template, current as ScriptNode));
        }

        private object Convert(ScriptPlace place, object value)
        {
            if (value == null || place.Type == null)
                return value;

            if (Registry.TryConvert(place.Type, value, out object converted))
                return converted;

            throw new ArgumentException($"{value} does not fit here: expected {place.Type.Describe()}", nameof(value));
        }

        // Владелец - часть записи переменной: переменная создается заново
        private object CreateOwnedVariable(ScriptPlace place, object owner)
        {
            var variables = m_Language.Parser.Variables;
            variables.TryGetReference(place.GetNode(), out string name, out _);
            owner ??= new UnsetOwner(variables.OwnerType);
            if (variables.TryResolve(name, owner, place.Type.Type, out object variable, out string error))
                return variable;

            throw new InvalidOperationException(error);
        }

        private static ScriptFile ReplaceSection(ScriptFile file, ScriptSection section, IReadOnlyList<Command> commands)
        {
            if (!file.Sections.Contains(section))
                throw new ArgumentException($"The place is not in the file: section '{section.Name}'");

            var changed = new ScriptSection(section.Name, commands, section.Title);
            var sections = file.Sections.Select(item => item == section ? changed : item);
            return new ScriptFile(file.Id, sections, file.Properties);
        }

        private ScriptFile ReplaceProperty(ScriptFile file, ScriptProperty property, IEvaluator value)
        {
            if (!file.Properties.Contains(property))
                throw new ArgumentException($"The place is not in the file: property '{property.Name}'");

            var changed = value != null
                ? new ScriptProperty(property.Name, value, property.Location, property.Title)
                : CreateUnsetProperty(property.Name, property.Location, property.Title);
            var properties = file.Properties.Select(item => item == property ? changed : item);
            return new ScriptFile(file.Id, file.Sections, properties);
        }

        // Имя -> []
        internal ScriptProperty CreateUnsetProperty(string name, ScriptLocation location = default, string title = null)
        {
            Registry.TryGetProperty(name, out ScriptPropertyDeclaration declaration);
            var value = declaration?.Unset;
            var error = value == null ? $"property '{name}' is not set" : null;
            return new ScriptProperty(
                name,
                value,
                location,
                title,
                isUnset: true,
                unsetParamError: error);
        }

        // Узел-родитель места с новым значением параметра
        private ScriptNode CreateParent(ScriptPlace place, object value)
        {
            var node = ((ScriptNode)place.Parent).Clone();
            var param = place.Param;
            if (param.IsBlock)
                value = SetCommand((IReadOnlyList<Command>)param.Field.GetValue(node), place, value);
            else if (place.Index is { } index)
                value = GetItems(param, (IList)param.Field.GetValue(node), index, value);
            else if (param.IsList && value != null)
                value = CreateItems(param, value);

            if (value != null)
                node.SetValue(param, value);
            else
                ClearValue(node, param);

            UpdateDependents(node, param);
            return node;
        }

        private static List<Command> SetCommand(IReadOnlyList<Command> commands, ScriptPlace place, object value)
        {
            if (place.Index is not { } index || value is not Command command)
                throw new ArgumentException("Only a command can replace a command", nameof(value));

            return new List<Command>(commands) { [index] = command };
        }

        // Незаданный список параметра: первый элемент
        private static IList CreateItems(ScriptParam param, object value)
        {
            var result = (IList)Activator.CreateInstance(param.FieldType);
            result.Add(value);
            return result;
        }

        // Незаданных элементов в языке нет; последний удален - не задан весь параметр
        private static IList GetItems(ScriptParam param, IList items, int index, object value)
        {
            var result = (IList)Activator.CreateInstance(param.FieldType);
            foreach (var item in items)
                result.Add(item);

            if (value != null)
                result[index] = value;
            else
                result.RemoveAt(index);

            return result.Count > 0 ? result : null;
        }

        // Прежнее значение стирается: по нему определялся бы тип зависимых параметров
        private static void ClearValue(ScriptNode node, ScriptParam param)
        {
            node.SetValue(param, null);
            node.MarkUnset(param);
        }

        private void UpdateDependents(ScriptNode node, ScriptParam source)
        {
            var template = Registry.ChooseTemplate(node);
            foreach (var param in template.Params)
            {
                if (param.TypeSource?.Field != source.Field || node.IsUnset(param))
                    continue;

                var value = ScriptPlace.Unwrap(param.Field.GetValue(node));
                if (TryFit(param, param.GetValueType(node), value, out object fitted))
                    node.SetValue(param, fitted);
                else
                    ClearValue(node, param);
            }
        }

#endregion


#region Fitting

        /// <summary>
        /// Значение в том виде, в котором оно встанет в параметр: обертки, ссылка на переменную своего вида для чтения, условия
        /// и записи. false - не подходит по типу или ограничениям параметра.
        /// </summary>
        /// <param name="param">Параметр с ограничениями; null - значение свойства или владелец переменной.</param>
        /// <param name="type">Тип места; null - ничего не подходит.</param>
        /// <param name="value">Без оберток (<see cref="ScriptPlace.GetNode"/>).</param>
        public bool TryFit(ScriptParam param, ScriptValueType type, object value, out object fitted)
        {
            fitted = null;
            if (type == null || value == null)
                return false;

            var variables = m_Language.Parser.Variables;
            if (variables != null
                && variables.TryGetReference(value, out string name, out object owner)
                && !variables.TryResolve(name, owner, type.Type, out value, out _))
                return false;

            if (!Registry.TryConvert(type, value, out fitted))
                return false;

            var result = fitted;
            if (param == null || param.Filters.All(filter => filter.Check(result) == null))
                return true;

            fitted = null;
            return false;
        }

        public bool TryFit(ScriptPlace place, object value, out object fitted)
        {
            var param = place.IsVariableOwner ? null : place.Param;
            return TryFit(param, place.Type, value, out fitted);
        }

        // Узел, который можно поставить на место; false - не тот результат или узел запрещен в файлах этого типа
        public bool CanPlace(ScriptPlace place, ScriptTemplate template, ScriptFileKind kind)
        {
            return ScriptSyntax.IsAllowed(template.Context, kind) && TryFit(place, template.CreateNode(), out _);
        }

#endregion


#region Nodes

        /// <summary>
        /// Новый узел: параметры <paramref name="source"/>, подходящие ему, сохраняются, у остальных - значения по умолчанию или
        /// <c>[]</c>. Совпадение - по имени параметра, затем по типу; числа без общего имени - только с такой же единицей
        /// (<c>m</c> / <c>cells</c>, <c>%</c>): угол не станет радиусом. Цепочка <c>or</c> / <c>and</c> меняется целиком. У
        /// команды сохраняются заголовок, ID строки и место в тексте.
        /// </summary>
        /// <param name="source">Прежний узел; null - нет.</param>
        public ScriptNode CreateNode(ScriptTemplate template, ScriptNode source = null)
        {
            var node = template.CreateNode();
            if (node is Command command && source is Command previous)
            {
                command.Title = previous.Title;
                command.LineId = previous.LineId;
                command.Location = previous.Location;
            }

            var sourceTemplate = Registry.ChooseTemplate(source);
            if (sourceTemplate == null)
                return node;

            var values = GetValues(sourceTemplate, source);
            if (IsList(template) && IsList(sourceTemplate) && template.Type != sourceTemplate.Type)
                ConvertChain(template, source.GetType(), values);

            // Параметры с типом от другого параметра - после него
            var parameters = template.Params.OrderBy(param => param.TypeSource != null).ToList();
            var filled = new HashSet<ScriptParam>();
            foreach (var param in parameters)
            {
                var same = values.FirstOrDefault(item => item.Param.Name == param.Name);
                if (TryMove(node, param, same, values))
                    filled.Add(param);
            }

            foreach (var param in parameters)
            {
                if (filled.Contains(param) || param.Default != null)
                    continue;

                foreach (var item in values.ToList())
                {
                    bool isNumber = IsNumber(item.Param) || IsNumber(param);
                    bool isSameUnit = !isNumber || GetUnit(sourceTemplate, item.Param) == GetUnit(template, param);
                    if (isSameUnit && TryMove(node, param, item, values))
                        break;
                }
            }

            return node;
        }

        // Заданные значения параметров без оберток
        private static List<ParamValue> GetValues(ScriptTemplate template, ScriptNode node)
        {
            return template.Params
                .Where(param => !node.IsUnset(param))
                .Select(param => new ParamValue(param, ScriptPlace.Unwrap(param.Field.GetValue(node))))
                .ToList();
        }

        private bool TryMove(
            ScriptNode node,
            ScriptParam param,
            ParamValue item,
            List<ParamValue> values)
        {
            if (item.Param == null || item.Param.IsBlock != param.IsBlock || item.Param.IsList != param.IsList)
                return false;

            // Блок и список - только целиком и того же типа
            var fitted = item.Value;
            bool isFit = param.IsBlock || param.IsList || param.IsRest
                ? param.FieldType.IsInstanceOfType(fitted)
                : TryFit(param, param.GetValueType(node), item.Value, out fitted);
            if (!isFit)
                return false;

            node.SetValue(param, fitted);
            values.Remove(item);
            return true;
        }

        private void ConvertChain(ScriptTemplate template, Type sourceType, List<ParamValue> values)
        {
            for (var i = 0; i < values.Count; i++)
            {
                if (values[i].Value?.GetType() == sourceType)
                    values[i] = new ParamValue(values[i].Param, CreateNode(template, (ScriptNode)values[i].Value));
            }
        }

        private static bool IsList(ScriptTemplate template)
        {
            return ScriptOperatorTool.GetKind(template) == ScriptOperatorKind.List;
        }

        private static bool IsNumber(ScriptParam param)
        {
            return param.Value is { } type && (type.Constant ?? type).IsNumber;
        }

        // Единица числа: знаки шаблона сразу после него (% у [Percent]%) или тип параметра-единицы за ним ([Size] [Unit])
        private static string GetUnit(ScriptTemplate template, ScriptParam param)
        {
            var parts = template.Lines.SelectMany(line => line.Parts).ToList();
            var next = parts.SkipWhile(part => part.Param != param).Skip(1).ToList();
            var text = next.FirstOrDefault()?.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)
                && next.FirstOrDefault(part => part.Param != null)?.Param is { } unit
                && IsUnit(unit))
                return unit.Value.Type.Name;

            return new string(text.TakeWhile(c => !char.IsWhiteSpace(c)).ToArray());
        }

        private static bool IsUnit(ScriptParam param)
        {
            return param.Value is { Kind: ScriptValueKind.Enum } type && type.Enum.Members.Any(member => member.IsSuffix);
        }

#endregion


#region Operators

        // or, and, except, в которые можно обернуть выражение на месте; пусто - нельзя
        public IReadOnlyList<ScriptTemplate> GetWrappers(ScriptPlace place, ScriptFileKind kind)
        {
            if (place.Type == null || place.IsUnset)
                return Array.Empty<ScriptTemplate>();

            var node = place.GetNode();
            return place.Type.Candidates
                .Where(template => ScriptOperatorTool.GetKind(template) != ScriptOperatorKind.None)
                .Where(template => CanPlace(place, template, kind))
                .Where(template => TryFit(template.Header.Params[0], template.Header.Params[0].Value, node, out _))
                .OrderBy(ScriptOperatorTool.GetOrder)
                .ToList();
        }

        // Выражение на месте - первым операндом нового узла, второй не задан
        public ScriptFile Wrap(ScriptFile file, ScriptPlace place, ScriptTemplate template)
        {
            var param = template.Header.Params[0];
            if (!TryFit(param, param.Value, place.GetNode(), out object operand))
                throw new ArgumentException($"{template} cannot contain {place.GetNode()}", nameof(template));

            var node = template.CreateNode();
            node.SetValue(param, operand);
            return Replace(file, place, node);
        }

        // Незаданный операнд в конец списка or / and; place - весь список (ScriptGroup.Place)
        public ScriptFile AddOperand(ScriptFile file, ScriptPlace place)
        {
            return Wrap(file, place, Registry.ChooseTemplate(place.GetNode()));
        }

        /// <summary>Операнды списка or / and; цепочка, вложенная с любой стороны, - одним списком.</summary>
        /// <param name="place">Весь список (<see cref="ScriptGroup.Place"/>).</param>
        public IReadOnlyList<ScriptPlace> GetOperands(ScriptPlace place)
        {
            var operands = new List<ScriptPlace>();
            CollectOperands(place.GetNode().GetType(), place, operands);
            return operands;
        }

        private void CollectOperands(Type type, ScriptPlace place, List<ScriptPlace> operands)
        {
            var node = place.IsUnset ? null : place.GetNode();
            if (node?.GetType() != type)
            {
                operands.Add(place);
                return;
            }

            foreach (var param in Registry.ChooseTemplate(node).Header.Params)
                CollectOperands(type, place.GetChild(param), operands);
        }

        /// <summary>Переставить операнд списка or / and; скобки цепочки остаются, где были.</summary>
        /// <param name="place">Весь список.</param>
        /// <param name="to">Номер после переноса.</param>
        public ScriptFile MoveOperand(ScriptFile file, ScriptPlace place, int from, int to)
        {
            var operands = GetOperands(place).ToList();
            var moved = operands[from];
            operands.RemoveAt(from);
            operands.Insert(to, moved);

            var values = new Queue<object>(operands.Select(item => item.IsUnset ? null : item.GetNode()));
            var type = place.GetNode().GetType();
            return Replace(file, place, FillOperands(type, place, values));
        }

        // Копия цепочки: на местах операндов слева направо - values; null - не задан
        private object FillOperands(Type type, ScriptPlace place, Queue<object> values)
        {
            var source = place.IsUnset ? null : place.GetNode();
            if (source?.GetType() != type)
                return values.Dequeue();

            var node = ((ScriptNode)source).Clone();
            foreach (var param in Registry.ChooseTemplate(source).Header.Params)
            {
                var child = place.GetChild(param);
                var value = Convert(child, FillOperands(type, child, values));
                if (value != null)
                    node.SetValue(param, value);
                else
                    ClearValue(node, param);
            }

            return node;
        }

        // Операнд or, and, except: без него оператор исчезает, остается второй операнд
        public bool IsOperand(ScriptPlace place)
        {
            return !place.IsVariableOwner
                && place.Parent is ScriptNode node
                && ScriptOperatorTool.GetKind(Registry.ChooseTemplate(node)) != ScriptOperatorKind.None;
        }

        // Есть что удалять: операнд или заданное значение. Команды - нет
        public bool CanDelete(ScriptPlace place)
        {
            return place.Type != null && (IsOperand(place) || !place.IsUnset);
        }

        // Удалить операнд; остальные выражения становятся незаданными
        public ScriptFile Delete(ScriptFile file, ScriptPlace place)
        {
            if (!IsOperand(place))
                return Replace(file, place, null);

            var parameters = Registry.ChooseTemplate(place.Parent).Header.Params;
            var rest = parameters.First(param => param.Field != place.Param.Field);
            var node = (ScriptNode)place.Parent;
            var value = node.IsUnset(rest) ? null : ScriptPlace.Unwrap(rest.Field.GetValue(node));
            return Replace(file, place.Container, value);
        }

#endregion


#region Text

        // Значение на месте в записи языка: для буфера обмена
        public string Print(ScriptPlace place)
        {
            CheckValue(place);
            return m_Language.Printer.PrintParamValue(place.Type, place.GetNode());
        }

        // Значение из записи языка; false - не подходит месту, причина в error
        public bool TryParse(
            ScriptPlace place,
            ScriptFileKind kind,
            string text,
            out object value,
            out string error)
        {
            CheckValue(place);
            if (!m_Language.Parser.TryParseValue(place.Type, kind, text, out value, out error))
                return false;

            var filters = place.IsVariableOwner || place.Param == null
                ? Array.Empty<IScriptValueFilter>()
                : place.Param.Filters;
            var parsed = value;
            error = filters.Select(filter => filter.Check(parsed)).FirstOrDefault(message => message != null);
            return error == null;
        }

        private static void CheckValue(ScriptPlace place)
        {
            if (place.Type == null)
                throw new ArgumentException(
                    "The place is not of a value: it is of a command or of an unknown property",
                    nameof(place));
        }

#endregion

        private readonly struct ParamValue
        {
            public readonly ScriptParam Param;
            public readonly object Value;

            public ParamValue(ScriptParam param, object value)
            {
                Param = param;
                Value = value;
            }
        }
    }
}
