using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правка значений мышью: клик по параметру или словам узла - список или поле на месте, ✕ и "+ operand" у блоков,
    /// контекстное меню. Сами правки - <see cref="ScriptTreeEditing"/>, запись - <see cref="ScriptFileView.Edit"/>.
    /// </summary>
    internal sealed class ScriptValueEditing
    {
        private const string EditName = "Edit Script Value";
        private const float ListWidth = 350f;

        private readonly ScriptFileView m_File;
        private readonly ScriptFileKind m_Kind;

        public ScriptValueEditing(ScriptFileView file, ScriptFileKind kind)
        {
            m_File = file;
            m_Kind = kind;
            var view = file.View;
            view.SegmentClicked += HandleSegment;
            view.DeleteRequested += HandleDelete;
            view.OperandRequested += block => AddOperand(block.Place);
            view.MenuOpening += FillMenu;
        }

        private ScriptTreeEditing Tree => new ScriptTreeEditing(m_File.Language);

        private ScriptDocument Document => m_File.View.Document;

        // Команды и неразобранные строки удаляет ScriptLineEditing
        private void HandleDelete(ScriptBlock block)
        {
            if (block.Command == null && !block.IsBroken)
                Delete(block.Place);
        }

        private bool Edit(string undoName, ScriptPlace place, Func<ScriptFile, ScriptFile> change)
        {
            return m_File.Edit(undoName, GetPath(place), change);
        }

        // Блок места после правки: сам блок или тот, что появится под строкой (or, набор)
        private string GetPath(ScriptPlace place)
        {
            var block = m_File.View.Selected;
            if (block == null || place.Equals(block.Place) || place.Param == null)
                return block?.Path;

            return block.GetChildPath(place.Param, place.Index);
        }

        private void AddOperand(ScriptPlace place)
        {
            Edit("Add Script Operand", place, script => Tree.AddOperand(script, place));
        }

#region Choosing

        private void HandleSegment(ScriptSegmentView segment)
        {
            var place = segment.Segment.Place;
            var items = new ScriptValueItems(m_File.Language);
            var choices = items.Create(place, Document.File, m_Kind);
            var literal = ScriptValueItems.GetInlineLiteral(place, choices);
            if (literal != null)
                BeginInput(segment, literal, choices);
            else
                OpenList(segment, choices);
        }

        private void OpenList(ScriptSegmentView segment, IReadOnlyList<SearchPopupItem> choices)
        {
            var name = ScriptValueTool.GetTypeName(segment.Segment.Place.Type);
            m_File.Input.OpenList(
                segment,
                choices,
                value => Pick(segment, (ScriptValueChoice)value, choices),
                $"Search {name}",
                ListWidth);
        }

        private void Pick(ScriptSegmentView segment, ScriptValueChoice choice, IReadOnlyList<SearchPopupItem> choices)
        {
            var place = segment.Segment.Place;
            if (choice.Literal != null)
                BeginInput(segment, choice.Literal, choices);
            else if (choice.Template != null)
                Edit(EditName, place, script => Tree.SetNode(script, place, choice.Template));
            else
                Edit(EditName, place, script => Tree.Replace(script, place, choice.Value));
        }

        private void BeginInput(ScriptSegmentView segment, ScriptValueType type, IReadOnlyList<SearchPopupItem> choices)
        {
            var place = segment.Segment.Place;
            var items = new ScriptValueItems(m_File.Language);
            m_File.Input.BeginInput(
                items.GetLiteralText(place, type),
                text => WriteLiteral(place, type, text),
                field =>
                {
                    if (choices.Count > 1)
                        field.AddListButton(() => OpenList(segment, choices));

                    segment.BeginEdit(field);
                },
                segment.EndEdit);
        }

        // Причина, по которой текст не подходит; null - подходит
        private string WriteLiteral(ScriptPlace place, ScriptValueType type, string text)
        {
            var items = new ScriptValueItems(m_File.Language);
            if (!items.TryParseLiteral(place, type, m_Kind, text, out object value, out string error))
                return error;

            Edit(EditName, place, script => Tree.Replace(script, place, value));
            return null;
        }

#endregion


#region Menu

        private void FillMenu(DropdownMenu menu, ScriptBlock block, ScriptPlace place)
        {
            if (place == null || m_File.Language == null)
                return;

            var tree = Tree;
            menu.AppendAction("Copy", _ => Copy(place), GetStatus(!place.IsUnset));

            bool isEditable = m_File.View.IsEditable;
            menu.AppendAction("Cut", _ => Cut(place), GetStatus(isEditable && CanCut(place)));
            var buffer = EditorGUIUtility.systemCopyBuffer;
            bool canPaste = tree.TryParse(place, m_Kind, buffer, out _, out _);
            menu.AppendAction("Paste", _ => Paste(place), GetStatus(isEditable && canPaste));
            menu.AppendAction("Delete", _ => Delete(place), GetStatus(isEditable && tree.CanDelete(place)));

            var wrappers = tree.GetWrappers(place, m_Kind);
            if (wrappers.Count == 0)
                return;

            menu.AppendSeparator();
            foreach (var template in wrappers)
            {
                menu.AppendAction(
                    $"Wrap in {ScriptTemplateLabel.GetText(template)}",
                    _ => Edit("Wrap Script Value", place, script => tree.Wrap(script, place, template)),
                    GetStatus(isEditable));
            }
        }

        internal static DropdownMenuAction.Status GetStatus(bool isEnabled)
        {
            return isEnabled ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;
        }

        public void Copy(ScriptPlace place)
        {
            if (!place.IsUnset)
                EditorGUIUtility.systemCopyBuffer = Tree.Print(place);
        }

        private bool CanCut(ScriptPlace place)
        {
            return !place.IsUnset && Tree.CanDelete(place);
        }

        public void Cut(ScriptPlace place)
        {
            if (!CanCut(place))
                return;

            var text = Tree.Print(place);
            if (Delete(place, "Cut Script Value"))
                EditorGUIUtility.systemCopyBuffer = text;
        }

        public void Paste(ScriptPlace place)
        {
            var text = EditorGUIUtility.systemCopyBuffer;
            if (Tree.TryParse(place, m_Kind, text, out object value, out string error))
                Edit("Paste Script Value", place, script => Tree.Replace(script, place, value));
            else
                m_File.ShowError($"The clipboard is not pasted: {error}");
        }

        // Удаленного операнда больше нет: выбирается блок, в котором он стоял
        public bool Delete(ScriptPlace place, string undoName = "Delete Script Value")
        {
            if (!Tree.CanDelete(place))
                return false;

            var target = Tree.IsOperand(place) ? place.Container : place;
            var block = m_File.View.Selected;
            var path = target != place && place.Equals(block?.Place) ? block.Parent?.Path : GetPath(target);
            return m_File.Edit(undoName, path, script => Tree.Delete(script, place));
        }

#endregion
    }
}
