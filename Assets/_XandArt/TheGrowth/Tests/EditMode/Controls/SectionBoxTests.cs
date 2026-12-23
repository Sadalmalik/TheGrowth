using System.Collections;
using NUnit.Framework;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Раздел: содержимое, свернутость между созданиями
    public sealed class SectionBoxTests
    {
        private const string StateKey = "TheGrowth.Tests.SectionBox";

        [TearDown]
        public void TearDown()
        {
            SessionState.EraseBool(StateKey);
        }

        [Test]
        public void Children_InBody_CollapseIsRemembered()
        {
            var box = new SectionBox("Card Visual", StateKey);
            var child = new Label("child");
            box.Add(child);
            Assert.IsTrue(box.IsExpanded);

            box.IsExpanded = false;

            Assert.IsTrue(child.hierarchy.parent.ClassListContains("growth-hidden"));
            Assert.IsFalse(new SectionBox("Card Visual", StateKey).IsExpanded);
            Assert.IsTrue(new SectionBox("Card Visual").IsExpanded, "no key, no memory");
        }

        [UnityTest]
        public IEnumerator HeaderClick_Collapses_NotOnButtons()
        {
            var box = new SectionBox("Card Brain");
            var button = EditorControlTool.CreateIconButton("✕", "Required by kind Card", () => { });
            button.SetEnabled(false);
            box.Buttons.Add(button);
            var window = ControlsTestKit.OpenWindow(box);
            try
            {
                for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(button); i++)
                    yield return null;

                ControlsTestKit.Click(button);
                Assert.IsTrue(box.IsExpanded, "disabled button");
                ControlsTestKit.Click(box.Q(className: "growth-section__title"));
                Assert.IsFalse(box.IsExpanded, "title");
            }
            finally
            {
                window.Close();
            }
        }
    }
}
