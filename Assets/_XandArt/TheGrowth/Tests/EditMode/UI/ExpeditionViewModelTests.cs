using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using TheGrowth.Model.Expeditions;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.UI.Expeditions;

namespace TheGrowth.Tests.EditMode.UI
{
    // Интерфейс поля: ходы следуют за моделью, пропуск хода доступен, только пока игрок может действовать
    public sealed class ExpeditionViewModelTests
    {
        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private FrameProvider m_DefaultFrames;
        private FakeFrameProvider m_Frames;
        private ExpeditionViewModel m_ViewModel;

        [SetUp]
        public void SetUp()
        {
            m_DefaultFrames = ObservableSystem.DefaultFrameProvider;
            m_Frames = new FakeFrameProvider();
            ObservableSystem.DefaultFrameProvider = m_Frames;

            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Kit.Deck();
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            var hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);
            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, hero));
            m_ViewModel = new ExpeditionViewModel(m_Cards.Expedition);
        }

        [TearDown]
        public void TearDown()
        {
            m_ViewModel.Dispose();
            m_Cards.Dispose();
            m_Kit.Dispose();
            ObservableSystem.DefaultFrameProvider = m_DefaultFrames;
        }

        [Test]
        public void TurnsLeft_FollowsModel()
        {
            m_Cards.Expedition.SetTurnsLeft(5);
            m_Frames.Advance();

            Assert.AreEqual(5, m_ViewModel.TurnsLeft.CurrentValue);
        }

        [Test]
        public void SkipTurn_OnlyWhenPlayerCanAct()
        {
            var turn = m_Cards.Expedition.TurnNumber;
            m_Cards.Runner.RunCode("script", context => m_Cards.Gate.Wait(context)).Forget();
            m_Frames.Advance();
            Assert.IsFalse(m_ViewModel.CanSkipTurn.CurrentValue);

            m_ViewModel.SkipTurn();
            Assert.AreEqual(turn, m_Cards.Expedition.TurnNumber);

            m_Cards.Gate.Open();
            m_Frames.Advance();
            Assert.IsTrue(m_ViewModel.CanSkipTurn.CurrentValue);

            m_ViewModel.SkipTurn();
            Assert.AreEqual(turn + 1, m_Cards.Expedition.TurnNumber);
        }
    }
}
