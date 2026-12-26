using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Controls
{
    // Всплывающий список: поиск, группы, выделение, неактивные пункты, описание
    public sealed class SearchPopupTests
    {
        private static SearchPopupItem[] Items()
        {
            return new[]
            {
                new SearchPopupItem("active card") { Group = "Context", Description = "Card of the script" },
                new SearchPopupItem("random card of") { Group = "Random" },
                new SearchPopupItem("hero") { Group = "Context", DisabledReason = "already added" },
                new SearchPopupItem("iterating card") { Group = "Context" },
            };
        }

        private static IEnumerable<string> Names(SearchPopupList list)
        {
            return list.Visible.Select(item => item.Name);
        }

        [Test]
        public void Groups_ItemsTogether_InOrderOfAppearance()
        {
            var list = new SearchPopupList(Items());

            Assert.That(Names(list), Is.EqualTo(new[] { "active card", "hero", "iterating card", "random card of" }));
        }

        [TestCase("CARD", new[] { "active card", "iterating card", "random card of" })]
        [TestCase("card  rand", new[] { "random card of" })]
        [TestCase("nothing", new string[0])]
        [TestCase("  ", new[] { "active card", "hero", "iterating card", "random card of" })]
        public void Query_AllWords_IgnoreCase(string query, string[] expected)
        {
            var list = new SearchPopupList(Items());

            list.SetQuery(query);

            Assert.That(Names(list), Is.EqualTo(expected));
        }

        [Test]
        public void Query_ByDescription_NamesFirst()
        {
            var list = new SearchPopupList(new[]
            {
                new SearchPopupItem("hero") { Description = "Card of the player" },
                new SearchPopupItem("free slots") { Description = "Slots without cards" },
                new SearchPopupItem("top card"),
            });

            list.SetQuery("card");
            Assert.That(Names(list), Is.EqualTo(new[] { "top card", "hero", "free slots" }));

            list.SetQuery("slots without");
            Assert.That(Names(list), Is.EqualTo(new[] { "free slots" }), "words from the name and the description");
        }

        [Test]
        public void Highlight_StartsAtCurrent_QueryPrefersPrefix()
        {
            var items = Items();
            items[3].IsCurrent = true;
            var list = new SearchPopupList(items);
            Assert.AreEqual("iterating card", list.Highlighted.Name);

            list.SetQuery("r");

            Assert.AreEqual("random card of", list.Highlighted.Name, "prefix match before 'hero' and 'card'");
            list.SetQuery("nothing");
            Assert.IsNull(list.Highlighted);
        }

        [Test]
        public void Move_SkipsDisabled_Wraps()
        {
            var list = new SearchPopupList(Items());
            Assert.AreEqual("active card", list.Highlighted.Name);

            list.Move(1);
            Assert.AreEqual("iterating card", list.Highlighted.Name);
            list.Move(1);
            list.Move(1);
            Assert.AreEqual("active card", list.Highlighted.Name);
            list.Move(-1);
            Assert.AreEqual("random card of", list.Highlighted.Name);
        }

        [Test]
        public void Move_AllDisabled_NothingHighlighted()
        {
            var list = new SearchPopupList(new[] { new SearchPopupItem("a") { DisabledReason = "no" } });

            list.Move(1);

            Assert.IsNull(list.Highlighted);
        }

        [Test]
        public void View_PicksEnabledOnly_ShowsReasonAndDescription()
        {
            var view = new SearchPopupView(Items(), "Search", "No items");
            var picked = new List<string>();
            view.Picked += item => picked.Add(item.Name);
            var description = view.Q<Label>(className: "growth-popup__description");
            Assert.AreEqual("Card of the script", description.text);
            Assert.AreEqual(2, view.Query(className: "growth-popup__group").ToList().Count);
            var disabled = view.Q(className: "growth-popup__item--disabled");
            Assert.AreEqual("already added", disabled.Q<Label>(className: "growth-popup__note").text);

            view.List.Highlight(1);
            view.PickHighlighted();
            Assert.IsEmpty(picked, "a disabled item is not picked");
            view.List.Highlight(2);
            view.PickHighlighted();

            Assert.That(picked, Is.EqualTo(new[] { "iterating card" }));
        }

        [Test]
        public void View_NoItems_EmptyText_NotFound()
        {
            var empty = new SearchPopupView(new SearchPopupItem[0], "Search", "No items");
            Assert.AreEqual("No items", empty.Q<Label>(className: "growth-popup__empty").text);

            var view = new SearchPopupView(Items(), "Search", "No items");
            view.SetQuery("nothing");

            Assert.AreEqual("Nothing found", view.Q<Label>(className: "growth-popup__empty").text);
        }

        // Окно: клавиши при фокусе в поиске, выбор закрывает окно и сообщает пункт
        [UnityTest]
        public IEnumerator Window_Keyboard_PicksAndCloses()
        {
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            SearchPopup popup = null;
            try
            {
                window.Show();
                yield return null;
                var picked = new List<string>();
                popup = SearchPopup.Open(window.rootVisualElement, Items(), item => picked.Add(item.Name));

                // Без ожидания кадра: в batchmode редактор не в фокусе, и система закрывает всплывающее окно
                var view = popup.rootVisualElement.Q<SearchPopupView>();
                var search = view.Q<TextField>();
                Assert.AreSame(search, search.focusController.focusedElement, "search is focused");

                Press(search, KeyCode.DownArrow);
                Assert.AreEqual("iterating card", view.List.Highlighted.Name);
                Press(search, KeyCode.Return);

                Assert.That(picked, Is.EqualTo(new[] { "iterating card" }));
                Assert.IsTrue(popup == null, "the window is closed");
            }
            finally
            {
                if (popup != null)
                    popup.Close();

                window.Close();
            }
        }

        private static void Press(VisualElement target, KeyCode key)
        {
            using (var evt = KeyDownEvent.GetPooled('\0', key, EventModifiers.None))
            {
                evt.target = target;
                target.SendEvent(evt);
            }
        }
    }
}
