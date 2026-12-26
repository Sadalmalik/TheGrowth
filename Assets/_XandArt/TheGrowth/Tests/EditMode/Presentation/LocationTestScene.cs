using System;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Locations;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Сцена локации для тестов вьюх: корень, вьюхи клеток поля на своих местах, колоды и руки, область локации. Карты - из
    /// префаба проекта, перемещения без длительности: в EditMode анимации не идут. Без экспедиции слотов в сцене нет.
    /// </summary>
    public sealed class LocationTestScene : IDisposable
    {
        private const string PrefabPath = "Assets/_XandArt/TheGrowth/Prefabs/Cards/CardView.prefab";

        private LocationRoot m_Root;

        public LocationScope Scope { get; private set; }

        public SlotPresenter Presenter => Scope.Get<SlotPresenter>();

        /// <param name="fill">Добавить в сцену свои объекты под корнем до входа в локацию.</param>
        public LocationTestScene(CardSession cards, Action<Transform> fill = null)
        {
            m_Root = new GameObject("Location").AddComponent<LocationRoot>();
            if (cards.Slots.Expedition != null)
                AddExpeditionSlots(cards.Slots.Expedition);

            fill?.Invoke(m_Root.transform);
            Scope = LocationScope.Create(cards.Session, cards.Kit.Location, m_Root.Initialize);
        }

        private void AddExpeditionSlots(ExpeditionSlots expedition)
        {
            foreach (var cell in expedition.Field.Cells)
                AddSlot<StackLayout>(cell.Id, cell.GraphSlot.Position);

            AddSlot<StackLayout>(SlotIds.Deck, new Vector3(0f, 0f, 20f));
            AddSlot<CurveLayout>(SlotIds.Hand, new Vector3(0f, 0f, -20f));
        }

        private void AddSlot<TLayout>(string id, Vector3 position) where TLayout : SlotLayout
        {
            var slot = new GameObject(id);
            slot.transform.SetParent(m_Root.transform, worldPositionStays: false);
            slot.transform.localPosition = position;
            slot.AddComponent<TLayout>();
            slot.AddComponent<SlotView>().Initialize(id);
        }

        // Конфиг вьюх - в реестр набора; до создания сессии. hasInventory - инвентарь на экране хаба
        public static void AddConfig(CardTestKit kit, bool hasInventory = false)
        {
            var animations = kit.Content.Track(ScriptableObject.CreateInstance<CardAnimationSet>());
            animations.SetInstant();
            kit.Add(kit.Content.Asset<CardViewConfig>("CardViewConfig"))
                .Set(AssetDatabase.LoadAssetAtPath<CardView>(PrefabPath), animations);
            kit.Add(LocationTestKit.Views(kit.Content, hasInventory: hasInventory));
        }

        public void Dispose()
        {
            Scope.Dispose();
            if (m_Root != null)
                Object.DestroyImmediate(m_Root.gameObject);

            m_Root = null;
        }
    }
}
