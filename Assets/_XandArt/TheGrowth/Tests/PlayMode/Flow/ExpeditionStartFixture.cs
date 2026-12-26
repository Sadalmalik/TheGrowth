using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Настоящая сцена хаба с экраном старта экспедиции во второй области <see cref="StartId"/>: столбцы героев и способностей,
    /// место локации, карты её колоды. Экран создаётся кодом, карты инвентаря - все герои и способности контента, локация -
    /// первая экспедиция контента.
    /// </summary>
    public abstract class ExpeditionStartFixture : ExpeditionSceneFixture
    {
        protected const string StartId = "Test Start";
        private const string HubScene = "TestHub";

        private VirtualInput m_Input;

        protected SlotView Heroes { get; private set; }
        protected SlotView Abilities { get; private set; }
        protected LocationPlace Place { get; private set; }
        protected LocationDeckView Deck { get; private set; }

        protected LocationAreas Areas => Flow.Location.Get<LocationAreas>();
        protected LocationSystem Locations => Flow.Session.Get<LocationSystem>();
        protected LoadoutSystem Loadout => Flow.Session.Get<LoadoutSystem>();
        protected SlotView Stack => Presenter.FindSlot(SlotIds.Inventory);

        [UnitySetUp]
        public IEnumerator EnterHub()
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

            Flow.Session.Get<OpenLocationsSystem>().Open(Place.Location);
        }

        [UnityTearDown]
        public IEnumerator RemoveInput()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            m_Input.Dispose();
            yield break;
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
            area.gameObject.AddComponent<ExpeditionStartScreen>();
            Heroes = AddColumn(area, LoadoutRole.Hero, Vector3.left * 4f);
            Abilities = AddColumn(area, LoadoutRole.Ability, Vector3.right * 4f);
            Place = AddPlace(area, Vector3.forward * 2f);
            Deck = AddDeck(area, Vector3.back * 2f);
        }

        private static SlotView AddColumn(CameraArea area, LoadoutRole role, Vector3 position)
        {
            var column = AddObject(area.transform, role.ToString(), position);
            column.AddComponent<CurveLayout>();
            var view = column.AddComponent<SlotView>();
            view.Initialize(SlotIds.Inventory);
            var filter = column.AddComponent<LoadoutFilter>();
            filter.SetRole(role);
            filter.SetArea(area);
            return view;
        }

        private LocationPlace AddPlace(CameraArea area, Vector3 position)
        {
            var node = AddObject(area.transform, "Place", position);
            node.AddComponent<BoxCollider>();
            var picture = AddObject(node.transform, "Picture", Vector3.zero).AddComponent<SpriteRenderer>();
            var place = node.AddComponent<LocationPlace>();
            var location = Content.GetAll<LocationModel>().First(model => model.Type == LocationType.Expedition);
            place.Set(location, picture);
            return place;
        }

        private LocationDeckView AddDeck(CameraArea area, Vector3 position)
        {
            var column = AddObject(area.transform, "Deck", position);
            column.AddComponent<CurveLayout>();
            var view = column.AddComponent<LocationDeckView>();
            var tagged = Place.Location.Deck.Entries.First(entry => entry.IsValid && entry.Model.Tags.Count > 0);
            view.SetTag(tagged.Model.Tags[0]);
            return view;
        }

        private static GameObject AddObject(Transform parent, string name, Vector3 position)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, worldPositionStays: false);
            node.transform.localPosition = position;
            return node;
        }

        protected bool IsInPlace(Entity card)
        {
            var view = Presenter.FindSlot(card);
            var cards = Presenter.GetCards(view);
            var thickness = Content.GetSingle<CardViewConfig>().Thickness;
            var pose = view.Layout.GetPose(cards.IndexOf(card), cards.Count, thickness);
            return Presenter.FindCard(card).IsAt(pose);
        }

        protected IEnumerator WaitForCards()
        {
            yield return WaitUntil(() => Slots.Inventory.Entities.All(IsInPlace));
        }

        protected void EnterArea(string areaId)
        {
            var command = new EnterAreaCommand { Area = areaId };
            var runner = Flow.Session.Scripts;
            runner.RunCode("test", command.Execute, runner.RootContext, Locations.Scope).Forget();
        }

        protected IEnumerator WaitForArea(string areaId)
        {
            yield return WaitUntil(() => Areas.Active != null && Areas.Active.Id == areaId && Flow.CanSave);
        }

        protected IEnumerator EnterStart()
        {
            EnterArea(StartId);
            yield return WaitForArea(StartId);
            yield return WaitForCards();
        }
    }
}
