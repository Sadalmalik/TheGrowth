using NUnit.Framework;
using TheGrowth.Core.Saves;
using TheGrowth.Model;
using TheGrowth.Model.Locations;
using TheGrowth.UI.Flow;
using TheGrowth.UI.Observers;

namespace TheGrowth.Tests.EditMode.UI
{
    // Интерфейс хаба: есть, только пока игра в хабе; кнопка меню открывает ту же паузу, что Esc
    public sealed class HubUIObserverTests
    {
        private UITestKit m_Kit;
        private Session m_Session;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new UITestKit(withContent: true);
            m_Kit.Flow.StateProperty.Value = UIFlowState.Loading;
            m_Session = CreateSession();
        }

        [TearDown]
        public void TearDown()
        {
            m_Session.Dispose();
            m_Kit.Dispose();
        }

        private Session CreateSession()
        {
            return Session.Create(m_Kit.Global, new SaveGame(), session =>
            {
                session.Container.Add(new SessionUIObserver());
                session.Container.Add(new HubUIObserver());
            });
        }

        [TestCase(UIFlowState.MainMenu)]
        [TestCase(UIFlowState.Loading)]
        [TestCase(UIFlowState.Expedition)]
        public void Window_OnlyInHub(UIFlowState other)
        {
            Assert.IsNull(m_Kit.Root.Hub.Value, "nothing while the session is loading");

            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;
            var hub = m_Kit.Root.Hub.Value;
            Assert.IsNotNull(hub);
            Assert.IsFalse(m_Kit.Input.IsBlocked, "the scene under the window is available");

            m_Kit.Flow.StateProperty.Value = other;
            Assert.IsNull(m_Kit.Root.Hub.Value);
            Assert.IsTrue(hub.IsDisposed);
        }

        // Как GameFlow: новая сессия - после уничтожения старой
        [Test]
        public void LoadedInHub_WindowOpensAgain()
        {
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;
            var hub = m_Kit.Root.Hub.Value;

            m_Kit.Flow.StateProperty.Value = UIFlowState.Loading;
            m_Session.Dispose();
            m_Session = CreateSession();
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;

            Assert.IsNotNull(m_Kit.Root.Hub.Value);
            Assert.AreNotSame(hub, m_Kit.Root.Hub.Value);
        }

        [Test]
        public void SessionDisposed_WindowClosed()
        {
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;

            m_Session.Dispose();

            Assert.IsNull(m_Kit.Root.Hub.Value);
        }

        [Test]
        public void OpenMenu_OpensPause()
        {
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;

            m_Kit.Root.Hub.Value.OpenMenu();

            Assert.IsNotNull(m_Kit.Root.Pause.Value);
            Assert.IsTrue(m_Kit.Flow.IsPaused);
            Assert.IsNotNull(m_Kit.Root.Hub.Value, "the window stays under the pause");
        }

        // Развернутый инвентарь: Esc и B - ему, Start и кнопка меню - паузе
        [Test]
        public void SceneCancels_PauseStaysClosed_UntilStart()
        {
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;
            var scene = new TestScene();
            m_Session.Get<SceneCancel>().Attach(scene);

            m_Kit.UI.HandleInput(cancel: true, pause: true);
            m_Kit.UI.HandleInput(cancel: true, pause: false);
            Assert.AreEqual(2, scene.CancelCount);
            Assert.IsNull(m_Kit.Root.Pause.Value);

            m_Kit.UI.HandleInput(cancel: false, pause: true);
            Assert.IsNotNull(m_Kit.Root.Pause.Value);
            Assert.AreEqual(2, scene.CancelCount);

            m_Kit.UI.HandleInput(cancel: true, pause: true);
            Assert.IsNull(m_Kit.Root.Pause.Value, "the pause is above the scene");
            Assert.AreEqual(2, scene.CancelCount);
        }

        [Test]
        public void Escape_WithHubWindow_OpensPause()
        {
            m_Kit.Flow.StateProperty.Value = UIFlowState.Hub;

            m_Kit.UI.HandleInput(cancel: true, pause: true);

            Assert.IsNotNull(m_Kit.Root.Pause.Value);
            Assert.IsNotNull(m_Kit.Root.Hub.Value);
        }

        // Всегда есть что отменить
        private sealed class TestScene : ISceneCancel
        {
            public int CancelCount { get; private set; }

            public bool TryCancel()
            {
                CancelCount++;
                return true;
            }
        }
    }
}
