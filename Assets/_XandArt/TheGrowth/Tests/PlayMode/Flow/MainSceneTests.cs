using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Profile;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Variables;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Integrations.SaveFiles;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Locations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Сцена Main целиком: точка входа -> главное меню -> новая игра в тестовой экспедиции (отладочный герой из
    /// <c>GameConfig</c>) -> выход в меню; сохранение и загрузка в стартовом хабе <c>TestHub</c>; экспедиция из хаба (выбор ->
    /// старт -> ход -> конец -> выход в хаб) и загрузка сейва при неподтверждённых итогах экспедиции. Main грузится additive
    /// (сцена запуска тестов остаётся), сцены должны быть в Build Settings. Сохранения и профиль пишутся настоящими файлами во
    /// временные папки теста (<see cref="TestSavesFolder"/>); папку сохранений и профиль игрока тест не трогает.
    /// </summary>
    public sealed class MainSceneTests
    {
        private const string MainScene = "Main";
        private const string TestLocationScene = "TestLocation";
        private const string TestLocationId = "TestLocation";
        private const string TestHubScene = "TestHub";
        private const string TestHubId = "TestHub";
        private const float Timeout = 30f;

        // Seed новой игры экспедиционных тестов (раскладка TestLocation повторяема)
        private const ulong ExpeditionSeed = 20261104;

        private readonly TestSavesFolder m_Saves = new TestSavesFolder();

        // Экспедиция из хаба (StartExpeditionFromHub, EndExpedition)
        private GameStarter m_Starter;
        private Entity m_Hero;
        private IReadOnlyList<Entity> m_Abilities;
        private SaveSlotInfo m_LastSaved;

        private string SavesFolder
            => m_Saves.Folder;

        [SetUp]
        public void SetUp()
        {
            m_Saves.Create();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var name in new[] { TestLocationScene, TestHubScene, MainScene })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.IsValid() && scene.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(scene);
            }

            m_Saves.Delete();
        }

        [UnityTest]
        public IEnumerator NewGame_InExpeditionLocation_DebugExpedition_ExitToMenu_UnloadsLocationAndDisposesSession()
        {
            yield return SceneManager.LoadSceneAsync(MainScene, LoadSceneMode.Additive);
            var starter = FindStarter();

            yield return WaitUntil(
                () => starter.Flow is { State: FlowState.MainMenu, IsTransitioning: false },
                "main menu");
            var flow = starter.Flow;

            flow.Request(new NewGameRequest(TestLocationId)).Forget();
            yield return WaitUntil(
                () => flow is { State: FlowState.Expedition, IsTransitioning: false },
                "test location");

            var scene = SceneManager.GetSceneByName(TestLocationScene);
            Assert.IsTrue(scene.isLoaded, "the location scene is loaded");
            Assert.AreEqual(scene, SceneManager.GetActiveScene(), "the location scene is active");

            var behaviours = FindBehaviours(scene);
            Assert.That(behaviours.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(
                behaviours,
                Has.All.Matches<LocationLogBehaviour>(behaviour => behaviour.IsInitialized),
                "all behaviours are initialized");
            Assert.That(
                behaviours,
                Has.Some.Matches<LocationLogBehaviour>(behaviour => !behaviour.gameObject.activeInHierarchy),
                "an inactive behaviour is initialized too");

            var session = flow.Session;
            var location = flow.Location;
            Assert.IsNotNull(session);
            Assert.AreEqual(TestLocationId, location.Model.Id);
            var expedition = session.Get<ExpeditionSystem>();
            Assert.IsTrue(expedition.IsActive, "the debug hero of GameConfig starts the expedition");
            Assert.AreEqual("Lucia", session.Get<SlotSystem>().Expedition.Hero.Model.Id);
            Assert.That(
                session.Get<SlotSystem>().Expedition.Hand.Entities.Select(card => card.Model.Id),
                Is.EqualTo(new[] { "Vision", "Teleport", "Talisman" }));
            yield return WaitUntil(() => flow.CanSave, "the cards around the hero are flipped");
            Assert.IsNotNull(session.Get<IGameVariables>().Variables, "game variables are in the session");
            Assert.AreEqual(
                m_Saves.ProfileFolder,
                ((ProfileFileStorage)starter.Global.Get<IProfileStorage>()).Folder,
                "the test profile folder");

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.MainMenu, IsTransitioning: false }, "exit to menu");

            Assert.IsFalse(SceneManager.GetSceneByName(TestLocationScene).isLoaded, "the location scene is unloaded");
            Assert.IsTrue(location.IsDisposed);
            Assert.IsTrue(session.IsDisposed);
            Assert.IsNull(flow.Session);
            Assert.That(
                behaviours,
                Has.All.Matches<LocationLogBehaviour>(
                    behaviour => behaviour.IsDisposed && behaviour.WasCancelledOnDispose));
        }

        [UnityTest]
        public IEnumerator NewGame_Save_ExitToMenu_Load_ReturnsToSameLocation()
        {
            var playerSaves = SnapshotFolder(SaveFileStorage.DefaultFolder);
            var playerProfile = SnapshotFile(
                Path.Combine(ProfileFileStorage.DefaultFolder, ProfileFileStorage.FileName));
            yield return SceneManager.LoadSceneAsync(MainScene, LoadSceneMode.Additive);
            var starter = FindStarter();

            yield return WaitUntil(
                () => starter.Flow is { State: FlowState.MainMenu, IsTransitioning: false },
                "main menu");
            var flow = starter.Flow;

            flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.Hub, IsTransitioning: false }, "the start hub");
            Assert.AreEqual(TestHubId, flow.Location.Model.Id, "TestHub is the start location");
            var session = flow.Session;

            // Переменная профиля из примера объявлений (Content/Variables) пишется в профиль теста
            Assert.IsTrue(
                starter.Global.Get<VariableCatalog>().TryGet("ending_seen", out var endingSeen),
                "the example declarations are in the content registry");
            starter.Profile.Variables.Set(endingSeen, true);
            Assert.IsTrue(
                File.Exists(Path.Combine(m_Saves.ProfileFolder, ProfileFileStorage.FileName)),
                "the profile is written to the test folder");

            var request = SaveGameRequest.Manual();
            yield return flow.Request(request).ToCoroutine();
            Assert.IsNotNull(request.Saved, "saved");
            var slotId = request.Saved.SlotId;
            Assert.AreEqual(TestHubId, request.Saved.Meta.Location);
            Assert.IsTrue(
                File.Exists(Path.Combine(SavesFolder, slotId + SaveFileStorage.Extension)),
                "the slot file is written");

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.MainMenu, IsTransitioning: false }, "exit to menu");
            Assert.IsTrue(session.IsDisposed);
            Assert.IsFalse(SceneManager.GetSceneByName(TestHubScene).isLoaded);

            IReadOnlyList<SaveSlotInfo> slots = null;
            yield return starter.Saves.ListAsync().ToCoroutine(result => slots = result);
            Assert.That(
                slots.Select(slot => slot.SlotId),
                Is.EquivalentTo(new[] { slotId, SaveService.GetAutosaveSlotId(0) }),
                "the manual slot and the exit autosave");

            flow.Request(new LoadGameRequest(slotId)).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.Hub, IsTransitioning: false }, "loaded location");

            Assert.IsNotNull(flow.Session);
            Assert.AreNotSame(session, flow.Session);
            Assert.AreEqual(TestHubId, flow.Location.Model.Id);
            Assert.IsTrue(SceneManager.GetSceneByName(TestHubScene).isLoaded, "the saved location scene is loaded");

            SaveGame save = null;
            yield return starter.Saves.LoadAsync(slotId).ToCoroutine(result => save = result);
            Assert.IsNotNull(save.GetSection("locations"));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                Assert.IsNotEmpty(save.Thumbnail, "a thumbnail when there is a screen");

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(
                () => flow is { State: FlowState.MainMenu, IsTransitioning: false },
                "exit to menu after loading");
            Assert.That(
                SnapshotFolder(SaveFileStorage.DefaultFolder),
                Is.EqualTo(playerSaves),
                "the player's saves folder is untouched");
            Assert.AreEqual(
                playerProfile,
                SnapshotFile(Path.Combine(ProfileFileStorage.DefaultFolder, ProfileFileStorage.FileName)),
                "the player's profile is untouched");
        }

        [UnityTest]
        public IEnumerator Expedition_FromHub_Turn_End_Leave_ReturnsToHub()
        {
            yield return StartExpeditionFromHub();
            var flow = m_Starter.Flow;
            var session = flow.Session;
            var slots = session.Get<SlotSystem>();
            var loadout = session.Get<LoadoutSystem>();

            yield return EndExpedition();
            Assert.IsNull(m_LastSaved, "OnExpeditionEnded waits for the player");
            Assert.AreEqual(FlowState.Expedition, flow.State, "the player stays on the scene until leaving");
            Assert.IsTrue(SceneManager.GetSceneByName(TestLocationScene).isLoaded);

            var saved = new List<SaveSlotInfo>();
            flow.Saved += saved.Add;
            flow.Request(new LeaveExpeditionRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.Hub, IsTransitioning: false }, "back in the hub");

            Assert.AreEqual(TestHubId, flow.Location.Model.Id);
            Assert.IsTrue(SceneManager.GetSceneByName(TestHubScene).isLoaded);
            Assert.IsFalse(SceneManager.GetSceneByName(TestLocationScene).isLoaded, "the expedition scene is unloaded");
            Assert.AreSame(m_Hero, loadout.Hero, "the selection is unchanged");
            Assert.That(loadout.Abilities, Is.EqualTo(m_Abilities));
            Assert.That(
                new[] { m_Hero }.Concat(m_Abilities).Select(slots.GetSlot),
                Has.All.SameAs(slots.Inventory),
                "the hero and the abilities are back in the inventory");

            yield return WaitUntil(() => saved.Count > 0, "OnExpeditionEnded and OnHubEntered: autosave");
            Assert.AreEqual(1, saved.Count, "one autosave for both events");
            Assert.AreEqual(SaveSlotKind.Auto, saved[0].Meta.Kind);
            Assert.AreEqual(TestHubId, saved[0].Meta.Location);

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.MainMenu, IsTransitioning: false }, "exit to menu");
        }

        [UnityTest]
        public IEnumerator Load_SavedAfterExpeditionEnd_ReturnsToResult_ThenHub()
        {
            yield return StartExpeditionFromHub();
            var flow = m_Starter.Flow;
            yield return EndExpedition();

            var request = SaveGameRequest.Manual();
            yield return flow.Request(request).ToCoroutine();
            Assert.IsNotNull(request.Saved, "saved after the end, before leaving");
            Assert.AreEqual(TestLocationId, request.Saved.Meta.Location);

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.MainMenu, IsTransitioning: false }, "exit to menu");

            flow.Request(new LoadGameRequest(request.Saved.SlotId)).Forget();
            yield return WaitUntil(
                () => flow is { State: FlowState.Expedition, IsTransitioning: false },
                "loaded into the ended expedition");

            Assert.IsTrue(SceneManager.GetSceneByName(TestLocationScene).isLoaded);
            var session = flow.Session;
            var expedition = session.Get<ExpeditionSystem>();
            Assert.IsFalse(expedition.IsActive);
            Assert.AreEqual(ExpeditionResult.Defeat, expedition.PendingEnd.Result);
            var hero = session.Get<LoadoutSystem>().Hero;
            Assert.AreEqual(m_Hero.InstanceId, hero.InstanceId, "the selection is loaded");
            Assert.AreSame(session.Get<SlotSystem>().Inventory, session.Get<SlotSystem>().GetSlot(hero));

            flow.Request(new LeaveExpeditionRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.Hub, IsTransitioning: false }, "back in the hub");
            Assert.AreEqual(TestHubId, flow.Location.Model.Id, "the hub of the start");
            Assert.IsNull(expedition.PendingEnd);

            flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(
                () => flow is { State: FlowState.MainMenu, IsTransitioning: false },
                "exit to menu after loading");
        }

#region Expedition helpers

        /// <summary>
        /// Main -> главное меню -> новая игра (стартовый хаб TestHub) -> Lucia, Vision, Teleport, Talisman контента - в инвентарь и в
        /// выбор -> <see cref="StartExpeditionRequest"/> в TestLocation. Записанные слоты - в <see cref="m_LastSaved"/>.
        /// </summary>
        private IEnumerator StartExpeditionFromHub()
        {
            yield return SceneManager.LoadSceneAsync(MainScene, LoadSceneMode.Additive);
            m_Starter = FindStarter();
            yield return WaitUntil(
                () => m_Starter.Flow is { State: FlowState.MainMenu, IsTransitioning: false },
                "main menu");
            var flow = m_Starter.Flow;
            flow.Saved += slot => m_LastSaved = slot;

            // Раскладка повторяема: в EndExpedition у героя или телепорта есть ход
            var configure = flow.ConfigureSession;
            flow.ConfigureSession = created =>
            {
                configure?.Invoke(created);
                created.Get<RngSystem>().NewGameSeed = ExpeditionSeed;
            };

            flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => flow is { State: FlowState.Hub, IsTransitioning: false }, "the start hub");
            Assert.AreEqual(TestHubId, flow.Location.Model.Id);

            var session = flow.Session;
            var content = m_Starter.Global.Get<IContentRegistry>();
            var slots = session.Get<SlotSystem>();
            var loadout = session.Get<LoadoutSystem>();
            m_Hero = slots.Create(content.Get<EntityModel>("Lucia"), slots.Inventory);
            loadout.SetHero(m_Hero);
            var abilities = new[] { "Vision", "Teleport", "Talisman" };
            for (var i = 0; i < abilities.Length; i++)
                loadout.SetHand(i, slots.Create(content.Get<EntityModel>(abilities[i]), slots.Inventory));

            m_Abilities = loadout.Abilities;

            flow.Request(new StartExpeditionRequest(TestLocationId)).Forget();
            yield return WaitUntil(
                () => flow is { State: FlowState.Expedition, IsTransitioning: false },
                "the expedition");

            var expedition = session.Get<ExpeditionSystem>();
            Assert.IsTrue(expedition.IsActive);
            Assert.IsFalse(SceneManager.GetSceneByName(TestHubScene).isLoaded, "the hub is unloaded");
            Assert.IsTrue(SceneManager.GetSceneByName(TestLocationScene).isLoaded);
            Assert.AreSame(m_Hero, slots.Expedition.Hero);
            Assert.That(
                slots.Expedition.Hand.Entities,
                Is.EqualTo(m_Abilities),
                "the selected abilities are in the hand");
            Assert.AreEqual(TestHubId, session.Get<LocationSystem>().LastHub.Id);
            Assert.AreEqual(25, expedition.TurnsLeft, "Lucia: set turns left to 25");
            yield return WaitUntil(() => flow.CanSave, "the cards around the hero are flipped");
        }

        /// <summary>
        /// Ход - пропуск хода (<c>OnTurnSkipped: add -1 to turns left</c>; монстры первые ходы только тратят заряды); конец -
        /// счётчик 0 и ход героя (или телепорт к нему): <c>Cards.HeroStep</c> объявляет поражение. Итог ждёт подтверждения.
        /// </summary>
        private IEnumerator EndExpedition()
        {
            var flow = m_Starter.Flow;
            var session = flow.Session;
            var expedition = session.Get<ExpeditionSystem>();

            bool skipped = false;
            yield return expedition.SkipTurn().ToCoroutine(result => skipped = result);
            Assert.IsTrue(skipped, "the skip is accepted");
            Assert.IsTrue(expedition.IsActive);
            Assert.AreEqual(24, expedition.TurnsLeft, "OnTurnSkipped of Game.script spends the turn");
            Assert.AreEqual(2, expedition.TurnNumber);

            expedition.SetTurnsLeft(0);
            var teleport = m_Abilities.First(card => card.Model.Id == "Teleport");
            var card = expedition.GetAllowedMoves(m_Hero).Count > 0 ? m_Hero : teleport;
            var target = expedition.GetAllowedMoves(card).First();
            m_LastSaved = null;
            bool played = false;
            yield return expedition.Play(card, target).ToCoroutine(result => played = result);

            Assert.IsTrue(played, $"{card} to {target} is accepted");
            Assert.IsFalse(expedition.IsActive, "no turns left: defeat");
            Assert.IsNotNull(expedition.PendingEnd);
        }

#endregion

        // Размер и время записи файла; null, если файла нет
        private static string SnapshotFile(string path)
        {
            if (!File.Exists(path))
                return null;

            var file = new FileInfo(path);
            return $"{file.Length} {file.LastWriteTimeUtc.Ticks}";
        }

        // Файлы папки с размером и временем записи; пустой список, если папки нет
        private static List<string> SnapshotFolder(string folder)
        {
            if (!Directory.Exists(folder))
                return new List<string>();

            return Directory.GetFiles(folder)
                .Select(path => new FileInfo(path))
                .Select(file => $"{file.Name} {file.Length} {file.LastWriteTimeUtc.Ticks}")
                .OrderBy(entry => entry, StringComparer.Ordinal)
                .ToList();
        }

        private static GameStarter FindStarter()
        {
            var main = SceneManager.GetSceneByName(MainScene);
            Assert.IsTrue(main.isLoaded, "Main is loaded");
            foreach (var root in main.GetRootGameObjects())
            {
                if (root.TryGetComponent<GameStarter>(out var starter))
                    return starter;
            }

            Assert.Fail($"No {nameof(GameStarter)} on root objects of {MainScene}");
            return null;
        }

        private static List<LocationLogBehaviour> FindBehaviours(Scene scene)
        {
            var behaviours = new List<LocationLogBehaviour>();
            foreach (var root in scene.GetRootGameObjects())
                behaviours.AddRange(root.GetComponentsInChildren<LocationLogBehaviour>(true));

            return behaviours;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            var deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"Timeout ({Timeout} s) waiting for: {what}");

                yield return null;
            }
        }
    }
}
