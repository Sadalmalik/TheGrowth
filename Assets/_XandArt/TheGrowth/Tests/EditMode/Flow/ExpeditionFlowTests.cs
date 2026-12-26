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
using TheGrowth.Model.SceneObjects;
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
    /// <c>OnExpeditionEnded</c> - <c>autosave</c>, <c>OnExpeditionStarted</c> и <c>OnExpeditionEnded</c> - запись в журнал
    /// <see cref="CardTrace"/>. Начало новой игры (<c>OnGameStarted</c>) - со своим <c>Game.script</c> в тестах. Seed ГСЧ
    /// фиксирован.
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
            "    autosave\n" +
            "    if [expedition won]\n" +
            "        trace [hero] won\n" +
            "    else\n" +
            "        trace [hero] lost\n";

        private const string StartScript =
            "OnGameStarted:\n" +
            "    trace [hero] game started\n" +
            "    create Herb in [inventory]\n" +
            "    open location Field\n";

        // Без CardGate в сессии wait for gate - ошибка исполнения
        private const string WaitingScript = "OnExpeditionEnded:\n    trace [hero] ended\n    wait for gate\n";
        private const string WaitingStartScript = StartScript + "    wait for gate\n";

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
        private EntityModel m_Stella;

        [SetUp]
        public void SetUp()
        {
            Build(GameScript);
        }

        private void Build(string gameScript)
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Objects = new LocationTestKit();
            m_Journal = new List<string>();
            m_Lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            m_Vision = m_Kit.ContentModel("Entities/Abilities/Vision.asset");
            m_Talisman = m_Kit.ContentModel("Entities/Abilities/Talisman.asset");
            m_Revolver = m_Kit.ContentModel("Entities/Abilities/Revolver.asset");
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 1, true));
            m_Kit.Script(GameEvents.ScriptId, gameScript);
            m_Stella = m_Kit.SceneObjectModel("Stella", "OnHubEntered:\n    place [active object] in \"Garage\"\n");
            var hub = m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "hub", "HubScene"));
            m_Kit.Add(LocationTestKit.Location(m_Kit.Content, "hub2", "Hub2Scene"));
            m_Kit.Add(LocationTestKit.Views(m_Kit.Content));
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

        private Session Session => m_Flow.Session;

        private List<string> Trace => Session.Get<CardTrace>().Entries;

        private SlotSystem Slots => Session.Get<SlotSystem>();

        private LoadoutSystem Loadout => Session.Get<LoadoutSystem>();

        private ExpeditionSystem Expedition => Session.Get<ExpeditionSystem>();

        private int AutosaveCount
            => m_Storage.Slots.Keys.Count(id => id.StartsWith(SaveService.AutosavePrefix, StringComparison.Ordinal));

        private void Rebuild(string gameScript)
        {
            TearDown();
            Build(gameScript);
        }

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

        private void AddGate()
        {
            var configure = m_Flow.ConfigureSession;
            m_Flow.ConfigureSession = session =>
            {
                configure(session);
                session.Container.Add(new CardGate());
            };
        }

        // Новая игра, хаб hub2, экспедиция Field закончена победой и ждет подтверждения; журналы очищены
        private Entity WinFromHub2()
        {
            NewGame();
            Completed(new EnterLocationRequest("hub2"));
            var hero = SelectHero();
            Completed(new StartExpeditionRequest("Field"));
            Win(hero);
            Trace.Clear();
            m_Journal.Clear();
            return hero;
        }

        private void AssertInHub2()
        {
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            Assert.IsNull(Expedition.PendingEnd);
        }

        private void AddPreset(string id, EntityModel hero, params EntityModel[] hand)
        {
            var preset = m_Kit.Content.Asset<ExpeditionPreset>(id);
            preset.Set(hero, hand);
            m_Kit.Location.PresetList.Add(preset);
        }

        private string[] HandIds()
        {
            return Slots.Expedition.Hand.Entities.Select(card => card.Model.Id).ToArray();
        }

        private void AssertEnteredWithoutExpedition()
        {
            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.AreEqual("Field", m_Flow.Location.Model.Id);
            Assert.IsFalse(Expedition.IsActive);
            Assert.IsTrue(Slots.Inventory.IsEmpty);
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

        // Скрипт локации отменяется вместе с ней: хаб выгружен внутри команды
        [Test]
        public void StartCommand_BySelection_NextCommandsDoNotRun()
        {
            NewGame();
            SelectHero();
            Session.Get<OpenLocationsSystem>().Open(m_Kit.Location);
            Loadout.SetLocation(m_Kit.Location);
            var script = m_Kit.Parser().Parse(
                "test",
                ScriptFileKind.Script,
                "Start:\n    start expedition\n    trace [hero] next command\n");
            Assert.IsFalse(script.HasErrors, script.ToString());

            var run = Probe.Watch(Session.Scripts.Run(script.File, "Start", token: m_Flow.Location.Lifetime));

            Assert.IsTrue(run.IsCompleted);
            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.AreEqual("Field", m_Flow.Location.Model.Id);
            Assert.IsTrue(Expedition.IsActive);
            Assert.That(Trace, Is.EqualTo(new[] { "Lucia: started" }));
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

            Assert.AreEqual(1, AutosaveCount, "OnExpeditionEnded waits for the player");
            Assert.IsNotNull(Expedition.PendingEnd);
            Assert.IsTrue(m_Flow.CanSave, "a save point while the result is shown");
            Assert.AreEqual(FlowState.Expedition, m_Flow.State, "the player stays on the scene until leaving");
            Trace.Clear();
            m_Journal.Clear();
            Session.Scripts.BecameIdle += () => m_Journal.Add("script:" + string.Join(",", Trace));

            Completed(new LeaveExpeditionRequest());

            Assert.That(
                m_Journal,
                Is.EqualTo(
                    new[]
                    {
                        "script:none: won",
                        "field:dispose:cancelled",
                        "unload:Field",
                        "load:Hub2Scene",
                        "hub2:init",
                        "script:none: won",
                    }),
                "OnExpeditionEnded once, before unloading; then the hub of the start and OnHubEntered");
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            Assert.AreEqual(2, AutosaveCount, "one autosave for OnExpeditionEnded and OnHubEntered");
            Assert.That(
                SaveTestKit.Sync(m_Saves.ListAsync()).Select(slot => slot.Meta.Location),
                Has.All.EqualTo("hub2"),
                "the autosave of OnExpeditionEnded is written in the hub");
            Assert.AreSame(hero, Loadout.Hero);
            Assert.That(Loadout.Abilities, Is.EqualTo(abilities));
            Assert.That(new[] { hero }.Concat(abilities).Select(Slots.GetSlot), Has.All.SameAs(Slots.Inventory));
        }

        // autosave в Game.script идет раньше скрипта объекта, но в сейве - состояние после него
        [Test]
        public void HubEntered_Autosave_AfterScriptsOfObjects()
        {
            NewGame();

            Completed(new EnterLocationRequest("hub2"));

            Assert.AreEqual(1, AutosaveCount);
            var slot = SaveTestKit.Sync(m_Saves.ListAsync()).Single();
            Completed(new LoadGameRequest(slot.SlotId));
            var stella = Session.Get<SceneObjectSystem>().Find(m_Stella).GetRequired<SceneObject>();
            Assert.AreEqual("Garage", stella.Place);
        }

        [Test]
        public void Leave_WaitsForEndScript_RepeatedRequestIgnored()
        {
            Rebuild(WaitingScript);
            AddGate();
            WinFromHub2();

            var leave = Probe.Watch(m_Flow.Request(new LeaveExpeditionRequest()));
            var repeated = Probe.Watch(m_Flow.Request(new LeaveExpeditionRequest()));

            Assert.IsFalse(leave.IsCompleted);
            Assert.IsEmpty(m_Journal, "the location is not unloaded until the script ends");

            LogAssert.Expect(LogType.Warning, new Regex("LeaveExpeditionRequest is not allowed in state Hub, ignored"));
            Session.Get<CardGate>().Open();

            Assert.IsTrue(leave.IsCompleted && repeated.IsCompleted);
            Assert.That(Trace, Is.EqualTo(new[] { "none: ended" }));
            AssertInHub2();
        }

        [Test]
        public void Leave_GameClosedDuringEndScript_TransitionStops()
        {
            Rebuild(WaitingScript);
            AddGate();
            WinFromHub2();
            var leave = Probe.Watch(m_Flow.Request(new LeaveExpeditionRequest()));

            m_Global.Dispose();

            Assert.IsTrue(leave.IsCompleted);
            Assert.That(m_Journal, Is.EqualTo(new[] { "field:dispose:cancelled" }), "nothing is unloaded or loaded");
        }

        [Test]
        public void Leave_EndScriptFails_ReturnsToHub()
        {
            Rebuild(WaitingScript);
            WinFromHub2();

            LogAssert.Expect(LogType.Error, new Regex("Script error in 'test_wait_gate' at Game:3"));
            Completed(new LeaveExpeditionRequest());

            Assert.That(Trace, Is.EqualTo(new[] { "none: ended" }));
            AssertInHub2();
        }

        [Test]
        public void EnterLocation_WithResultShown_ConfirmsIt()
        {
            WinFromHub2();

            Completed(new EnterLocationRequest("hub2"));

            Assert.That(Trace, Is.EqualTo(new[] { "none: won" }));
            AssertInHub2();
        }

        [Test]
        public void Load_WithResultShown_ReturnsToIt_ThenEventAndHub()
        {
            WinFromHub2();
            var slot = SaveManual();
            Assert.AreEqual("Field", slot.Meta.Location);
            var autosaves = AutosaveCount;
            Completed(new ExitToMenuRequest());
            Assert.AreEqual(autosaves + 1, AutosaveCount, "the exit autosave with the result shown");

            Completed(new LoadGameRequest(slot.SlotId));

            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.AreEqual("Field", m_Flow.Location.Model.Id);
            Assert.IsFalse(Expedition.IsActive);
            Assert.AreEqual(ExpeditionResult.Victory, Expedition.PendingEnd.Result);
            Assert.IsEmpty(Trace, "loading does not invoke the event");

            Completed(new LeaveExpeditionRequest());

            Assert.That(Trace, Is.EqualTo(new[] { "none: won" }));
            AssertInHub2();
        }

        // Сейв старше поля pendingResult: OnExpeditionEnded уже вызван до сохранения
        [Test]
        public void Load_AfterEnd_WithoutPendingResult_EntersLastHub()
        {
            var hero = WinFromHub2();
            var slot = SaveManual();
            Completed(new ExitToMenuRequest());
            var save = SaveTestKit.Unpack(m_Storage.Slots[slot.SlotId]);
            Assert.IsTrue(save.GetSection(ExpeditionSystem.Key).Data.Remove("pendingResult"));
            m_Storage.Slots[slot.SlotId] = SaveTestKit.Pack(save);
            m_Journal.Clear();
            var slots = m_Storage.Slots.Count;

            Completed(new LoadGameRequest(slot.SlotId));

            Assert.That(m_Journal, Is.EqualTo(new[] { "load:Hub2Scene", "hub2:init" }));
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            Assert.IsFalse(Expedition.IsActive);
            Assert.IsNull(Expedition.PendingEnd);
            Assert.IsEmpty(Trace);
            Assert.AreEqual(slots, m_Storage.Slots.Count, "loading does not invoke OnHubEntered");
            Assert.AreEqual(hero.InstanceId, Loadout.Hero.InstanceId, "the selection is loaded");
            Assert.AreSame(Slots.Inventory, Slots.GetSlot(Loadout.Hero));
        }

        [Test]
        public void NewGame_GameStarted_BeforeStartLocation_Once()
        {
            Rebuild(WaitingStartScript);
            AddGate();
            Completed(new ToMainMenuRequest());

            var probe = Probe.Watch(m_Flow.Request(new NewGameRequest()));

            Assert.IsFalse(probe.IsCompleted, "the new game waits for the script");
            Assert.That(Trace, Is.EqualTo(new[] { "none: game started" }));
            Assert.IsEmpty(m_Journal, "the start location is not loaded yet");

            Session.Get<CardGate>().Open();

            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.That(m_Journal, Is.EqualTo(new[] { "load:HubScene", "hub:init" }));
            Assert.AreEqual(1, Trace.Count, "the event is invoked once");
            AssertGameStarted();

            Completed(new EnterLocationRequest("hub2"));
            Assert.AreEqual(1, Trace.Count, "a location change does not invoke the event");
        }

        [Test]
        public void NewGame_InHub_FromEditor_GameStarted()
        {
            Rebuild(StartScript);

            Completed(new NewGameRequest("hub2"));

            Assert.AreEqual("hub2", m_Flow.Location.Model.Id);
            AssertGameStarted();
        }

        [Test]
        public void Load_NoGameStarted_StateFromSave()
        {
            Rebuild(StartScript);
            NewGame();
            var slot = SaveManual();
            Completed(new ExitToMenuRequest());

            Completed(new LoadGameRequest(slot.SlotId));

            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            Assert.IsEmpty(Trace, "loading does not invoke OnGameStarted");
            AssertGameStarted();
        }

        [Test]
        public void NewGame_InExpeditionLocation_NoGameStarted()
        {
            Rebuild(StartScript);
            AddPreset("LuciaPreset", m_Lucia, m_Vision);
            Completed(new ToMainMenuRequest());

            Completed(new NewGameRequest("Field"));

            Assert.IsTrue(Expedition.IsActive);
            Assert.IsEmpty(Trace);
            Assert.IsTrue(Slots.Inventory.IsEmpty, "only the cards of the preset are created");
            Assert.IsEmpty(Session.Get<OpenLocationsSystem>().Locations);
        }

        [Test]
        public void NewGame_StartScriptFails_EntersHub()
        {
            Rebuild(WaitingStartScript);

            LogAssert.Expect(LogType.Error, new Regex("Script error in 'test_wait_gate' at Game:5"));
            NewGame();

            Assert.AreEqual("hub", m_Flow.Location.Model.Id);
            AssertGameStarted();
        }

        [Test]
        public void NewGame_GameClosedDuringStartScript_TransitionStops()
        {
            Rebuild(WaitingStartScript);
            AddGate();
            Completed(new ToMainMenuRequest());
            var newGame = Probe.Watch(m_Flow.Request(new NewGameRequest()));
            Assert.IsFalse(newGame.IsCompleted, "the new game waits for the script");

            m_Global.Dispose();

            Assert.IsTrue(newGame.IsCompleted);
            Assert.IsEmpty(m_Journal, "the start location is not loaded");
        }

        private void AssertGameStarted()
        {
            Assert.That(Slots.Inventory.Entities.Select(card => card.Model.Id), Is.EqualTo(new[] { "Herb" }));
            Assert.That(Session.Get<OpenLocationsSystem>().Locations, Is.EqualTo(new[] { m_Kit.Location }));
        }

        [Test]
        public void NewGame_InExpeditionLocation_Preset_StartsExpedition_LeaveToStartLocation()
        {
            AddPreset("LuciaPreset", m_Lucia, m_Vision, m_Revolver, m_Talisman);
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"'LuciaPreset': hand\[1\] is skipped: .*Revolver.* does not fit the hero"));
            Completed(new NewGameRequest("Field"));

            Assert.AreEqual(FlowState.Expedition, m_Flow.State);
            Assert.IsTrue(Expedition.IsActive);
            Assert.AreSame(m_Lucia, Loadout.Hero.Model);
            Assert.AreSame(Loadout.Hero, Slots.Expedition.Hero);
            Assert.That(HandIds(), Is.EqualTo(new[] { "Vision", "Talisman" }));
            Assert.IsTrue(Slots.Inventory.IsEmpty, "a skipped card is not created");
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

        [TestCase("Second", "Talisman")]
        [TestCase("Removed", "Vision")]
        [TestCase(null, "Vision")]
        public void NewGame_InExpeditionLocation_PresetById_OrFirst(string presetId, string card)
        {
            AddPreset("First", m_Lucia, m_Vision);
            AddPreset("Second", m_Lucia, m_Talisman);
            Completed(new ToMainMenuRequest());

            Completed(new NewGameRequest("Field", presetId));

            Assert.IsTrue(Expedition.IsActive);
            Assert.That(HandIds(), Is.EqualTo(new[] { card }));
        }

        [Test]
        public void NewGame_InExpeditionLocation_CardsBeyondHandCapacity_Skipped()
        {
            AddPreset("Full", m_Lucia, m_Vision, m_Talisman, m_Talisman, m_Vision);
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(LogType.Warning, new Regex(@"hand\[3\] is skipped: .*beyond the hand capacity 3"));
            Completed(new NewGameRequest("Field"));

            Assert.That(HandIds(), Is.EqualTo(new[] { "Vision", "Talisman", "Talisman" }));
        }

        [Test]
        public void NewGame_InExpeditionLocation_NoPresets_EntersWithoutExpedition()
        {
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(LogType.Warning, new Regex("has no expedition presets: entering it without an expedition"));
            Completed(new NewGameRequest("Field"));

            AssertEnteredWithoutExpedition();
        }

        [Test]
        public void NewGame_InExpeditionLocation_PresetHeroIsNotHero_EntersWithoutExpedition()
        {
            AddPreset("Wrong", m_Vision, m_Talisman);
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(
                LogType.Warning,
                new Regex("'Wrong': 'Vision' is not a hero card: entering .* without an expedition"));
            Completed(new NewGameRequest("Field"));

            AssertEnteredWithoutExpedition();
        }

        [Test]
        public void NewGame_InExpeditionLocation_NoGraph_CreatedCardsDestroyed()
        {
            AddPreset("Good", m_Lucia, m_Vision, m_Talisman);
            var location = new SerializedObject(m_Kit.Location);
            location.FindProperty("m_Graph").objectReferenceValue = null;
            location.ApplyModifiedPropertiesWithoutUndo();
            Completed(new ToMainMenuRequest());

            LogAssert.Expect(
                LogType.Warning,
                new Regex("'Good': the location has no field graph: entering .* without an expedition"));
            Completed(new NewGameRequest("Field"));

            AssertEnteredWithoutExpedition();
            Assert.IsNull(Loadout.Hero);
            Assert.IsEmpty(Loadout.Abilities);
        }
    }
}
