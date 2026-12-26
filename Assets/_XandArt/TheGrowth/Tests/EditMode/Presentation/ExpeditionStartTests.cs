using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Expeditions;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Locations;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Экран старта экспедиции без устройств ввода: клик по карте столбца, заполнение выбора при входе в область, места локаций
    /// Forest и Cave, карты их колод. Области - <c>Room</c> и <c>Start</c>, рука - 1 позиция.
    /// </summary>
    public sealed class ExpeditionStartTests
    {
        private const string Room = "Room";
        private const string Start = "Start";

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private AnimationProfile m_Profile;
        private Sprite m_Sprite;
        private LocationModel m_Forest;
        private LocationModel m_Cave;

        private SlotView m_Heroes;
        private SlotView m_Abilities;
        private LocationPlace m_ForestPlace;
        private LocationPlace m_CavePlace;
        private LocationDeckView m_Monsters;
        private LocationDeckView m_Resources;
        private ExpeditionStartButton m_Button;
        private SceneObjectView m_Exit;
        private EntityModel m_ButtonModel;
        private EntityModel m_ExitModel;

        private Entity m_Ann;
        private Entity m_Bob;
        private Entity m_AbilityA;
        private Entity m_AbilityB;

        private LoadoutSystem Loadout => m_Cards.Session.Get<LoadoutSystem>();
        private OpenLocationsSystem OpenLocations => m_Cards.Session.Get<OpenLocationsSystem>();
        private LocationSystem Locations => m_Cards.Session.Get<LocationSystem>();
        private LocationAreas Areas => m_Scene.Scope.Get<LocationAreas>();
        private CardInteraction Interaction => m_Scene.Scope.Get<CardInteraction>();
        private SceneObjectInteraction Objects => m_Scene.Scope.Get<SceneObjectInteraction>();
        private CardViewPool Pool => m_Scene.Scope.Get<CardViewPool>();

        [SetUp]
        public void SetUp()
        {
            // Без длительности: в EditMode анимации не идут
            m_Profile = ScriptableObject.CreateInstance<AnimationProfile>();
            m_Profile.time = 0f;
            m_Sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit, hasInventory: true);
            m_Kit.AddSlotsConfig(0, 1);
            var ann = m_Kit.HeroModel("Ann", m_Kit.Character("CharacterAnn"));
            var bob = m_Kit.HeroModel("Bob", m_Kit.Character("CharacterBob"));
            var abilityA = m_Kit.AbilityModel("AbilityA", null);
            var abilityB = m_Kit.AbilityModel("AbilityB", null);
            var wolf = m_Kit.Model("Wolf", null, "Monster");
            var bat = m_Kit.Model("Bat", null, "Monster");
            var mimic = m_Kit.Model("Mimic", null, "Monster", "Resource");
            m_Forest = AddLocation(
                "Forest",
                new DeckEntry(wolf, 2),
                new DeckEntry(m_Kit.Herb),
                new DeckEntry(bat, keepInDeck: true),
                new DeckEntry(m_Kit.Exit),
                new DeckEntry(wolf),
                new DeckEntry(null),
                new DeckEntry(mimic));
            m_Cave = AddLocation("Cave", new DeckEntry(bat));
            m_ButtonModel = m_Kit.SceneObjectModel("Button", "OnClicked:\n    trace [active object] click\n");
            m_ExitModel = m_Kit.SceneObjectModel("Exit Door", "OnClicked:\n    trace [active object] click\n");

            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            m_Ann = Create(ann);
            m_Bob = Create(bob);
            m_AbilityA = Create(abilityA);
            m_AbilityB = Create(abilityB);
            Create(m_Kit.Herb);
            OpenLocations.Open(m_Forest);
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene?.Dispose();
            m_Scene = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
            Object.DestroyImmediate(m_Sprite);
            Object.DestroyImmediate(m_Profile);
        }

#region Helpers

        private Entity Create(EntityModel model)
        {
            return m_Cards.Slots.Create(model, m_Cards.Slots.Inventory);
        }

        private LocationModel AddLocation(string id, params DeckEntry[] entries)
        {
            var deck = m_Kit.Add(m_Kit.Content.Asset<DeckModel>($"{id}Deck"));
            deck.EntryList.AddRange(entries);
            var location = m_Kit.Add(LocationTestKit.Location(m_Kit.Content, id, id, LocationType.Expedition));
            using var serialized = new SerializedObject(location);
            serialized.FindProperty("m_Deck").objectReferenceValue = deck;
            serialized.FindProperty("m_Picture").objectReferenceValue = m_Sprite;
            serialized.FindProperty("m_Graph").objectReferenceValue = m_Kit.Location.Graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return location;
        }

        private void Enter(string firstArea = Start)
        {
            m_Scene = new LocationTestScene(m_Cards, root => AddScreen(root, firstArea));
        }

        private void AddScreen(Transform root, string firstArea)
        {
            // Первая область - стартовая
            var first = AddArea(root, firstArea);
            var start = firstArea == Start ? first : AddArea(root, Start);
            start.gameObject.AddComponent<ExpeditionStartScreen>();
            m_Heroes = AddColumn(root, LoadoutRole.Hero, start);
            m_Abilities = AddColumn(root, LoadoutRole.Ability, start);
            m_ForestPlace = AddPlace(root, m_Forest, new Vector3(50f, 0f, 0f));
            m_CavePlace = AddPlace(root, m_Cave, new Vector3(60f, 0f, 0f));
            m_Monsters = AddDeckView(root, "Monster");
            m_Resources = AddDeckView(root, "Resource");
            m_Button = AddObjectView(root, m_ButtonModel).gameObject.AddComponent<ExpeditionStartButton>();
            m_Button.Set(m_Button.gameObject.AddComponent<SpriteRenderer>());
            m_Exit = AddObjectView(root, m_ExitModel);
            start.SetExit(m_Exit);
        }

        private static SceneObjectView AddObjectView(Transform root, EntityModel model)
        {
            var view = AddObject(root, model.Id).AddComponent<SceneObjectView>();
            view.Set(model, null, null);
            return view;
        }

        private static CameraArea AddArea(Transform root, string id)
        {
            var area = AddObject(root, id).AddComponent<CameraArea>();
            area.Set(id, Vector2.zero, Vector2.zero);
            return area;
        }

        private static SlotView AddColumn(Transform root, LoadoutRole role, CameraArea area)
        {
            var column = AddObject(root, role.ToString());
            column.AddComponent<CurveLayout>();
            var view = column.AddComponent<SlotView>();
            view.Initialize(SlotIds.Inventory);
            var filter = column.AddComponent<LoadoutFilter>();
            filter.SetRole(role);
            filter.SetArea(area);
            return view;
        }

        private LocationPlace AddPlace(Transform root, LocationModel location, Vector3 position)
        {
            var node = AddObject(root, location != null ? location.name : "Empty");
            node.transform.localPosition = position;
            node.AddComponent<BoxCollider>();
            var picture = AddObject(node.transform, "Picture").AddComponent<SpriteRenderer>();
            var hover = node.AddComponent<PictureHover>();
            hover.Set(picture.transform, Vector3.up, Vector3.zero, m_Profile, m_Profile);
            var place = node.AddComponent<LocationPlace>();
            place.Set(location, picture, hover);
            return place;
        }

        private static LocationDeckView AddDeckView(Transform root, string tag)
        {
            var column = AddObject(root, $"{tag} Column");
            column.AddComponent<CurveLayout>();
            var view = column.AddComponent<LocationDeckView>();
            view.SetTag(tag);
            return view;
        }

        private static GameObject AddObject(Transform parent, string name)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, worldPositionStays: false);
            return node;
        }

        private static string[] Names(LocationDeckView view)
        {
            return view.Cards.Select(card => card.Entity.Model.Id).ToArray();
        }

        private static PointerTarget Find(LocationPlace place)
        {
            var position = place.transform.position + Vector3.back * 10f;
            return new PointerRaycaster().Find(new Ray(position, Vector3.forward), 100f);
        }

#endregion


#region Column click

        [Test]
        public void Click_HeroAndAbility_Selected()
        {
            Enter();
            Assert.AreSame(m_Ann, Loadout.Hero);
            Assert.That(Loadout.Abilities, Is.EqualTo(new[] { m_AbilityA }));

            Interaction.Click(m_Bob);
            Interaction.Click(m_AbilityB);

            Assert.AreSame(m_Bob, Loadout.Hero);
            Assert.That(Loadout.Abilities, Is.EqualTo(new[] { m_AbilityB }));
        }

        [Test]
        public void ColumnCard_HoveredAndInspected_NotTaken()
        {
            Enter();

            Interaction.Point(m_Bob);
            Assert.AreSame(m_Bob, Interaction.Hovered);
            Assert.IsFalse(Interaction.TryTake(m_Bob));
            Assert.IsFalse(Interaction.Tap(m_Bob, default), "nothing is selected by a tap");
            Assert.IsNull(Interaction.Selected);
            Assert.That(Interaction.GetClickableCards(), Is.EquivalentTo(new[] { m_Ann, m_Bob, m_AbilityA, m_AbilityB }));

            Assert.IsTrue(m_Scene.Scope.Get<CardInspector>().TryOpen(m_Bob, Areas.Camera.Camera));
            Interaction.Click(m_Bob);
            Assert.AreSame(m_Ann, Loadout.Hero, "clicks are not accepted during the inspection");
        }

        [Test]
        public void Click_CardNotInColumn_Ignored()
        {
            Enter(Room);

            Interaction.Click(m_Bob);
            Interaction.Click(null);
            Interaction.Point(m_Bob);

            Assert.IsNull(Loadout.Hero);
            Assert.IsNull(Interaction.Hovered);
            Assert.IsEmpty(Interaction.GetClickableCards());
        }

        [Test]
        public void Click_InputBlockedOrScript_NotAccepted()
        {
            Enter();
            OpenLocations.Open(m_Cave);

            using (m_Scene.Scope.Get<InputService>().Block(this))
                AssertNotAccepted();

            var gate = new UniTaskCompletionSource();
            m_Cards.Runner.RunCode("test", _ => gate.Task).Forget();
            AssertNotAccepted();

            gate.TrySetResult();
            Interaction.Click(m_Bob);
            Objects.Click(m_CavePlace);
            Assert.AreSame(m_Bob, Loadout.Hero);
            Assert.AreSame(m_Cave, Loadout.Location);

            void AssertNotAccepted()
            {
                Interaction.Click(m_Bob);
                Objects.Click(m_CavePlace);
                Interaction.Point(m_Bob);
                Objects.Point(m_CavePlace);
                Assert.AreSame(m_Ann, Loadout.Hero);
                Assert.IsNull(Loadout.Location);
                Assert.IsNull(Interaction.Hovered);
                Assert.IsNull(Objects.Hovered);
                Assert.IsEmpty(Interaction.GetClickableCards());
            }
        }

#endregion


#region Fill

        [Test]
        public void EnterArea_FilledBeforeCardsAreInColumns()
        {
            Enter(Room);
            Assert.IsNull(Loadout.Hero);
            Entity heroAtLeave = null;
            Areas.ActiveChanged += () => heroAtLeave ??= Areas.Active == null ? Loadout.Hero : null;

            Locations.EnterArea(Start).Forget();

            Assert.AreSame(m_Ann, heroAtLeave);
            Assert.That(Loadout.Abilities, Is.EqualTo(new[] { m_AbilityA }));
        }

        [Test]
        public void LeaveArea_NotFilled()
        {
            Enter();
            Loadout.SetHero(null);

            Locations.EnterArea(Room).Forget();

            Assert.IsNull(Loadout.Hero);
        }

#endregion


#region Places

        [Test]
        public void Place_ShownWhileOpen()
        {
            Enter();
            Assert.IsTrue(m_ForestPlace.IsInteractive);
            Assert.AreSame(m_Sprite, m_ForestPlace.Picture.sprite);
            Assert.AreSame(m_ForestPlace, Find(m_ForestPlace).Object);
            Assert.IsFalse(m_CavePlace.gameObject.activeSelf);
            Assert.IsNull(Find(m_CavePlace).Object);

            OpenLocations.Open(m_Cave);
            Assert.AreSame(m_CavePlace, Find(m_CavePlace).Object);

            OpenLocations.Close(m_Forest);
            Assert.IsFalse(m_ForestPlace.gameObject.activeSelf);
        }

        [Test]
        public void ClickPlace_SelectsLocation_OthersDimmed()
        {
            OpenLocations.Open(m_Cave);
            Enter();
            Assert.AreNotEqual(Color.white, m_ForestPlace.Picture.color, "nothing is selected");

            Objects.Click(m_ForestPlace);
            AssertSelected(m_ForestPlace, m_CavePlace);

            Objects.Click(m_CavePlace);
            AssertSelected(m_CavePlace, m_ForestPlace);

            OpenLocations.Close(m_Cave);
            Assert.IsNull(Loadout.Location);

            void AssertSelected(LocationPlace selected, LocationPlace other)
            {
                Assert.AreSame(selected.Location, Loadout.Location);
                Assert.AreEqual(Color.white, selected.Picture.color);
                Assert.AreNotEqual(Color.white, other.Picture.color);
            }
        }

        // Закрыли и снова открыли под указателем
        [Test]
        public void PlaceHover_ResetWhenClosed()
        {
            Enter();
            var node = m_ForestPlace.Hover.Node;
            Objects.Point(m_ForestPlace);
            Assert.AreEqual(Vector3.up, node.localPosition);

            OpenLocations.Close(m_Forest);
            Assert.AreEqual(Vector3.zero, node.localPosition);
            Objects.Point(m_ForestPlace);
            Assert.IsNull(Objects.Hovered);

            OpenLocations.Open(m_Forest);
            Objects.Point(m_ForestPlace);
            Assert.AreEqual(Vector3.up, node.localPosition);
        }

#endregion


#region Start button

        [Test]
        public void StartButton_LockedWithoutHeroOrLocation()
        {
            Enter();
            var view = m_Button.GetComponent<SceneObjectView>();
            AssertLocked(isLocked: true);
            Assert.IsTrue(view.BlocksPointer);

            Loadout.SetLocation(m_Forest);
            AssertLocked(isLocked: false);

            Loadout.SetHero(null);
            AssertLocked(isLocked: true);

            Loadout.SetHero(m_Ann);
            AssertLocked(isLocked: false);

            void AssertLocked(bool isLocked)
            {
                Assert.AreEqual(isLocked, m_Button.Picture.color != Color.white);
                m_Cards.Trace.Entries.Clear();
                Assert.AreEqual(!isLocked, Objects.Click(view));
                Assert.AreEqual(isLocked ? 0 : 1, m_Cards.Trace.Entries.Count);
            }
        }

        // Выбор не меняется, события выбора нет
        [Test]
        public void StartButton_HeroLeavesInventory_Locked()
        {
            Loadout.SetLocation(m_Forest);
            Enter();
            var view = m_Button.GetComponent<SceneObjectView>();
            Assert.IsFalse(view.IsLocked);

            var slots = m_Cards.Slots.CreateExpedition(m_Kit.Location);
            m_Cards.Slots.Move(m_Ann, slots.Hand);

            Assert.AreSame(m_Ann, Loadout.Hero);
            Assert.IsTrue(view.IsLocked);
        }

#endregion


#region Exit

        [Test]
        public void Cancel_InventoryThenExit()
        {
            Enter();
            var cancel = m_Cards.Session.Get<SceneCancel>();
            m_Scene.Scope.Get<InventoryHand>().Toggle();
            Assert.IsTrue(cancel.TryCancel());
            Assert.IsEmpty(m_Cards.Trace.Entries, "the inventory is closed first");

            Assert.IsTrue(cancel.TryCancel());
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Exit Door: click" }));

            m_Scene.Dispose();
            m_Scene = null;
            Assert.IsFalse(cancel.TryCancel());
        }

        [Test]
        public void Cancel_ExitNotAccepted_NotUsed()
        {
            Enter();
            var cancel = m_Cards.Session.Get<SceneCancel>();
            var gate = new UniTaskCompletionSource();
            m_Cards.Runner.RunCode("test", _ => gate.Task).Forget();
            Assert.IsFalse(cancel.TryCancel());
            gate.TrySetResult();

            m_Exit.IsLocked = true;
            Assert.IsFalse(cancel.TryCancel());
            Assert.IsEmpty(m_Cards.Trace.Entries);
        }

        [Test]
        public void Cancel_AreaWithoutExit_NotUsed()
        {
            Enter(Room);

            Assert.IsFalse(m_Cards.Session.Get<SceneCancel>().TryCancel());
            Assert.IsEmpty(m_Cards.Trace.Entries);
        }

#endregion


#region Deck

        [Test]
        public void Deck_OneCardPerConfig_ByTag()
        {
            Enter();
            Assert.IsEmpty(m_Monsters.Cards);

            Loadout.SetLocation(m_Forest);

            Assert.That(Names(m_Monsters), Is.EqualTo(new[] { "Wolf", "Bat", "Mimic" }), "in the order of the deck");
            Assert.That(Names(m_Resources), Is.EqualTo(new[] { "Herb", "Mimic" }));
            var layout = m_Monsters.GetComponent<SlotLayout>();
            var pose = layout.GetPose(1, 3, Pool.Config.Thickness);
            Assert.IsTrue(m_Monsters.Cards[1].IsAt(pose));
            Assert.AreSame(m_Monsters.transform, m_Monsters.Cards[1].transform.parent);
            Assert.IsTrue(m_Monsters.Cards.All(card => CardSession.IsFaceUp(card.Entity)));
        }

        [Test]
        public void Deck_LocationSelectedBeforeEnter_ShownAtOnce()
        {
            Loadout.SetLocation(m_Forest);

            Enter();

            Assert.That(Names(m_Resources), Is.EqualTo(new[] { "Herb", "Mimic" }));
        }

        [Test]
        public void Deck_OtherSelection_CardsAreNotRebuilt()
        {
            Enter();
            Loadout.SetLocation(m_Forest);
            var cards = m_Monsters.Cards.ToArray();
            var entities = cards.Select(card => card.Entity).ToArray();

            Interaction.Click(m_AbilityB);
            Interaction.Click(m_Bob);

            Assert.That(m_Monsters.Cards, Is.EqualTo(cards));
            Assert.That(cards.Select(card => card.Entity), Is.EqualTo(entities));
        }

        [Test]
        public void Deck_LocationsChange_ViewsReturnToPool()
        {
            OpenLocations.Open(m_Cave);
            Enter();
            var count = Pool.CountActive;
            Loadout.SetLocation(m_Forest);
            Loadout.SetLocation(m_Cave);
            Assert.That(Names(m_Monsters), Is.EqualTo(new[] { "Bat" }));
            Assert.IsEmpty(m_Resources.Cards);

            Loadout.SetLocation(m_Forest);
            Assert.AreEqual(count + m_Monsters.Cards.Count + m_Resources.Cards.Count, Pool.CountActive);

            OpenLocations.Close(m_Forest);
            Assert.IsEmpty(m_Monsters.Cards);
            Assert.AreEqual(count, Pool.CountActive);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Deck_BrokenViewPrefab_OthersShown(bool isSelectedBeforeEnter)
        {
            var broken = new GameObject("Broken").AddComponent<CardView>();
            try
            {
                var wolf = m_Forest.Deck.Entries[0].Model;
                wolf.ComponentList.Add(new CardVisualSettings(null, null, null, prefab: broken));
                LogAssert.Expect(LogType.Exception, new Regex("'Broken' has empty animation nodes"));
                if (isSelectedBeforeEnter)
                    Loadout.SetLocation(m_Forest);

                Enter();
                if (!isSelectedBeforeEnter)
                    Objects.Click(m_ForestPlace);

                Assert.AreSame(m_Forest, Loadout.Location);
                Assert.That(Names(m_Monsters), Is.EqualTo(new[] { "Bat", "Mimic" }));
                Assert.That(Names(m_Resources), Is.EqualTo(new[] { "Herb", "Mimic" }));
            }
            finally
            {
                Object.DestroyImmediate(broken.gameObject);
            }
        }

        // Карта показа летит между указателем и местом
        [Test]
        public void DeckCard_OverPlace_PlaceIsClicked()
        {
            OpenLocations.Open(m_Cave);
            Enter();
            Loadout.SetLocation(m_Forest);
            var view = m_Monsters.Cards[0];
            PutOver(view, m_CavePlace);
            Assert.AreSame(m_CavePlace, Find(m_CavePlace).Object);

            Objects.Click(Find(m_CavePlace).Object);
            Assert.AreSame(m_Cave, Loadout.Location);

            Loadout.SetLocation(null);
            Assert.IsNull(view.Entity);
            Assert.IsFalse(view.IsPointerTransparent, "the view in the pool");

            var card = m_Scene.Presenter.FindCard(m_Bob);
            PutOver(card, m_CavePlace);
            Assert.AreSame(m_Bob, Find(m_CavePlace).Card, "a card of the session is over the place");

            // Лицом к лучу
            static void PutOver(CardView view, LocationPlace place)
            {
                var position = place.transform.position + Vector3.back * 3f;
                view.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
            }
        }

        // Карт показа для сессии нет: реестр, слоты, действия игрока
        [Test]
        public void DeckCards_OutsideSession()
        {
            Enter();
            var entities = m_Cards.Entities.Entities.ToArray();
            var nextId = m_Cards.Entities.NextInstanceId;

            Loadout.SetLocation(m_Forest);

            Assert.That(m_Cards.Entities.Entities, Is.EquivalentTo(entities));
            Assert.AreEqual(nextId, m_Cards.Entities.NextInstanceId);
            var card = m_Monsters.Cards[0].Entity;
            Assert.IsFalse(card.IsDestroyed);
            Assert.IsFalse(m_Cards.Entities.Contains(card));
            Assert.IsNull(m_Cards.Slots.GetSlot(card));

            Interaction.Point(card);
            Interaction.Click(card);
            Assert.IsNull(Interaction.Hovered);
            Assert.IsFalse(Interaction.TryTake(card));
            Assert.IsFalse(m_Scene.Scope.Get<CardInspector>().TryOpen(card, Areas.Camera.Camera));
        }

        [Test]
        public void LocationClosed_NoReaction()
        {
            Enter();
            Loadout.SetLocation(m_Forest);
            var pool = Pool;
            m_Scene.Dispose();
            m_Scene = null;

            Assert.DoesNotThrow(() => Loadout.SetLocation(null));
            Assert.DoesNotThrow(() => OpenLocations.Close(m_Forest));
            Assert.AreEqual(0, pool.CountActive);
        }

#endregion


#region Checks

        [Test]
        public void Checks_PlacesAndDecks()
        {
            var root = new GameObject("Root", typeof(LocationRoot));
            var lost = new GameObject("Lost");
            try
            {
                AddScreen(root.transform, Start);
                var places = new List<LocationPlace> { m_ForestPlace, m_CavePlace };
                var decks = new List<LocationDeckView> { m_Monsters, m_Resources };
                var filters = new List<LoadoutFilter> { m_Heroes.GetComponent<LoadoutFilter>() };
                var buttons = new List<ExpeditionStartButton> { m_Button };
                Assert.IsEmpty(ExpeditionStartChecks.Check(places, decks, filters, buttons));

                places.Add(AddPlace(root.transform, m_Forest, Vector3.zero));
                AssertError("location 'Forest' has several places: 'Forest', 'Forest'");

                var hub = LocationTestKit.Location(m_Kit.Content, "Hub", "Hub");
                places[2].Set(hub, places[2].Picture, places[2].Hover);
                AssertError("has the location 'Hub', which is not an expedition");

                places[2] = AddPlace(root.transform, null, Vector3.zero);
                AssertError("'Empty' has no location");

                places[2] = AddPlace(lost.transform, null, Vector3.zero);
                places[2].Set(m_Kit.Location, null);
                Object.DestroyImmediate(places[2].GetComponent<Collider>());
                var errors = string.Join("\n", ExpeditionStartChecks.Check(places, decks, filters, buttons));
                StringAssert.Contains("is not under a LocationRoot", errors);
                StringAssert.Contains("has no picture renderer", errors);
                StringAssert.Contains("has no collider", errors);

                places.RemoveAt(2);
                m_ForestPlace.Hover.Node.localScale = Vector3.one * 2f;
                AssertError("hover node with scale");

                m_ForestPlace.Hover.Node.localScale = Vector3.one;
                decks.Add(AddDeckView(lost.transform, "Monster"));
                AssertError("location deck view 'Monster Column' is not under a LocationRoot");

                decks.RemoveAt(2);
                filters.Add(AddColumn(root.transform, LoadoutRole.Ability, null).GetComponent<LoadoutFilter>());
                AssertError("loadout column 'hub/inventory' needs an area with ExpeditionStartScreen");

                filters[1].SetArea(AddArea(root.transform, Room));
                AssertError("loadout column 'hub/inventory' needs an area with ExpeditionStartScreen");

                filters.RemoveAt(1);
                m_Button.Set(null);
                AssertError($"expedition start button '{m_Button.name}' has no picture renderer");

                void AssertError(string message)
                {
                    StringAssert.Contains(message, ExpeditionStartChecks.Check(places, decks, filters, buttons).Single());
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(lost);
            }
        }

#endregion
    }
}
