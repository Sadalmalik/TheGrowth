using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Несколько вьюх одного слота (<see cref="SlotFilter"/>) на экране с двумя столбцами карт инвентаря
    /// (<see cref="LoadoutFilter"/>: герои и способности): области <c>Room</c> и <c>Start</c>, столбцы - в <c>Start</c>, остальные карты -
    /// в стопке инвентаря. Герои Ann и Bob, у каждого своя способность, AnyA и AnyB подходят обоим; рука - 2 позиции.
    /// </summary>
    public sealed class SlotFilterTests
    {
        private const string Room = "Room";
        private const string Start = "Start";

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private SlotView m_Heroes;
        private SlotView m_Abilities;

        private Entity m_Ann;
        private Entity m_Bob;
        private Entity m_AnnAbility;
        private Entity m_BobAbility;
        private Entity m_AnyA;
        private Entity m_AnyB;
        private Entity m_Herb;

        private Slot Slot => m_Cards.Slots.Inventory;
        private LoadoutSystem Loadout => m_Cards.Session.Get<LoadoutSystem>();
        private LocationAreas Areas => m_Scene.Scope.Get<LocationAreas>();
        private SlotPresenter Presenter => m_Scene.Presenter;
        private SlotView Stack => Presenter.FindSlot(SlotIds.Inventory);

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit, hasInventory: true);
            m_Kit.AddSlotsConfig(0, 2);
            var ann = m_Kit.Character("CharacterAnn");
            var bob = m_Kit.Character("CharacterBob");
            var models = new[]
            {
                m_Kit.HeroModel("Ann", ann),
                m_Kit.AbilityModel("AnnAbility", ann),
                m_Kit.AbilityModel("AnyA", null),
                m_Kit.HeroModel("Bob", bob),
                m_Kit.AbilityModel("BobAbility", bob),
                m_Kit.Herb,
                m_Kit.AbilityModel("AnyB", null),
            };

            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            var cards = models.Select(model => m_Cards.Slots.Create(model, Slot)).ToArray();
            m_Ann = cards[0];
            m_AnnAbility = cards[1];
            m_AnyA = cards[2];
            m_Bob = cards[3];
            m_BobAbility = cards[4];
            m_Herb = cards[5];
            m_AnyB = cards[6];
            Loadout.PickHero(m_Ann);
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene?.Dispose();
            m_Scene = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
        }

        private void Enter(string area = Room, Action<Transform> fill = null)
        {
            m_Scene = new LocationTestScene(
                m_Cards,
                root =>
                {
                    // Первая область - стартовая
                    var first = AddArea(root, area);
                    var start = area == Start ? first : AddArea(root, Start);
                    m_Heroes = AddColumn(root, "Heroes", LoadoutRole.Hero, start);
                    m_Abilities = AddColumn(root, "Abilities", LoadoutRole.Ability, start);
                    fill?.Invoke(root);
                });
        }

        private static CameraArea AddArea(Transform root, string id)
        {
            var area = new GameObject(id).AddComponent<CameraArea>();
            area.transform.SetParent(root, worldPositionStays: false);
            area.Set(id, Vector2.zero, Vector2.zero);
            return area;
        }

        private static SlotView AddColumn(Transform root, string name, LoadoutRole role, CameraArea area)
        {
            var column = new GameObject().transform;
            column.SetParent(root, worldPositionStays: false);
            column.gameObject.AddComponent<CurveLayout>();
            var view = column.gameObject.AddComponent<SlotView>();
            view.Initialize(SlotIds.Inventory);
            view.name = name;
            var filter = column.gameObject.AddComponent<LoadoutFilter>();
            filter.SetRole(role);
            filter.SetArea(area);
            return view;
        }

        private string[] Names(SlotView view)
        {
            return Presenter.GetCards(view).Select(card => card.Model.Id).ToArray();
        }

        private bool IsDimmed(Entity card)
        {
            var layers = Presenter.FindCard(card).GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
            return layers.Single(layer => layer.name == "Background").color != Color.white;
        }

        private void AssertAllInStack()
        {
            Assert.That(Presenter.GetCards(Stack), Is.EqualTo(Slot.Entities), "in the order of the slot");
            Assert.IsEmpty(Presenter.GetCards(m_Heroes));
            Assert.IsEmpty(Presenter.GetCards(m_Abilities));
            Assert.IsFalse(Slot.Entities.Any(IsDimmed));
        }

        [Test]
        public void OtherArea_AllCardsInStack()
        {
            Enter();

            AssertAllInStack();
            Assert.AreEqual(Stack, Presenter.FindSlot(m_Ann));
        }

        [Test]
        public void EnterAndLeave_FittingCardsInColumns_ThenBack()
        {
            Enter();

            Areas.SwitchTo(Start);

            Assert.That(Names(m_Heroes), Is.EqualTo(new[] { "Bob", "Ann" }), "the selected one is on top");
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnnAbility", "AnyA" }));
            Assert.That(Names(Stack), Is.EqualTo(new[] { "BobAbility", "Herb" }));
            Assert.AreSame(m_Heroes.transform, Presenter.FindCard(m_Bob).transform.parent);
            Assert.That(
                Slot.Entities.Where(IsDimmed),
                Is.EquivalentTo(new[] { m_Bob, m_AnyB }),
                "not selected cards of the columns");

            Areas.Leave();
            AssertAllInStack();

            Areas.SwitchTo(Room);
            AssertAllInStack();
        }

        [Test]
        public void StartInArea_ColumnsAtOnce()
        {
            Enter(Start);

            Assert.That(Names(m_Heroes), Is.EqualTo(new[] { "Bob", "Ann" }));
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnnAbility", "AnyA" }));
            Assert.IsTrue(IsDimmed(m_AnyB));
        }

        [Test]
        public void Pick_OrderAndBrightness()
        {
            Enter(Start);

            Loadout.PickAbility(m_AnyB);

            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnnAbility", "AnyA", "AnyB" }));
            Assert.IsTrue(IsDimmed(m_AnnAbility));
            Assert.IsFalse(IsDimmed(m_AnyA) || IsDimmed(m_AnyB));
            var heights = Presenter.GetCards(m_Abilities)
                .Select(card => Presenter.FindCard(card).transform.localPosition.y);
            Assert.That(heights, Is.Ordered, "the next card lies above");
        }

        [Test]
        public void ChangeHero_AbilitiesChangePlaces()
        {
            Enter(Start);

            Loadout.PickHero(m_Bob);

            Assert.That(Names(m_Heroes), Is.EqualTo(new[] { "Ann", "Bob" }));
            Assert.That(Names(m_Abilities), Is.EquivalentTo(new[] { "BobAbility", "AnyA", "AnyB" }));
            Assert.AreSame(Stack, Presenter.FindSlot(m_AnnAbility));
            Assert.IsFalse(IsDimmed(m_AnnAbility));
        }

        [Test]
        public void HeldCard_StaysOnChange_PlaceIsChosenOnRelease()
        {
            Enter(Start);
            Presenter.Hold(m_AnyB);
            var parent = Presenter.FindCard(m_AnyB).transform.parent;
            Assert.IsFalse(IsDimmed(m_AnyB), "a held card is bright");

            Areas.Leave();

            Assert.IsTrue(Presenter.IsHeld(m_AnyB));
            Assert.AreSame(parent, Presenter.FindCard(m_AnyB).transform.parent);

            Assert.IsTrue(Presenter.Release(m_AnyB));
            AssertAllInStack();
        }

        [Test]
        public void HeldCard_ReleasedInColumn_DimmedAgain()
        {
            Enter(Start);
            Presenter.Hold(m_AnyB);
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnnAbility", "AnyA" }));

            Presenter.Release(m_AnyB);

            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnnAbility", "AnyA" }));
            Assert.IsTrue(IsDimmed(m_AnyB));
        }

        [Test]
        public void CreateAndDestroy_InColumn()
        {
            Enter(Start);

            var card = m_Cards.Slots.Create(m_AnyA.Model, Slot);
            Assert.AreSame(m_Abilities, Presenter.FindSlot(card));
            Assert.IsTrue(IsDimmed(card));

            m_Cards.Entities.Destroy(card);
            m_Cards.Entities.Destroy(m_AnnAbility);

            Assert.IsNull(Presenter.FindCard(card));
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnyA" }));
            Assert.AreEqual(Slot.Count, m_Scene.Scope.Get<CardViewPool>().CountActive);
        }

        // У рюкзака вьюхи нет: карта уходит со сцены и возвращается прямо в столбец
        [Test]
        public void MoveOutOfColumn_AndBack()
        {
            m_Cards.Slots.CreateExpedition(m_Kit.Location);
            Enter(Start);

            m_Cards.Slots.Move(m_AnyA, m_Cards.Slots.Expedition.Backpack);
            Assert.IsNull(Presenter.FindCard(m_AnyA));
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnnAbility" }));

            m_Cards.Slots.Move(m_AnyA, Slot);
            Assert.That(Names(m_Abilities), Is.EqualTo(new[] { "AnyB", "AnnAbility", "AnyA" }));

            var cell = m_Cards.Cell("a1");
            m_Cards.Slots.Move(m_AnyB, cell);
            Assert.AreSame(Presenter.FindSlot(cell.Id), Presenter.FindSlot(m_AnyB));
            Assert.IsFalse(IsDimmed(m_AnyB));
        }

        [Test]
        public void ReleasedView_IsBrightInPool()
        {
            Enter(Start);
            var view = Presenter.FindCard(m_AnyB);

            m_Cards.Entities.Destroy(m_AnyB);

            Assert.IsNull(view.Entity);
            var layers = view.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
            Assert.AreEqual(Color.white, layers.Single(layer => layer.name == "Background").color);
        }

        [Test]
        public void FilterWithoutArea_Warning_ViewNotUsed()
        {
            LogAssert.Expect(LogType.Warning, new Regex("'No area': the filter has no area"));
            SlotView view = null;

            Enter(Start, root => view = AddColumn(root, "No area", LoadoutRole.Hero, area: null));
            Areas.Leave();

            Assert.IsEmpty(Presenter.GetCards(view));
            AssertAllInStack();
        }

        [Test]
        public void TwoViewsWithoutFilter_Warning()
        {
            LogAssert.Expect(LogType.Warning, new Regex($"another view shows the slot '{SlotIds.Inventory}'"));

            Enter(Room, root =>
            {
                var view = new GameObject("Second");
                view.transform.SetParent(root, worldPositionStays: false);
                view.AddComponent<StackLayout>();
                view.AddComponent<SlotView>().Initialize(SlotIds.Inventory);
            });

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LocationClosed_NoReaction()
        {
            Enter(Start);
            var pool = m_Scene.Scope.Get<CardViewPool>();
            m_Scene.Dispose();
            m_Scene = null;

            Assert.DoesNotThrow(() => Loadout.PickAbility(m_AnyB));
            Assert.AreEqual(0, pool.CountActive);
        }
    }
}
