using System.Collections;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.UI.Hub;
using TheGrowth.UI.Root;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Кнопка меню в настоящей сцене хаба: нажатие мышью (виртуальное устройство), окна поверх, экспедиция и загрузка
    public sealed class HubUITests : ExpeditionSceneFixture
    {
        private VirtualInput m_Input;
        private Mouse m_Mouse;
        private UIRootViewModel m_Root;
        private UIRootView m_View;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");

            var starter = Object.FindFirstObjectByType<GameStarter>();
            m_Root = starter.Global.Get<UIRootViewModel>();
            m_View = starter.UIRoot;

            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(m_Mouse);
            m_Input.Dispose();
        }

        [UnityTest]
        public IEnumerator Click_OpensPause_NothingUnderOtherWindows()
        {
            var view = (HubView)m_View.GetView(m_Root.Hub.Value);
            var position = (Vector2)view.MenuButton.targetGraphic.transform.position;
            Assert.IsNull(m_View.EventSystem.currentSelectedGameObject, "the window does not take the focus");

            yield return Click(position);
            var pause = m_Root.Pause.Value;
            Assert.IsNotNull(pause);

            yield return Click(position);
            Assert.AreSame(pause, m_Root.Pause.Value, "the button under the pause is not pressed");

            pause.OpenSave();
            var slots = m_Root.SaveLoad.Value;
            yield return Click(position);
            Assert.AreSame(slots, m_Root.SaveLoad.Value, "the button under the slots window is not pressed");

            slots.Close();
            pause.Resume();
            Assert.IsNull(m_View.EventSystem.currentSelectedGameObject);
            yield return Click(position);
            Assert.IsNotNull(m_Root.Pause.Value, "the button is available again");
        }

        [UnityTest]
        public IEnumerator Load_ClosesAndReopens_NoneInMenuAndExpedition()
        {
            var hub = m_Root.Hub.Value;
            var request = SaveGameRequest.Manual();
            yield return Flow.Request(request).ToCoroutine();

            Flow.Request(new LoadGameRequest(request.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow.State == FlowState.Loading);
            Assert.IsNull(m_Root.Hub.Value);

            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
            Assert.IsNotNull(m_Root.Hub.Value);
            Assert.AreNotSame(hub, m_Root.Hub.Value);

            Flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            Assert.IsNull(m_Root.Hub.Value);

            yield return BeginExpedition();
            Assert.IsNull(m_Root.Hub.Value);
        }

        private IEnumerator Click(Vector2 position)
        {
            yield return Send(new MouseState { position = position });
            yield return Send(new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return Send(new MouseState { position = position });
        }

        // Кадр на ввод и кадр на обработку
        private IEnumerator Send(MouseState state)
        {
            InputSystem.QueueStateEvent(m_Mouse, state);
            yield return null;
            yield return null;
        }
    }
}
