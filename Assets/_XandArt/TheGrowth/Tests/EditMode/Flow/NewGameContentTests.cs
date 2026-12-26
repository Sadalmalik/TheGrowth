using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Architecture.Events;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Locations;
using TheGrowth.Tests.EditMode.Saves;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEditor;

namespace TheGrowth.Tests.EditMode.Flow
{
    /// <summary>
    /// Новая игра на контенте проекта (реестр, <c>GameConfig</c>, <c>Game.script</c>) без сцен: выданных карт и открытых локаций
    /// хватает, чтобы начать экспедицию. Состав карт и локаций настраивает автор - имена здесь не проверяются.
    /// </summary>
    public sealed class NewGameContentTests
    {
        private LocationTestKit m_Objects;
        private FakeSceneService m_Scenes;
        private LifetimeScope m_Global;
        private GameFlow m_Flow;

        [SetUp]
        public void SetUp()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            var config = registry.GetSingle<GameConfig>();
            var journal = new List<string>();
            m_Objects = new LocationTestKit();
            m_Scenes = new FakeSceneService(journal);
            m_Scenes.Add(config.StartLocation.SceneName, () => m_Objects.Scene("start", journal));

            m_Global = new LifetimeScope("Global");
            var container = m_Global.Container;
            container.Add(registry);
            container.Add(new ScriptLanguage(ScriptRegistry.FromLoadedAssemblies()));
            container.Add(new EventBus());
            container.Add(VariableCatalog.FromContent(registry));
            container.Add(m_Scenes);
            container.Add(new InputService());
            container.Add(new FakeLoadingScreen());
            container.Add(new MemorySaveStorage());
            container.Add(new SaveService());
            m_Flow = container.Add(new GameFlow(m_Global, config));
            container.Init();
        }

        [TearDown]
        public void TearDown()
        {
            m_Global.Dispose();
            m_Scenes.DestroyAll();
            m_Objects.Dispose();
        }

        [Test]
        public void NewGame_EveryHero_CanStartInEveryOpenLocation()
        {
            Completed(new ToMainMenuRequest());
            Completed(new NewGameRequest());

            Assert.AreEqual(FlowState.Hub, m_Flow.State);
            var loadout = m_Flow.Session.Get<LoadoutSystem>();
            var cards = m_Flow.Session.Get<SlotSystem>().Inventory.Entities.ToList();
            var locations = m_Flow.Session.Get<OpenLocationsSystem>().Locations;
            var heroes = cards.Where(card => HeroRules.CanBeHero(card.Model, out _)).ToList();
            Assert.IsNotEmpty(heroes, "heroes in the inventory");
            Assert.IsNotEmpty(locations, "open locations");
            foreach (var hero in heroes)
            {
                loadout.SetHero(hero);
                foreach (var card in cards)
                {
                    var index = loadout.Abilities.Count;
                    if (loadout.CanSetHand(index, card, out _))
                        loadout.SetHand(index, card);
                }

                Assert.IsNotEmpty(loadout.Abilities, $"abilities for {hero}");
                foreach (var location in locations)
                    Assert.IsTrue(loadout.CanStartExpedition(location, out string reason), $"{hero} in {location}: {reason}");

                for (var i = 0; i < loadout.Hand.Count; i++)
                    loadout.SetHand(i, null);
            }
        }

        private void Completed(IFlowRequest request)
        {
            var probe = Probe.Watch(m_Flow.Request(request));
            Assert.IsTrue(probe.IsCompleted, $"{request} is completed");
        }
    }
}
