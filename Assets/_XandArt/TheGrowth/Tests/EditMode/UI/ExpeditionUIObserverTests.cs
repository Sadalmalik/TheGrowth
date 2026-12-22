using System.Linq;
using NUnit.Framework;
using R3;
using TheGrowth.Core.Saves;
using TheGrowth.Model;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Saves;
using TheGrowth.UI.Flow;
using TheGrowth.UI.Observers;
using TheGrowth.UI.Root;

namespace TheGrowth.Tests.EditMode.UI
{
    // Окна экспедиции (сессионный наблюдатель): поле, экран итогов после конца и после загрузки, одно "Продолжить"
    public sealed class ExpeditionUIObserverTests
    {
        private CardTestKit m_Kit;
        private FrameProvider m_DefaultFrames;
        private UIRootViewModel m_Root;
        private FakeUIFlow m_Flow;
        private Session m_Session;

        private ExpeditionSystem Expedition => m_Session.Get<ExpeditionSystem>();

        [SetUp]
        public void SetUp()
        {
            m_DefaultFrames = ObservableSystem.DefaultFrameProvider;
            ObservableSystem.DefaultFrameProvider = new FakeFrameProvider();

            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Kit.Deck(new DeckEntry(m_Kit.Herb, 1, keepInDeck: true));
            m_Kit.Script(GameEvents.ScriptId, "OnTurnSkipped:\n    end expedition with defeat\n");
            m_Root = m_Kit.Global.Container.Add(new UIRootViewModel());
            m_Flow = m_Kit.Global.Container.Add(new FakeUIFlow());
            m_Flow.StateProperty.Value = UIFlowState.Loading;
            m_Session = CreateSession(new SaveGame());
        }

        [TearDown]
        public void TearDown()
        {
            m_Session.Dispose();
            m_Kit.Dispose();
            ObservableSystem.DefaultFrameProvider = m_DefaultFrames;
        }

        private Session CreateSession(SaveGame save)
        {
            return Session.Create(m_Kit.Global, save, session => session.Container.Add(new ExpeditionUIObserver()));
        }

        private void Lose()
        {
            m_Session.Get<LocationSystem>().Enter(m_Kit.Location);
            m_Flow.StateProperty.Value = UIFlowState.Expedition;
            var slots = m_Session.Get<SlotSystem>();
            CardSession.Complete(Expedition.Start(m_Kit.Location, slots.Create(m_Kit.Hero, slots.Inventory)));
            Assert.IsNotNull(m_Root.Expedition.Value, "the field window");
            Assert.IsTrue(SaveTestKit.Sync(Expedition.SkipTurn()));
        }

        [Test]
        public void Ended_ResultReplacesField_ContinueLeavesOnce()
        {
            Lose();

            Assert.IsNull(m_Root.Expedition.Value);
            var result = m_Root.ExpeditionResult.Value;
            Assert.IsFalse(result.IsVictory);

            result.Continue();
            m_Flow.StateProperty.Value = UIFlowState.Loading;
            Assert.IsTrue(result.IsDisposed);
            result.Continue();

            Assert.AreEqual(1, m_Flow.Journal.Count(entry => entry == "leave"));
        }

        [Test]
        public void Loaded_ResultNotConfirmed_ShownAgain_ConfirmedIsNot()
        {
            Lose();
            Reload();

            Assert.IsNull(m_Root.ExpeditionResult.Value, "nothing is shown while loading");
            m_Flow.StateProperty.Value = UIFlowState.Expedition;
            Assert.IsFalse(m_Root.ExpeditionResult.Value.IsVictory);
            Assert.IsNull(m_Root.Expedition.Value);

            CardSession.Complete(Expedition.ConfirmEnd());
            Reload();
            m_Flow.StateProperty.Value = UIFlowState.Expedition;

            Assert.IsNull(m_Root.ExpeditionResult.Value);
        }

        // Загрузка сейва текущей сессии: как GameFlow, новая сессия - после уничтожения старой
        private void Reload()
        {
            var save = SaveTestKit.Unpack(SaveTestKit.Pack(m_Session.Capture()));
            m_Flow.StateProperty.Value = UIFlowState.Loading;
            m_Session.Dispose();
            m_Session = CreateSession(save);
        }
    }
}
