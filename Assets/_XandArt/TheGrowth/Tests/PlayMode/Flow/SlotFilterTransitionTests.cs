using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Столбцы карт инвентаря (<see cref="LoadoutFilter"/>) во второй области настоящей сцены хаба: карты вылетают из стопки при
    /// входе и возвращаются при выходе, загрузка в этой области, выход в меню во время перелёта. Область и столбцы создаются
    /// кодом, карты - все герои и способности контента.
    /// </summary>
    public sealed class SlotFilterTransitionTests : ExpeditionSceneFixture
    {
        private const string HubScene = "TestHub";
        private const string StartId = "Test Start";

        private VirtualInput m_Input;
        private SlotView m_Heroes;
        private SlotView m_Abilities;

        private LocationAreas Areas => Flow.Location.Get<LocationAreas>();
        private LocationSystem Locations => Flow.Session.Get<LocationSystem>();
        private LoadoutSystem Loadout => Flow.Session.Get<LoadoutSystem>();
        private SlotView Stack => Presenter.FindSlot(SlotIds.Inventory);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });

            foreach (var model in Content.GetAll<EntityModel>())
            {
                if (model.FindSettings<HeroCardSettings>() != null || model.FindSettings<AbilityCardSettings>() != null)
                    Slots.Create(model, Slots.Inventory);
            }

            Loadout.Fill();
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            m_Input.Dispose();
        }

        // До создания области локации
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != HubScene)
                return;

            var root = LocationRoot.Find(scene.GetRootGameObjects(), scene.name);
            var area = new GameObject(StartId).AddComponent<CameraArea>();
            area.transform.SetParent(root.transform, worldPositionStays: false);
            area.transform.position = new Vector3(100f, 0f, 0f);
            var camera = Content.GetSingle<LocationViewConfig>().GetEntry(LocationType.Expedition).Camera;
            area.Set(StartId, Vector2.zero, Vector2.zero, camera);
            m_Heroes = AddColumn(area, LoadoutRole.Hero, Vector3.left * 3f);
            m_Abilities = AddColumn(area, LoadoutRole.Ability, Vector3.right * 3f);
        }

        private static SlotView AddColumn(CameraArea area, LoadoutRole role, Vector3 position)
        {
            var column = new GameObject();
            column.transform.SetParent(area.transform, worldPositionStays: false);
            column.transform.localPosition = position;
            column.AddComponent<CurveLayout>();
            var view = column.AddComponent<SlotView>();
            view.Initialize(SlotIds.Inventory);
            var filter = column.AddComponent<LoadoutFilter>();
            filter.SetRole(role);
            filter.SetArea(area);
            return view;
        }

        private void AssertInColumns()
        {
            foreach (var card in Slots.Inventory.Entities)
            {
                bool isHero = HeroRules.CanBeHero(card.Model, out _);
                bool isAbility = HeroRules.CanBeInHand(card.Model, Loadout.Hero.Model, out _);
                var expected = isHero
                    ? m_Heroes
                    : isAbility
                        ? m_Abilities
                        : Stack;
                Assert.AreSame(expected, Presenter.FindSlot(card), card.ToString());
                Assert.AreSame(expected.transform, Presenter.FindCard(card).transform.parent);
            }

            Assert.AreSame(Loadout.Hero, Presenter.GetCards(m_Heroes).Last());
            Assert.AreSame(Loadout.Abilities.Last(), Presenter.GetCards(m_Abilities).Last());
        }

        private bool IsInPlace(Entity card)
        {
            var view = Presenter.FindSlot(card);
            var cards = Presenter.GetCards(view);
            var thickness = Content.GetSingle<CardViewConfig>().Thickness;
            var pose = view.Layout.GetPose(cards.IndexOf(card), cards.Count, thickness);
            return Presenter.FindCard(card).IsAt(pose);
        }

        private IEnumerator WaitForCards()
        {
            yield return WaitUntil(() => Slots.Inventory.Entities.All(IsInPlace));
        }

        private void EnterArea(string areaId)
        {
            var command = new EnterAreaCommand { Area = areaId };
            var runner = Flow.Session.Scripts;
            runner.RunCode("test", command.Execute, runner.RootContext, Locations.Scope).Forget();
        }

        private IEnumerator WaitForArea(string areaId)
        {
            yield return WaitUntil(() => Areas.Active != null && Areas.Active.Id == areaId && Flow.CanSave);
        }

        [UnityTest]
        public IEnumerator EnterAndLeave_CardsFlyFromStackAndBack()
        {
            var room = Areas.Current.Id;
            yield return WaitForCards();

            EnterArea(StartId);
            Assert.AreEqual(Slots.Inventory.Count, Presenter.GetCards(Stack).Count, "the camera is still in the room");
            yield return WaitUntil(() => Areas.Active != null);
            AssertInColumns();
            Assert.IsFalse(IsInPlace(Loadout.Hero), "the card flies");
            yield return WaitForArea(StartId);
            yield return WaitForCards();

            EnterArea(room);
            Assert.AreEqual(StartId, Areas.Current.Id, "the camera is still here");
            Assert.That(Presenter.GetCards(Stack), Is.EqualTo(Slots.Inventory.Entities));
            Assert.IsFalse(IsInPlace(Loadout.Hero));
            yield return WaitForArea(room);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator PickAbility_LowestCardMovesAtOnce()
        {
            EnterArea(StartId);
            yield return WaitForArea(StartId);
            yield return WaitForCards();
            var card = Presenter.GetCards(m_Abilities).First();

            Loadout.PickAbility(card);

            Assert.AreSame(card, Presenter.GetCards(m_Abilities).Last());
            Assert.IsTrue(Presenter.FindCard(card).IsMoving);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_InArea_CardsInColumnsAtOnce()
        {
            EnterArea(StartId);
            yield return WaitForArea(StartId);
            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            var session = Flow.Session;

            Flow.Request(new LoadGameRequest(save.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, Location: { } } && Flow.Session != session);

            AssertInColumns();
            Assert.IsTrue(Slots.Inventory.Entities.All(IsInPlace));
            yield return WaitUntil(() => !Flow.IsTransitioning);
        }

        [UnityTest]
        public IEnumerator ExitToMenu_WhileCardsFly()
        {
            EnterArea(StartId);
            yield return WaitUntil(() => Areas.Active != null);
            Assert.IsFalse(IsInPlace(Loadout.Hero));

            yield return Flow.Request(new ExitToMenuRequest()).ToCoroutine();

            Assert.AreEqual(FlowState.MainMenu, Flow.State);
        }
    }
}
