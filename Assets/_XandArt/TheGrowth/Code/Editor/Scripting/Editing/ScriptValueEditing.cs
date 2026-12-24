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
        private ScriptLiteralField m_Field;
        private SearchPopup m_Popup;

        public ScriptValueEditing(ScriptFileView file, ScriptFileKind kind)
        {
            m_File = file;
            m_Kind = kind;
            var view = file.View;
            view.SegmentClicked += HandleSegment;
            view.DeleteRequested += block => Delete(block.Place);
            view.OperandRequested += block => AddOperand(block.Place);
            view.MenuOpening += FillMenu;
        }

        private ScriptTreeEditing Tree => new ScriptTreeEditing(m_File.Language);

        private ScriptDocument Document => m_File.View.Document;

        // Закрыть список и поле без записи: строки, к которым они привязаны, сейчас исчезнут
        public void Close()
        {
            var popup = m_Popup;
            m_Popup = null;
            if (popup != null)
                popup.Close();

            m_Field?.Cancel();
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
            Close();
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
            var document = Document;
            var window = EditorWindow.focusedWindow;
            var name = ScriptValueTool.GetTypeName(segment.Segment.Place.Type);
            m_Popup = SearchPopup.Open(
                segment,
                choices,
                item =>
                {
                    m_Popup = null;

                    // Скрипт перерисован, пока список был открыт: выбирали для прежнего текста
                    if (Document != document)
                        return;

                    if (window != null)
                        window.Focus();

                    Pick(segment, (ScriptValueChoice)item.Value, choices);
                },
                $"Search {name}",
                "Nothing fits here",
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
            m_Field = new ScriptLiteralField(
                items.GetLiteralText(place, type),
                text => WriteLiteral(place, type, text),
                () => EndInput(segment));
            if (choices.Count > 1)
                m_Field.AddListButton(() => OpenList(segment, choices));

            segment.BeginEdit(m_Field);
            m_Field.FocusInput();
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

        private void EndInput(ScriptSegmentView segment)
        {
            m_Field = null;
            segment.EndEdit();
        }

#endregion


#region Menu

        private void FillMenu(DropdownMenu menu, ScriptBlock block, ScriptPlace place)
        {
            if (place == null || m_File.Language == null)
                return;

            var tree = Tree;
            menu.AppendAction(
                "Copy",
                _ => EditorGUIUtility.systemCopyBuffer = tree.Print(place),
                GetStatus(!place.IsUnset));

            bool isEditable = m_File.View.IsEditable;
            var buffer = EditorGUIUtility.systemCopyBuffer;
            bool canPaste = tree.TryParse(place, m_Kind, buffer, out object pasted, out _);
            menu.AppendAction(
                "Paste",
                _ => Edit("Paste Script Value", place, script => tree.Replace(script, place, pasted)),
                GetStatus(isEditable && canPaste));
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

        private static DropdownMenuAction.Status GetStatus(bool isEnabled)
        {
            return isEnabled ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;
        }

        // Удаленного операнда больше нет: выбирается блок, в котором он стоял
        private void Delete(ScriptPlace place)
        {
            var target = Tree.IsOperand(place) ? place.Container : place;
            var block = m_File.View.Selected;
            var path = target != place && place.Equals(block?.Place) ? block.Parent?.Path : GetPath(target);
            m_File.Edit("Delete Script Value", path, script => Tree.Delete(script, place));
        }

#endregion
    }
}
