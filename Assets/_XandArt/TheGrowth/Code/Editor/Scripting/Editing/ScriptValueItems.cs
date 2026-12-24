using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Model.Cards;
using TheGrowth.Model.GameScripts;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    // Что поставить на место: ровно одно из трех
    public sealed class ScriptValueChoice
    {
        // Узел по шаблону
        public ScriptTemplate Template { get; internal set; }

        // Готовое значение: переменная, enum, тег, конфиг, секция
        public object Value { get; internal set; }

        // Число или строка этого типа: вводится на месте
        public ScriptValueType Literal { get; internal set; }
    }

    /// <summary>
    /// Пункты всплывающего списка для места в скрипте: литералы, узлы подходящего типа по категориям
    /// (<see cref="ScriptCategory.Values"/>), переменные; для тегов, конфигов и секций - их реестр. Данные пункта -
    /// <see cref="ScriptValueChoice"/>.
    /// </summary>
    public sealed class ScriptValueItems
    {
        private const string LiteralGroup = "Value";
        private const string ThisFileGroup = "This file";

        private readonly ScriptProjectLanguage m_Language;
        private readonly ScriptTreeEditing m_Editing;

        public ScriptValueItems(ScriptProjectLanguage language)
        {
            m_Language = language;
            m_Editing = new ScriptTreeEditing(language);
        }

        public List<SearchPopupItem> Create(ScriptPlace place, ScriptFile file, ScriptFileKind kind)
        {
            var items = new List<SearchPopupItem>();
            if (place.Type == null)
                return items;

            AddLiterals(items, place, file, kind);
            AddTemplates(items, place, kind);
            AddVariables(items, place);
            return items;
        }

        /// <summary>
        /// Число или строка, которую правят на месте: она уже стоит или выбирать, кроме нее, нечего. null - нужен список.
        /// </summary>
        public static ScriptValueType GetInlineLiteral(ScriptPlace place, IReadOnlyList<SearchPopupItem> items)
        {
            var literals = items.Select(item => ((ScriptValueChoice)item.Value).Literal).Where(type => type != null).ToList();
            if (items.Count == 1 && literals.Count == 1)
                return literals[0];

            if (place.IsUnset)
                return null;

            var value = place.GetNode();
            var valueType = value is IConstant constant ? constant.ValueType : value?.GetType();
            return literals.FirstOrDefault(type => type.Type == valueType);
        }

#region Literals

        private void AddLiterals(List<SearchPopupItem> items, ScriptPlace place, ScriptFile file, ScriptFileKind kind)
        {
            var type = place.Type;
            switch (type.Kind)
            {
                case ScriptValueKind.Condition:
                case ScriptValueKind.Variable:
                case ScriptValueKind.Owner:
                    return;
                case ScriptValueKind.Evaluator:
                    if (type.Constant != null)
                        AddLiteral(items, place, type.Constant, file, kind, LiteralGroup);

                    return;
                case ScriptValueKind.Value:
                    foreach (var constant in type.Typed.Values.Select(typed => typed.Constant).Where(item => item != null))
                        AddLiteral(items, place, constant, file, kind, LiteralGroup);

                    return;
                default:
                    AddLiteral(items, place, type, file, kind, group: null);
                    return;
            }
        }

        private void AddLiteral(
            List<SearchPopupItem> items,
            ScriptPlace place,
            ScriptValueType type,
            ScriptFile file,
            ScriptFileKind kind,
            string group)
        {
            var current = GetCurrentLiteral(place);
            switch (type.Kind)
            {
                case ScriptValueKind.Boolean:
                    AddValue(items, place, type, "true", true, current, group);
                    AddValue(items, place, type, "false", false, current, group);
                    return;
                case ScriptValueKind.Enum:
                    foreach (var member in type.Enum.Members)
                        AddEnum(items, place, type, member, current, group);

                    return;
                case ScriptValueKind.Section:
                    AddSections(items, place, type, file, kind);
                    return;
                case ScriptValueKind.Content:
                    AddContent(items, place, type);
                    return;
            }

            // У типа есть ограничения: проверяется любое значение типа
            object sample = type.Kind == ScriptValueKind.String ? string.Empty : Activator.CreateInstance(type.Type);
            if (!TryFitLiteral(place, type, sample, out _))
                return;

            bool isText = type.Kind == ScriptValueKind.String;
            items.Add(new SearchPopupItem(isText ? "text" : "number", new ScriptValueChoice { Literal = type })
            {
                Group = group,
                Note = "type in place",
                IsCurrent = current != null && current.GetType() == type.Type,
            });
        }

        private static object GetCurrentLiteral(ScriptPlace place)
        {
            var value = place.IsUnset ? null : place.GetNode();
            return value is IConstant constant ? constant.Value : value;
        }

        // Текст поля для числа или строки type; на месте стоит другое - пусто
        public string GetLiteralText(ScriptPlace place, ScriptValueType type)
        {
            var current = GetCurrentLiteral(place);
            if (current == null || current.GetType() != type.Type)
                return string.Empty;

            return current as string ?? m_Language.Printer.PrintLiteral(type, current);
        }

        // Значение для места из текста поля; строка - без кавычек
        public bool TryParseLiteral(
            ScriptPlace place,
            ScriptValueType type,
            ScriptFileKind kind,
            string text,
            out object value,
            out string error)
        {
            value = null;
            error = null;
            object literal = text;
            bool isFraction = type.Kind is ScriptValueKind.Float or ScriptValueKind.Double;
            var number = isFraction ? text.Replace(',', '.') : text;
            if (type.Kind != ScriptValueKind.String
                && !m_Language.Parser.TryParseValue(type, kind, number, out literal, out error))
                return false;

            if (TryFitLiteral(place, type, literal, out value))
                return true;

            error = $"{text} is not allowed here";
            return false;
        }

        private void AddEnum(
            List<SearchPopupItem> items,
            ScriptPlace place,
            ScriptValueType type,
            ScriptEnumMember member,
            object current,
            string group)
        {
            var item = AddValue(items, place, type, member.PrintText, member.Value, current, group);
            if (item == null || member.Token == null)
                return;

            item.Note = member.Name;
            item.CreateContent = () => new Label(ScriptValueTool.FormatSign(member.Token));
        }

        // null - не подходит месту
        private SearchPopupItem AddValue(
            List<SearchPopupItem> items,
            ScriptPlace place,
            ScriptValueType type,
            string name,
            object value,
            object current,
            string group)
        {
            if (!TryFitLiteral(place, type, value, out object fitted))
                return null;

            var item = new SearchPopupItem(name, new ScriptValueChoice { Value = fitted })
            {
                Group = group,
                IsCurrent = value.Equals(current),
            };
            items.Add(item);
            return item;
        }

        /// <summary>Литерал там, где ждут значение, - константа.</summary>
        /// <param name="type">Тип литерала, а не места.</param>
        private bool TryFitLiteral(ScriptPlace place, ScriptValueType type, object literal, out object fitted)
        {
            var value = place.Type.IsNode
                ? Activator.CreateInstance(typeof(Constant<>).MakeGenericType(type.Type), literal)
                : literal;
            return m_Editing.TryFit(place, value, out fitted);
        }

        private void AddContent(List<SearchPopupItem> items, ScriptPlace place, ScriptValueType type)
        {
            var resolver = m_Language.Parser.Content;
            var current = GetCurrentLiteral(place);
            string currentId = null;
            if (current != null)
                resolver.TryGetId(current, out currentId);

            var found = type.Type == typeof(Tag)
                ? TagPicker.CreateItems(m_Language.Tags, currentId)
                : CreateAssetItems(type.Type, currentId);
            foreach (var item in found)
            {
                if (resolver.TryResolve(type.Type, item.Name, out object value)
                    && TryFitLiteral(place, type, value, out object fitted))
                    items.Add(CopyWith(item, new ScriptValueChoice { Value = fitted }));
            }
        }

        private IEnumerable<SearchPopupItem> CreateAssetItems(Type type, string currentId)
        {
            var assets = m_Language.Content?.Assets ?? Array.Empty<ContentAsset>();
            return assets
                .Where(asset => asset != null && type.IsInstanceOfType(asset) && !string.IsNullOrEmpty(asset.Id))
                .Select(asset => new SearchPopupItem(asset.Id) { IsCurrent = asset.Id == currentId });
        }

        private static SearchPopupItem CopyWith(SearchPopupItem item, ScriptValueChoice choice)
        {
            return new SearchPopupItem(item.Name, choice)
            {
                Group = item.Group,
                Note = item.Note,
                Description = item.Description,
                IsCurrent = item.IsCurrent,
                CreateContent = item.CreateContent,
            };
        }

        // Секции этого файла, затем остальных файлов того же типа
        private void AddSections(
            List<SearchPopupItem> items,
            ScriptPlace place,
            ScriptValueType type,
            ScriptFile file,
            ScriptFileKind kind)
        {
            var current = GetCurrentLiteral(place);
            foreach (var section in file.Sections)
            {
                var item = AddValue(items, place, type, section.Name, new SectionRef(section.Name), current, ThisFileGroup);
                if (item != null)
                    item.Description = section.Title ?? GetSectionDescription(section.Name);
            }

            var scripts = m_Language.Content?.Scripts ?? Array.Empty<ScriptFileEntry>();
            foreach (var entry in scripts.Where(entry => entry.Text != null && entry.Kind == kind && entry.Id != file.Id))
            {
                foreach (var (name, _) in ContentValidator.FindSections(entry.Text.text))
                {
                    var target = new SectionRef(entry.Id, name);
                    var item = AddValue(items, place, type, target.ToString(), target, current, entry.Id);
                    if (item != null)
                        item.Description = GetSectionDescription(name);
                }
            }
        }

        // Хук или игровое событие; у своей секции описания нет
        private static string GetSectionDescription(string name)
        {
            return CardHooks.All.Concat(GameEvents.All).FirstOrDefault(section => section.Name == name)?.Description;
        }

#endregion


#region Nodes

        private void AddTemplates(List<SearchPopupItem> items, ScriptPlace place, ScriptFileKind kind)
        {
            var current = place.IsUnset ? null : m_Language.Parser.Registry.ChooseTemplate(place.GetNode());
            var templates = place.Type.Candidates
                .Where(template => m_Editing.CanPlace(place, template, kind))
                .OrderBy(GetCategoryIndex)
                .ThenBy(ScriptTemplateLabel.GetText, StringComparer.Ordinal);
            foreach (var template in templates)
            {
                items.Add(new SearchPopupItem(
                    ScriptTemplateLabel.GetText(template),
                    new ScriptValueChoice { Template = template })
                {
                    Group = template.Category ?? "Other",
                    Description = template.Description,
                    IsCurrent = template == current,
                    CreateContent = () => new ScriptTemplateLabel(template),
                });
            }
        }

        // Категории нет только у тестовых узлов: они в конце
        private static int GetCategoryIndex(ScriptTemplate template)
        {
            for (var i = 0; i < ScriptCategory.Values.Count; i++)
            {
                if (ScriptCategory.Values[i] == template.Category)
                    return i;
            }

            return ScriptCategory.Values.Count;
        }

        // $имя и [владелец].имя: владелец прежней переменной остается, иначе не задан
        private void AddVariables(List<SearchPopupItem> items, ScriptPlace place)
        {
            var resolver = m_Language.Parser.Variables;
            if (resolver == null || place.Type.Kind == ScriptValueKind.Owner)
                return;

            string current = null;
            object owner = null;
            if (!place.IsUnset)
                resolver.TryGetReference(place.GetNode(), out current, out owner);

            owner ??= resolver.OwnerType != null ? new UnsetOwner(resolver.OwnerType) : null;
            var values = new Dictionary<string, object>();
            var found = VariablePicker.CreateItems(
                m_Language.Variables,
                scope: null,
                current,
                filter: declaration => TryCreateVariable(place, declaration, owner, values));

            // Для записи - только переменные: группы по областям; среди узлов - одной группой
            bool isTarget = place.Type.Kind == ScriptValueKind.Variable;
            foreach (var item in found)
            {
                m_Language.Variables.TryGet(item.Name, out VariableDeclaration declaration);
                var copy = CopyWith(item, new ScriptValueChoice { Value = values[item.Name] });
                copy.CreateContent = () => new ScriptTemplateLabel(declaration);
                if (!isTarget)
                {
                    copy.Group = ScriptCategory.Variables;
                    copy.Note = $"{item.Group} · {item.Note}";
                }

                items.Add(copy);
            }
        }

        private bool TryCreateVariable(
            ScriptPlace place,
            VariableDeclaration declaration,
            object owner,
            Dictionary<string, object> values)
        {
            var resolver = m_Language.Parser.Variables;
            var variableOwner = declaration.Scope == VariableScope.Card ? owner : null;
            if (!resolver.TryResolve(declaration.Name, variableOwner, place.Type.Type, out object variable, out _)
                || !m_Editing.TryFit(place, variable, out object fitted))
                return false;

            values.Add(declaration.Name, fitted);
            return true;
        }

#endregion
    }
}
