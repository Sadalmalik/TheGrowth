using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Locations;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Locations
{
    /// <summary>
    /// Локации, открытые для экспедиции (<see cref="OpenLocationsSystem"/>), командами <c>open location</c> и
    /// <c>close location</c>: порядок, повтор, хаб - ошибка разбора; сейв, пропавшая из контента локация.
    /// </summary>
    public sealed class OpenLocationsTests
    {
        private CardTestKit m_Kit;
        private LocationModel m_Hub;
        private CardSession m_Cards;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            foreach (var id in new[] { "Forest", "Cave", "Swamp" })
                m_Kit.Add(LocationTestKit.Location(m_Kit.Content, id, id, LocationType.Expedition));

            m_Hub = m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "Hub", "Hub"));
            m_Cards = new CardSession(m_Kit);
        }

        [TearDown]
        public void TearDown()
        {
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        private string[] OpenIds => GetOpenIds(m_Cards);

        private static string[] GetOpenIds(CardSession cards)
        {
            return cards.Session.Get<OpenLocationsSystem>().Locations.Select(location => location.Id).ToArray();
        }

        private void Run(params string[] lines)
        {
            m_Cards.Run(null, lines);
        }

        [Test]
        public void NewSession_NothingIsOpen()
        {
            Assert.IsEmpty(OpenIds);
        }

        [Test]
        public void Open_InOrder_RepeatChangesNothing()
        {
            Run("open location Forest", "open location Cave", "open location Swamp");
            Assert.That(OpenIds, Is.EqualTo(new[] { "Forest", "Cave", "Swamp" }));

            Run("open location Forest");
            Assert.That(OpenIds, Is.EqualTo(new[] { "Forest", "Cave", "Swamp" }));
        }

        [Test]
        public void Close_KeepsOrder_RepeatChangesNothing_ReopenedIsLast()
        {
            Run("open location Forest", "open location Cave", "open location Swamp", "close location Forest");
            Assert.That(OpenIds, Is.EqualTo(new[] { "Cave", "Swamp" }));

            Run("close location Forest");
            Assert.That(OpenIds, Is.EqualTo(new[] { "Cave", "Swamp" }));

            Run("open location Forest");
            Assert.That(OpenIds, Is.EqualTo(new[] { "Cave", "Swamp", "Forest" }));
        }

        [Test]
        public void Changed_OnlyOnChange()
        {
            var count = 0;
            m_Cards.Session.Get<OpenLocationsSystem>().Changed += () => count++;

            Run("open location Forest");
            Assert.AreEqual(1, count);
            Run("open location Forest", "close location Cave");
            Assert.AreEqual(1, count);
            Run("close location Forest");
            Assert.AreEqual(2, count);
        }

        [TestCase("open")]
        [TestCase("close")]
        public void Hub_IsParseError(string command)
        {
            var result = m_Kit.Parser().Parse("test", ScriptFileKind.Script, $"Start:\n    {command} location Hub\n");

            Assert.That(
                result.Errors.Select(error => (error.Line, error.Message)),
                Is.EqualTo(new[] { (2, "[Model]: 'Hub' is not an expedition") }));
        }

        // Валидатор контента: такую локацию игрок не увидит на экране старта
        [Test]
        public void Open_WithoutPlaceInScenes_Found()
        {
            const string text = "Start:\n    open location Forest\n    background\n        open location Cave\n";
            Run("open location Forest");
            var locations = m_Cards.Session.Get<OpenLocationsSystem>().Locations.ToList();
            var result = m_Kit.Parser().Parse("test", ScriptFileKind.Script, text);
            Assert.IsEmpty(result.Errors);

            var command = ContentValidator
                .FindLocationsWithoutPlace(result.File, CardTestKit.Language, locations)
                .Single();

            Assert.AreEqual("Cave", command.Model.Id);
            Assert.AreEqual(4, command.Location.Line);
        }

        [Test]
        public void Open_Hub_Throws()
        {
            var system = m_Cards.Session.Get<OpenLocationsSystem>();

            Assert.Throws<ArgumentException>(() => system.Open(m_Hub));
            Assert.IsEmpty(OpenIds);
        }

        [Test]
        public void Save_Load_KeepsOrder()
        {
            Run("open location Swamp", "open location Forest", "open location Cave", "close location Forest");

            using var loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));

            Assert.That(GetOpenIds(loaded), Is.EqualTo(new[] { "Swamp", "Cave" }));
        }

        [Test]
        public void Load_NotInContentOrNotExpedition_Warning_OthersRestored()
        {
            var saved = new OpenLocationsSave();
            saved.Locations.AddRange(new[] { "Swamp", "Removed", "Hub", "Forest" });
            var save = new SaveGame();
            save.AddSection(SaveSection.FromObject(OpenLocationsSystem.Key, 1, saved));

            LogAssert.Expect(LogType.Warning, new Regex("Open location 'Removed' from the save is not in the content"));
            LogAssert.Expect(LogType.Warning, new Regex("Open location 'Hub' from the save is not an expedition"));
            using var loaded = new CardSession(m_Kit, m_Kit.Load(save));

            Assert.That(GetOpenIds(loaded), Is.EqualTo(new[] { "Swamp", "Forest" }));
        }
    }
}
