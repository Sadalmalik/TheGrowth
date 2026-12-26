using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Файл проекта в окне Inspector: переимпорт внутри записи создает редактор заново, и он читает файл до конца записи
    public sealed class ScriptInspectorUndoTests
    {
        private const string First = "S:\n    add 1 to turns left\n";
        private const string Second = "S:\n    add 2 to turns left\n";
        private const string Third = "S:\n    add 3 to turns left\n";

        private string m_Path;
        private EditorWindow m_Window;
        private UnityEngine.Object m_Selected;

        [SetUp]
        public void SetUp()
        {
            m_Path = $"Assets/Test_{Guid.NewGuid():N}{ScriptSyntax.ScriptExtension}";
            File.WriteAllText(m_Path, First);
            AssetDatabase.ImportAsset(m_Path);
            m_Selected = Selection.activeObject;
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.InspectorWindow");
            m_Window = (EditorWindow)ScriptableObject.CreateInstance(type);
            m_Window.Show();
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(m_Path);
        }

        [TearDown]
        public void TearDown()
        {
            Selection.activeObject = m_Selected;
            m_Window.Close();
            var history = ScriptFileHistory.Get(m_Path);
            Undo.ClearUndo(history);
            UnityEngine.Object.DestroyImmediate(history);
            AssetDatabase.DeleteAsset(m_Path);
        }

        private ScriptFileView GetView()
        {
            return m_Window.rootVisualElement.Q<ScriptFileView>();
        }

        [UnityTest]
        public IEnumerator EveryEdit_IsUndone()
        {
            yield return ControlsTestKit.WaitFor(() => GetView() != null);
            Assert.IsNotNull(GetView());
            var history = ScriptFileHistory.Get(m_Path);
            Assert.IsNull(history.Write(First, Second, "Edit"));
            yield return null;
            Assert.IsNull(history.Write(Second, Third, "Edit"));
            yield return null;

            Undo.PerformUndo();
            Assert.AreEqual(Second, File.ReadAllText(m_Path));
            yield return null;
            Undo.PerformUndo();
            Assert.AreEqual(First, File.ReadAllText(m_Path));
            yield return null;
            Undo.PerformRedo();
            yield return null;
            Undo.PerformRedo();
            Assert.AreEqual(Third, File.ReadAllText(m_Path));
            Assert.AreEqual(Third, GetView().View.Document.Text);
        }
    }
}
