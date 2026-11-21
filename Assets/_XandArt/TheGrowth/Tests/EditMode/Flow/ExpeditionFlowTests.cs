using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Architecture.Events;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Variables;
using TheGrowth.Game.Flow;
using TheGrowth.Model;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Locations;
using TheGrowth.Tests.EditMode.Saves;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Flow
{
    /// <summary>
    /// Старт и конец экспедиции через <see cref="GameFlow"/> без сцен: контент карт <see cref="CardTestKit"/> (локация экспедиции
    /// <c>Field</c> - поле 3 * 3 с шагом 1,5 * 2, a1 - <c>PlayerSpawn</c>; Lucia, Vision, Talisman, Revolver контента), хабы
    /// <c>hub</c> (стартовая локация) и <c>hub2</c>; "сцены" - объекты в памяти. <c>Game.script</c>: <c>OnHubEntered</c> и
    /// <c>OnExpeditionEnded</c> - <c>autosave</c>, <c>OnExpeditionStarted</c> - запись в журнал. Seed ГСЧ фиксирован.
    /// </summary>
    public sealed class ExpeditionFlowTests
    {
        private const string GameScript =
            "OnHubEntered:\n" +
            "    autosave\n" +
            "\n" +
            "OnExpeditionStarted:\n" +
            "    trace [hero] started\n" +
            "\n" +
            "OnExpeditionEnded:\n" +
            "    autosave\n";

        private CardTestKit m_Kit;
        private LocationTestKit m_Objects;
        private List<string> m_Journal;
        private FakeSceneService m_Scenes;
        private MemorySaveStorage m_Storage;
        private SaveService m_Saves;
        private LifetimeScope m_Global;
        private GameFlow m_Flow;
        private GameConfig m_Config;
        private EntityModel m_Lucia;
        private EntityModel m_Vision;
        private EntityModel m_Talisman;
        private EntityModel m_Revolver;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Objects = new LocationTestKit();
            m_Journal = new List<string>();
            m_Lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            m_Vision = m_Kit.ContentModel("Entities/Abilities/Vision.asset");
            m_Talisman = m_Kit.ContentModel("Entities/Abilities/Talisman.asset");
            m_Revolver = m_Kit.ContentModel("Entities/Abilities/Revolver.asset");
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 1, true));
            m_Kit.Script(GameEvents.ScriptId, GameScript);
            var hub = m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "hub", "HubScene"));
            m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "hub2", "Hub2Scene"));
            var expedition = new SerializedObject(m_Kit.Location);
            expedition.FindProperty("m_Type").intValue = (int)LocationType.Expedition;
            expedition.ApplyModifiedPropertiesWithoutUndo();
            m_Config = LocationTestKit.Config(m_Kit.Content, "game", hub);
            var registry = m_Kit.Registry;

            m_Scenes = new FakeSceneService(m_Journal);
            m_Scenes.Add("HubScene", () => m_Objects.Scene("hub", m_Journal));
            m_Scenes.Add("Hub2Scene", () => m_Objects.Scene("hub2", m_Journal));
            m_Scenes.Add(m_Kit.Location.SceneName, () => m_Objects.Scene("field", m_Journal));

            m_Global = new LifetimeScope("Global");
            var container = m_Global.Container;
            container.Add(registry);
            container.Add(new ScriptLanguage(CardTestKit.Language));
            container.Add(new EventBus());
            container.Add(VariableCatalog.FromContent(registry));
            container.Add(m_Scenes);
            container.Add(new InputService());
            container.Add(new FakeLoadingScreen());
            m_Storage = container.Add(new MemorySaveStorage());
            m_Saves = container.Add(new SaveService());
            m_Flow = container.Add(new GameFlow(m_Global, m_Config));
            m_Flow.ConfigureSession = session =>
            {
                session.Container.Add(new CardTrace());
                session.Get<RngSystem>().NewGameSeed = CardTestKit.DefaultSeed;
            };
            container.Init();
        }

        [TearDown]
        public void TearDown()
        {
            m_Global.Dispose();
            m_Scenes.DestroyAll();
            m_Objects.Dispose();
            m_Kit.Dispose();
        }

#region Helpers

        private Session Session
            => m_Flow.Session;

        private SlotSystem Slots
            => Session.Get<SlotSystem>();

        private LoadoutSystem Loadout
            => Session.Get<LoadoutSystem>();

        private ExpeditionSystem Expedition
            => Session.Get<ExpeditionSystem>();

        private int AutosaveCount
            => m_Storage.Slots.Keys.Count(id => id.StartsWith(SaveService.AutosavePrefix, StringComparison.Ordinal));

        private void Completed(IFlowRequest request)
        {
            Assert.IsTrue(Probe.Watch(m_Flow.Request(request)).IsCompleted, $"{request} is completed");
        }

        private void NewGame()
        {
            Completed(new ToMainMenuRequest());
            Completed(new NewGameRequest());
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
        }

        // Lucia, Vision и Talisman - в инвентарь и в выбор для экспедиции
        private Entity SelectHero()
        {
            var hero = Slots.Create(m_Lucia, Slots.Inventory);
            Loadout.SetHero(hero);
            Loadout.SetHand(0, Slots.Create(m_Vision, Slots.Inventory));
            Loadout.SetHand(1, Slots.Create(m_Talisman, Slots.Inventory));
            return hero;
        }

        private Slot Cell(string id)
        {
            return Slots.Expedition.Field.GetCell(id);
        }

        // Победа: выход лицом вверх рядом с героем (a2), герой на него (Cards.HeroStep)
        private void Win(Entity hero)
        {
            var exit = Slots.Create(m_Kit.Exit, Cell("a2"));
            exit.GetRequired<CardBrain>().SetFaceUp(true);
            var awaiter = Expedition.Play(hero, Cell("a2")).GetAwaiter();
            Assert.IsTrue(awaiter.IsCompleted, "the action is completed synchronously");
            Assert.IsTrue(awaiter.GetResult(), "the action is accepted");
            Assert.IsFalse(Expedition.IsActive, "the expedition is over");
        }

        private void SetDebug(EntityModel hero, params EntityModel[] abilities)
        {
            var config = new SerializedObject(m_Config);
            config.FindProperty("m_DebugHero").objectReferenceValue = hero;
            var list = config.FindProperty("m_DebugAbilities");
            list.arraySize = abilities.Length;
            for (var i = 0; i < abilities.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = abilities[i];

            config.ApplyModifiedPropertiesWithoutUndo();
        }

        private SaveSlotInfo SaveManual()
        {
            var request = SaveGameRequest.Manual();
            Completed(request);
            Assert.IsNotNull(request.Saved, "saved");
            return request.Saved;
        }

#endregion

        [Test]
        public void Start_FromHub_UnloadsHub_LoadsScene_Deals_ThenEvent()
        {
            NewGame();
            var hero = SelectHero();
            var abilities = Loadout.Abilities;
            m_Journal.Clear();

            Completed(new StartExpeditionRequest("Field"));

            Assert.That(
                m_Journal,
                Is.EqualTo(new[] { "hub:dispose:cancelled", "unload:HubScene", "load:Field", "field:init" }));
            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.AreEqual("Field", m_Flow.Location.Model.Id);
            Assert.IsTrue(Expedition.IsActive);
            Assert.AreSame(hero, Slots.Expedition.Hero);
            Assert.AreSame(Cell("a1"), Slots.GetSlot(hero), "the hero is dealt on PlayerSpawn");
            Assert.That(
                Slots.Expedition.Hand.Entities,
                Is.EqualTo(abilities),
                "the selected abilities are moved into the hand");
            Assert.AreEqual(25, Expedition.TurnsLeft);
            Assert.That(
                Session.Get<CardTrace>().Entries,
                Is.EqualTo(new[] { "Lucia: started" }),
                "OnExpeditionStarted after the deal");
            Assert.AreEqual("hub", Session.Get<LocationSystem>().LastHub.Id, "the hub of the start is remembered");
            Assert.AreSame(hero, Loadout.Hero, "the selection is unchanged");
            Assert.IsTrue(m_Flow.CanSave);
            Assert.AreEqual(0, AutosaveCount, "no OnHubEntered after a new game, no autosave at the start");
        }

        [Test]
        public void Start_Refused_Warning_StateUnchanged()
        {
            NewGame();
            var location = m_Flow.Location;
            m_Journal.Clear();

            void AssertRefused(string id, string reason)
            {
                LogAssert.Expect(LogType.Warning, new Regex($"StartExpeditionRequest\\({id}\\) refused: .*{reason}"));
                Completed(new StartExpeditionRequest(id));
                Assert.AreEqual(FlowState.Hub, m_Flow.State);
                Assert.AreSame(location, m_Flow.Location);
                Assert.IsFalse(location.IsDisposed);
                Assert.IsEmpty(m_Journal, "nothing is unloaded or loaded");
                Assert.IsFalse(Expedition.IsActive);
            }

            AssertRefused("Field", "no hero is selected");
            var hero = SelectHero();
            AssertRefused("hub2", "is not an expedition");

            Slots.CreateExpedition(m_Kit.Location);
            Slots.Move(hero, Slots.Expedition.Backpack);
            AssertRefused("Field", "is not in the inventory");
            Slots.Move(hero, Slots.Inventory);
            Slots.DestroyExpedition();

            Completed(new StartExpeditionRequest("Field"));
            Assert.IsTrue(Expedition.IsActive);

            LogAssert.Expect(
                LogType.Warning,
                new Regex("StartExpeditionRequest\\(Field\\) is not allowed in state Expedition"));
            Completed(new StartExpeditionRequest("Field"));
        }

        [Test]
        public void Leave_OnlyAfterEnd_ReturnsToLastHub_OnHubEntered_SelectionKept()
        {
            NewGame();
            Completed(new EnterLocationRequest("hub2"));
            Assert.AreEqual(1, AutosaveCount, "OnHubEntered: autosave");
            var hero = SelectHero();
            var abilities = Loadout.Abilities;
            Completed(new StartExpeditionRequest("Field"));

            LogAssert.Expect(
                LogType.Warning,
                new Regex("LeaveExpeditionRequest refused: the expedition in .* is not over"));
            Completed(new LeaveExpeditionRequest());
            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.IsTrue(Expedition.IsActive);

            Win(hero);

            Assert.AreEqual(2, AutosaveCount, "OnExpeditionEnded: autosave after the action");
            Assert.IsTrue(
                SaveTestKit.Sync(m_Saves.ListAsync()).Any(slot => slot.Meta.Location == "Field"),
                "saved in the expedition after the end");
            Assert.AreEqual(FlowState.Expedition, m_Flow.State, "the player stays on the scene until leaving");
            m_Journal.Clear();

            Completed(new LeaveExpeditionRequest());

            Assert.That(
                m_Journal,
                Is.EqualTo(new[] { "field:dispose:cancelled", "unload:Field", "load:Hub2Scene", "hub2:init" }),
                "the hub of the start, not the start location");
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            Assert.AreEqual(3, AutosaveCount, "OnHubEntered: autosave");
            Assert.AreSame(hero, Loadout.Hero);
            Assert.That(Loadout.Abilities, Is.EqualTo(abilities));
            Assert.That(new[] { hero }.Concat(abilities).Select(Slots.GetSlot), Has.All.SameAs(Slots.Inventory));
        }

        [Test]
        public void Load_AfterEnd_BeforeLeave_EntersLastHub()
        {
            NewGame();
            Completed(new EnterLocationRequest("hub2"));
            var hero = SelectHero();
            Completed(new StartExpeditionRequest("Field"));
            Win(hero);
            var slot = SaveManual();
            Assert.AreEqual("Field", slot.Meta.Location);
            Completed(new ExitToMenuRequest());
            m_Journal.Clear();
            var slots = m_Storage.Slots.Count;

            Completed(new LoadGameRequest(slot.SlotId));

            Assert.That(m_Journal, Is.EqualTo(new[] { "load:Hub2Scene", "hub2:init" }));
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            Assert.IsFalse(Expedition.IsActive);
            Assert.AreEqual(slots, m_Storage.Slots.Count, "loading does not invoke OnHubEntered");
            Assert.AreEqual(hero.InstanceId, Loadout.Hero.InstanceId, "the selection is loaded");
            Assert.AreSame(Slots.Inventory, Slots.GetSlot(Loadout.Hero));
        }

        [Test]
        public void NewGame_InExpeditionLocation_DebugHero_StartsExpedition_LeaveToStartLocation()
        {
            SetDebug(m_Lucia, m_Vision, m_Revolver, m_Talisman);
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(
                LogType.Warning,
                new Regex("Debug ability .*Revolver.* is skipped: .*does not fit the hero"));
            Completed(new NewGameRequest("Field"));

            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.IsTrue(Expedition.IsActive);
            Assert.AreSame(m_Lucia, Loadout.Hero.Model);
            Assert.AreSame(Loadout.Hero, Slots.Expedition.Hero);
            Assert.That(
                Slots.Expedition.Hand.Entities.Select(card => card.Model.Id),
                Is.EqualTo(new[] { "Vision", "Talisman" }));
            Assert.That(Session.Get<CardTrace>().Entries, Is.EqualTo(new[] { "Lucia: started" }));
            Assert.IsNull(Session.Get<LocationSystem>().LastHub);

            Win(Loadout.Hero);
            m_Journal.Clear();
            Completed(new LeaveExpeditionRequest());

            Assert.That(
                m_Journal,
                Is.EqualTo(new[] { "field:dispose:cancelled", "unload:Field", "load:HubScene", "hub:init" }),
                "no hub yet: the start location");
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
        }

        [Test]
        public void NewGame_InExpeditionLocation_NoDebugHero_EntersWithoutExpedition()
        {
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(LogType.Warning, new Regex("has no debug hero: entering .* without an expedition"));
            Completed(new NewGameRequest("Field"));

            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.AreEqual("Field", m_Flow.Location.Model.Id);
            Assert.IsFalse(Expedition.IsActive);
            Assert.IsTrue(Slots.Inventory.IsEmpty);
        }
    }
}
