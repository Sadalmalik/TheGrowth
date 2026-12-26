using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правка строк мышью и клавишами: каталог команд, перенос, ✕, буфер обмена, комментирование, заголовки <c>///</c>, секции и
    /// свойства. Сами правки - <see cref="ScriptCommandEditing"/> и <see cref="ScriptSectionEditing"/>, запись -
    /// <see cref="ScriptFileView.Edit(string, Func{ScriptFile, ScriptEdit})"/>.
    /// </summary>
    internal sealed class ScriptLineEditing
    {
        private const string CopyCommand = "Copy";
        private const string CutCommand = "Cut";
        private const string PasteCommand = "Paste";
        private const string DuplicateCommand = "Duplicate";
        private const string DeleteCommand = "Delete";

        // Клавиша Del; DeleteCommand - пункт меню Edit
        private const string SoftDeleteCommand = "SoftDelete";

        private const float CommandListWidth = 460f;
        private const float SectionListWidth = 300f;

        private readonly ScriptFileView m_File;
        private readonly ScriptFileKind m_Kind;
        private readonly ScriptValueEditing m_Values;

        public ScriptLineEditing(ScriptFileView file, ScriptFileKind kind, ScriptValueEditing values)
        {
            m_File = file;
            m_Kind = kind;
            m_Values = values;
            var view = file.View;
            view.CommandRequested += OpenCommands;
            view.SectionRequested += OpenSections;
            view.MoveRequested += Move;
            view.DeleteRequested += Delete;
            view.MenuOpening += FillMenu;
            view.SectionMenuOpening += FillSectionMenu;
            file.RegisterCallback<ValidateCommandEvent>(HandleValidate);
            file.RegisterCallback<ExecuteCommandEvent>(HandleExecute);
            view.RegisterCallback<KeyDownEvent>(HandleKeyDown);
        }

        private ScriptView View => m_File.View;

        private ScriptCommandEditing Commands => new ScriptCommandEditing(m_File.Language, m_Kind);

        private ScriptSectionEditing Sections => new ScriptSectionEditing(m_File.Language);

        // Кнопка, по которой кликнули, исчезнет: фокус - редактору, чтобы дальше работали клавиши
        private bool Edit(string undoName, Func<ScriptFile, ScriptEdit> change)
        {
            View.Focus();
            return m_File.Edit(undoName, change);
        }

#region Adding

        private void OpenCommands(ScriptPlace list, int index, VisualElement anchor)
        {
            var items = ScriptTemplateItems.CreateCommands(m_File.Language.Parser.Registry, m_Kind);
            m_File.Input.OpenList(
                anchor,
                items,
                value => Edit("Add Script Command", script => Commands.Create(script, list, index, (ScriptTemplate)value)),
                "Search command",
                CommandListWidth);
        }

        private void OpenSections(VisualElement anchor)
        {
            var document = View.Document;
            var role = GetRole(document.FileId);
            var items = ScriptSectionItems.Create(m_File.Language.Parser.Registry, document.File, role);
            m_File.Input.OpenList(
                anchor,
                items,
                value => AddSection((ScriptSectionChoice)value, anchor),
                "Search hook or property",
                SectionListWidth,
                isRightAligned: true);
        }

        private ScriptFileRole GetRole(string fileId)
        {
            var assets = m_File.Language.Content?.Assets ?? Array.Empty<ContentAsset>();
            return ScriptFileRoleTool.GetRole(assets, fileId, m_Kind);
        }

        private void AddSection(ScriptSectionChoice choice, VisualElement anchor)
        {
            if (choice.Property != null)
                Edit("Add Script Property", script => Sections.AddProperty(script, choice.Property));
            else if (choice.Section != null)
                Edit("Add Script Section", script => Sections.AddSection(script, choice.Section));
            else
                BeginInput(View, View.IndexOf(anchor), "Section", string.Empty, WriteSection);
        }

        private string WriteSection(string name)
        {
            name = name.Trim();
            var error = ScriptSectionEditing.GetNameError(View.Document.File, name);
            if (error == null)
                m_File.Edit("Add Script Section", script => Sections.AddSection(script, name));

            return error;
        }

        // Строка с подписью и полем ввода; submit возвращает причину, если текст не подходит
        private void BeginInput(
            VisualElement parent,
            int index,
            string caption,
            string text,
            Func<string, string> submit,
            Action closed = null)
        {
            var row = new VisualElement();
            row.AddToClassList("script-input");
            row.Add(new Label(caption));
            m_File.Input.BeginInput(
                text,
                submit,
                field =>
                {
                    field.AddToClassList("script-input__field");
                    row.Add(field);
                    parent.hierarchy.Insert(index, row);
                },
                () =>
                {
                    row.RemoveFromHierarchy();
                    closed?.Invoke();
                });
        }

#endregion


#region Actions

        private void Move(ScriptBlock block, ScriptDropSlot slot)
        {
            var list = slot.Group.Place;
            if (block.Command != null)
            {
                Edit("Move Script Command", script => Commands.Move(script, block.Place, list, slot.Index));
                return;
            }

            var from = slot.Group.Blocks.ToList().IndexOf(block);
            var to = RowReorderTool.GetTargetIndex(from, slot.Index);
            View.Focus();
            m_File.Edit(
                "Move Script Operand",
                $"{block.Parent.Path}/{to}",
                script => new ScriptTreeEditing(m_File.Language).MoveOperand(script, list, from, to));
        }

        // Выражения удаляет ScriptValueEditing
        private void Delete(ScriptBlock block)
        {
            if (block.Command != null)
                Edit("Delete Script Command", script => Commands.Delete(script, block.Place));
            else if (block.IsBroken)
                Delete(block.Section);
        }

        private void Delete(ScriptSectionBlock section)
        {
            Edit("Delete Script Section", script => Sections.Delete(script, section));
        }

        private void Copy(ScriptBlock block)
        {
            EditorGUIUtility.systemCopyBuffer = Commands.Print(block.Place);
        }

        // Неразобранную строку не вставить обратно: вырезать ее - потерять
        private void Cut(ScriptBlock block)
        {
            var text = Commands.Print(block.Place);
            if (!m_File.Language.Parser.TryParseCommands(m_Kind, text, out _, out string error))
                m_File.ShowError($"The block is not cut, it could not be pasted back: {error}");
            else if (Edit("Cut Script Command", script => Commands.Delete(script, block.Place)))
                EditorGUIUtility.systemCopyBuffer = text;
        }

        private void Paste(ScriptPlace list, int index)
        {
            var text = EditorGUIUtility.systemCopyBuffer;
            if (m_File.Language.Parser.TryParseCommands(m_Kind, text, out IReadOnlyList<Command> commands, out string error))
                Edit("Paste Script Commands", script => Commands.Insert(script, list, index, commands));
            else
                m_File.ShowError($"The clipboard is not pasted: {error}");
        }

        private void PasteAfter(ScriptBlock block)
        {
            Paste(block.Place.GetList(), block.Place.Index.Value + 1);
        }

        private void Duplicate(ScriptBlock block)
        {
            Edit("Duplicate Script Command", script => Commands.Duplicate(script, block.Place));
        }

        private void ToggleComment(ScriptBlock block)
        {
            if (block.Command is not Comment)
            {
                Edit("Comment Out Script Command", script => Commands.CommentOut(script, block.Place));
                return;
            }

            if (Commands.TryUncomment(View.Document.File, block.Place, out ScriptEdit edit, out string error))
                Edit("Uncomment Script Command", _ => edit);
            else
                m_File.ShowError($"The comment is not a command: {error}");
        }

        private void NameBlock(ScriptBlock block)
        {
            var view = View.FindView(block);
            view.TitleRow?.AddToClassList("growth-hidden");
            BeginInput(
                view,
                0,
                ScriptSyntax.TitlePrefix,
                block.Title ?? string.Empty,
                text =>
                {
                    m_File.Edit("Name Script Block", script => Commands.SetTitle(script, block.Place, text));
                    return null;
                },
                () => view.TitleRow?.RemoveFromClassList("growth-hidden"));
        }

        private void NameSection(ScriptSectionView view)
        {
            var section = view.Section;
            BeginInput(
                view,
                0,
                ScriptSyntax.TitlePrefix,
                section.Title ?? string.Empty,
                text =>
                {
                    var selectedPath = View.Selected?.Path;
                    m_File.Edit("Name Script Section", script => Sections.SetTitle(script, section, text, selectedPath));
                    return null;
                });
        }

#endregion


#region Menu

        private void FillMenu(DropdownMenu menu, ScriptBlock block, ScriptPlace place)
        {
            if (m_File.Language == null)
                return;

            var editStatus = ScriptValueEditing.GetStatus(View.IsEditable);
            if (place == null && block.Command == null)
                menu.AppendAction("Delete", _ => Delete(block), editStatus);
            else if (place == null)
                AddCommandActions(menu, block, editStatus);

            if (FindLink(block, place) is not { } target)
                return;

            menu.AppendSeparator();
            menu.AppendAction("Go to section", _ => View.OpenLink(target));
        }

        private void AddCommandActions(DropdownMenu menu, ScriptBlock block, DropdownMenuAction.Status editStatus)
        {
            bool isComment = block.Command is Comment;
            menu.AppendAction("Copy", _ => Copy(block));
            menu.AppendAction("Cut", _ => Cut(block), editStatus);
            menu.AppendAction("Paste", _ => PasteAfter(block), editStatus);
            menu.AppendAction("Duplicate", _ => Duplicate(block), editStatus);
            menu.AppendAction("Delete", _ => Delete(block), editStatus);
            menu.AppendSeparator();
            menu.AppendAction("Insert below…", _ => InsertBelow(block), editStatus);

            // Заголовок над комментарием - ошибка структуры файла
            var nameStatus = isComment ? DropdownMenuAction.Status.Disabled : editStatus;
            menu.AppendAction("Name block…", _ => NameBlock(block), nameStatus);
            menu.AppendAction(isComment ? "Uncomment" : "Comment out", _ => ToggleComment(block), editStatus);
        }

        private void InsertBelow(ScriptBlock block)
        {
            OpenCommands(block.Place.GetList(), block.Place.Index.Value + 1, View.FindView(block).Head);
        }

        // Секция под курсором или та, которую вызывает команда; null - ссылки нет
        private static SectionRef? FindLink(ScriptBlock block, ScriptPlace place)
        {
            var link = block.Rows[0].Segments.FirstOrDefault(segment => segment.Kind == ScriptSegmentKind.Link);
            bool isTarget = link != null && (place == null || place.Equals(link.Place));
            return isTarget && link.Place.GetValue() is SectionRef { IsEmpty: false } target ? target : null;
        }

        private void FillSectionMenu(DropdownMenu menu, ScriptSectionView view)
        {
            var section = view.Section;
            var editStatus = ScriptValueEditing.GetStatus(View.IsEditable);
            if (section.Section != null)
                menu.AppendAction("Paste", _ => Paste(section.Group.Place, section.Section.Commands.Count), editStatus);

            menu.AppendAction("Name block…", _ => NameSection(view), editStatus);
            menu.AppendAction("Delete", _ => Delete(section), editStatus);
        }

#endregion


#region Keys

        // Нечего выполнить - событие все равно остается здесь: Unity удалила бы выбранный ассет или объект сцены
        private void HandleValidate(ValidateCommandEvent evt)
        {
            if (IsAddressed(evt.commandName, evt.target))
                evt.StopPropagation();
        }

        private void HandleExecute(ExecuteCommandEvent evt)
        {
            if (!IsAddressed(evt.commandName, evt.target))
                return;

            evt.StopPropagation();
            FindAction(evt.commandName, evt.target)?.Invoke();
        }

        // Фокус - внутри редактора (блоки, кнопки, шапка), но не в поле ввода: у него свои копирование и вставка
        private static bool IsAddressed(string command, IEventHandler target)
        {
            bool isKnown = command
                is CopyCommand
                or CutCommand
                or PasteCommand
                or DuplicateCommand
                or DeleteCommand
                or SoftDeleteCommand;
            return isKnown && (target as VisualElement)?.GetFirstOfType<TextField>() == null;
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            bool isSlash = evt.keyCode is KeyCode.Slash or KeyCode.KeypadDivide;
            if (!isSlash || !evt.actionKey)
                return;

            if (!IsKeyTarget(evt.target) || !View.IsEditable || View.Selected.Command == null)
                return;

            evt.StopPropagation();
            ToggleComment(View.Selected);
        }

        // Не поле ввода; блок выбран и виден: удалить свернутое вслепую нельзя
        private bool IsKeyTarget(IEventHandler target)
        {
            return target == View && View.Selected != null && View.IsUnfolded(View.FindView(View.Selected));
        }

        // null - выполнить нечего или сейчас нельзя
        private Action FindAction(string command, IEventHandler target)
        {
            bool isAllowed = View.IsEditable || command == CopyCommand;
            if (!isAllowed || !IsKeyTarget(target))
                return null;

            var block = View.Selected;
            if (block.Command != null)
            {
                return command switch
                {
                    CopyCommand => () => Copy(block),
                    CutCommand => () => Cut(block),
                    PasteCommand => () => PasteAfter(block),
                    DuplicateCommand => () => Duplicate(block),
                    DeleteCommand or SoftDeleteCommand => () => Delete(block),
                    _ => null,
                };
            }

            if (block.IsBroken)
                return command is DeleteCommand or SoftDeleteCommand ? () => Delete(block) : null;

            return command switch
            {
                CopyCommand => () => m_Values.Copy(block.Place),
                CutCommand => () => m_Values.Cut(block.Place),
                PasteCommand => () => m_Values.Paste(block.Place),
                DeleteCommand or SoftDeleteCommand => () => m_Values.Delete(block.Place),
                _ => null,
            };
        }

#endregion
    }
}
