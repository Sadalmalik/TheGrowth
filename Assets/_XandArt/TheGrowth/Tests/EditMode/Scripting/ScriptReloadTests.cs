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
    // Перезагрузка домена с незаконченным вводом: файл цел, Undo прежних правок работает. Поля теста ее не переживают
    public sealed class ScriptReloadTests
    {
        private const string Path = "Temp/Test_Reload" + ScriptSyntax.ScriptExtension;
        private const string Original = "S:\n    add 1 to turns left\n";
        private const string Edited = "S:\n    add 2 to turns left\n";

        [TearDown]
        public void TearDown()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.titleContent.text == Path)
                    window.Close();
            }

            var history = ScriptFileHistory.Get(Path);
            Undo.ClearUndo(history);
            Object.DestroyImmediate(history);
            File.Delete(Path);
        }

        [UnityTest]
        public IEnumerator Reload_FileIsIntact_UndoWorks()
        {
            File.WriteAllText(Path, Original);
            Assert.IsNull(ScriptFileHistory.Get(Path).Write(Original, Edited, "Edit"));
            var file = new ScriptFileView(Path);
            var window = ControlsTestKit.OpenWindow(file);
            window.titleContent = new GUIContent(Path);
            yield return null;
            yield return null;

            var number = file.Query<ScriptSegmentView>().Where(item => item.Segment.Text == "2").First();
            ControlsTestKit.Click(number);
            file.Q<ScriptLiteralField>().Input.value = "9";
            EditorUtility.RequestScriptReload();
            yield return new WaitForDomainReload();

            Assert.AreEqual(Edited, File.ReadAllText(Path), "the unfinished input is not written");
            Undo.PerformUndo();
            Assert.AreEqual(Original, File.ReadAllText(Path));
            Undo.PerformRedo();
            Assert.AreEqual(Edited, File.ReadAllText(Path));
        }
    }
}
