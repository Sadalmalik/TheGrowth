using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Tests.EditMode.Content;
using TheGrowth.Tests.EditMode.Variables;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Конфиг сущности с тегами и переменными, каталоги; шаги Undo каждой правки - отдельные
    public sealed class ControlsTestKit : IDisposable
    {
        private readonly ContentTestKit m_Content = new ContentTestKit();

        public ControlsTestKit(IEnumerable<string> tags = null, params EntityVariable[] variables)
        {
            Model = m_Content.Asset<EntityModel>("Card");
            Model.TagList.AddRange(tags ?? Array.Empty<string>());
            Model.VariableList.AddRange(variables);
            Serialized = new SerializedObject(Model);

            var declarations = m_Content.Asset<TagDeclarations>("Tags");
            declarations.SetTags(new[]
            {
                new TagDeclaration("Hero", "Hero card"),
                new TagDeclaration("Monster", "Monster card", Color.yellow),
                new TagDeclaration("Exit"),
            });
            Tags = new TagCatalog(new[] { declarations });

            Variables = VariableTestKit.Catalog(
                m_Content,
                VariableTestKit.Standard()
                    .Append(new VariableDeclaration("is_open", VariableScope.Card, VariableType.Bool, "true"))
                    .Append(new VariableDeclaration("title", VariableScope.Card, VariableType.String, "Door"))
                    .ToArray());
        }

        public EntityModel Model { get; }

        public SerializedObject Serialized { get; }

        public TagCatalog Tags { get; }

        public VariableCatalog Variables { get; }

        public SerializedProperty TagsProperty => Serialized.FindProperty("m_Tags");

        public SerializedProperty VariablesProperty => Serialized.FindProperty("m_Variables");

        // Правка с отдельным шагом Undo, как у события ввода в редакторе
        public static void Step(Action edit)
        {
            Undo.IncrementCurrentGroup();
            edit();
            Undo.FlushUndoRecordObjects();
        }

        // Окно с элементом; тест ждет кадр, пока элемент получит размеры (IsLaidOut)
        public static EditorWindow OpenWindow(VisualElement content)
        {
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            window.rootVisualElement.Add(content);
            window.Show();
            return window;
        }

        public static bool IsLaidOut(VisualElement element)
        {
            return element.layout.height > 0f;
        }

        // Нажать и отпустить на месте element: цель каждого события панель находит под указателем, как в редакторе
        public static void Click(VisualElement element)
        {
            var root = element.panel.visualTree;
            var position = element.worldBound.center;
            SendPointer(root, EventType.MouseDown, position);
            SendPointer(root, EventType.MouseUp, position);
        }

        // Кадры до выполнения условия, не дольше пяти секунд: планировщик панели и слежение работают по времени
        public static IEnumerator WaitFor(Func<bool> isDone)
        {
            var end = EditorApplication.timeSinceStartup + 5.0;
            while (!isDone() && EditorApplication.timeSinceStartup < end)
                yield return null;
        }

        // Нажатие без открытия меню: оно ждало бы выбора
        public static void PressDropdown(VisualElement field)
        {
            field.RegisterCallback<PointerDownEvent>(evt => evt.StopImmediatePropagation(), TrickleDown.TrickleDown);
            SendPointer(field.panel.visualTree, EventType.MouseDown, field.worldBound.center);
        }

        public static void SendPointer(VisualElement root, EventType type, Vector2 position)
        {
            var source = new Event { type = type, mousePosition = position, button = 0, clickCount = 1 };
            using (EventBase evt = type switch
            {
                EventType.MouseDown => PointerDownEvent.GetPooled(source),
                EventType.MouseUp => PointerUpEvent.GetPooled(source),
                _ => PointerMoveEvent.GetPooled(source),
            })
            {
                root.SendEvent(evt);
            }
        }

        public static bool HasError(VisualElement element)
        {
            return element.ClassListContains(EditorControlTool.ErrorClass);
        }

        public void Dispose()
        {
            Undo.ClearUndo(Model);
            Serialized.Dispose();
            m_Content.Dispose();
        }
    }
}
