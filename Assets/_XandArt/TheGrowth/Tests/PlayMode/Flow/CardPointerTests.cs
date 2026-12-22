using System;
using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Карты под мышью в настоящей сцене экспедиции: наведение, перетаскивание способности на поле, возврат правой кнопкой.
    /// Мышь - виртуальное устройство.
    /// </summary>
    public sealed class CardPointerTests
    {
        private const string MainScene = "Main";
        private const string LocationName = "TestLocation";
        private const float Timeout = 30f;

        private readonly TestSavesFolder m_Saves = new TestSavesFolder();
        private InputSettings.BackgroundBehavior m_Background;
        private InputSettings.EditorInputBehaviorInPlayMode m_EditorBehavior;
        private Mouse m_Mouse;
        private InputDevice[] m_Disabled;
        private GameFlow m_Flow;

        private SlotSystem Slots => m_Flow.Session.Get<SlotSystem>();
        private SlotPresenter Presenter => m_Flow.Location.Get<SlotPresenter>();
        private CardInteraction Interaction => m_Flow.Location.Get<CardInteraction>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Saves.Create();

            // Окно теста может быть без фокуса
            var settings = InputSystem.settings;
            m_Background = settings.backgroundBehavior;
            m_EditorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            // Настоящая мышь не должна вмешиваться
            m_Disabled = InputSystem.devices.Where(device => device is Pointer && device.enabled).ToArray();
            foreach (var device in m_Disabled)
                InputSystem.DisableDevice(device);

            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");

            yield return SceneManager.LoadSceneAsync(MainScene, LoadSceneMode.Additive);
            var starter = Object.FindObjectsByType<GameStarter>(FindObjectsSortMode.None).Single();
            yield return WaitUntil(() => starter.Flow is { State: FlowState.MainMenu, IsTransitioning: false });

            m_Flow = starter.Flow;
            m_Flow.Request(new NewGameRequest(LocationName)).Forget();
            yield return WaitUntil(() => m_Flow is { State: FlowState.Expedition, IsTransitioning: false });
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_Flow != null)
            {
                m_Flow.Request(new ExitToMenuRequest()).Forget();
                yield return WaitUntil(() => m_Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            }

            yield return SceneManager.UnloadSceneAsync(MainScene);
            InputSystem.RemoveDevice(m_Mouse);
            foreach (var device in m_Disabled)
                InputSystem.EnableDevice(device);

            InputSystem.settings.backgroundBehavior = m_Background;
            InputSystem.settings.editorInputBehaviorInPlayMode = m_EditorBehavior;
            m_Saves.Delete();
        }

        [UnityTest]
        public IEnumerator DragAbility_ToAllowedSlot_Plays()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var charges = GetCharges(card);
            yield return Point(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Hovered);

            yield return Press(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Held);

            var target = GetScreenPoint(GetNearestTarget(card));
            yield return Press(target);
            yield return Point(target);

            Assert.IsNull(Interaction.Held);
            yield return WaitUntil(() => m_Flow.Session.Get<ExpeditionSystem>().CanAct);
            Assert.AreEqual(charges - 1, GetCharges(card), "the ability is used");
        }

        // Между обновлениями физики рука уезжает вместе с камерой
        [UnityTest]
        public IEnumerator CameraMoved_CardUnderPointerFound()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var fixedDeltaTime = Time.fixedDeltaTime;
            Time.fixedDeltaTime = 10f;
            try
            {
                yield return Point(new Vector2(Screen.width, Screen.height) * 0.5f);
                Object.FindFirstObjectByType<LocationCamera>().transform.position += Vector3.right * 2f;
                yield return Point(GetScreenPoint(card));

                Assert.AreSame(card, Interaction.Hovered);
            }
            finally
            {
                Time.fixedDeltaTime = fixedDeltaTime;
            }
        }

        [UnityTest]
        public IEnumerator RightButton_ReturnsCard()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var charges = GetCharges(card);
            var target = GetScreenPoint(GetNearestTarget(card));
            yield return Press(GetScreenPoint(card));
            yield return Press(target);

            yield return Send(new MouseState { position = target }
                .WithButton(MouseButton.Left)
                .WithButton(MouseButton.Right));
            Assert.IsNull(Interaction.Held);
            yield return Point(target);

            Assert.AreSame(Slots.Expedition.Hand, Slots.GetSlot(card));
            Assert.AreEqual(charges, GetCharges(card));
        }

        [UnityTest]
        public IEnumerator OtherDeviceMoves_CardStaysHeld()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            yield return Press(GetScreenPoint(card));

            var other = InputSystem.AddDevice<Mouse>("Other Mouse");
            var target = GetScreenPoint(GetNearestTarget(card));
            InputSystem.QueueStateEvent(other, new MouseState { position = target });
            yield return null;
            yield return null;
            var held = Interaction.Held;
            InputSystem.RemoveDevice(other);

            Assert.AreSame(card, held);
        }

        private int GetCharges(Entity card)
        {
            Assert.IsTrue(m_Flow.Session.Get<VariableCatalog>().TryGet("charges", out VariableDeclaration charges));
            return card.Variables.Get<int>(charges);
        }

        private SlotView GetNearestTarget(Entity card)
        {
            var center = Object.FindFirstObjectByType<LocationCamera>().transform.position;
            return m_Flow.Session.Get<ExpeditionSystem>()
                .GetAllowedMoves(card)
                .Select(slot => Presenter.FindSlot(slot.Id))
                .OrderBy(view => Vector3.Distance(view.transform.position, center))
                .First();
        }

        private Vector2 GetScreenPoint(Entity card)
        {
            return GetScreenPoint(Presenter.FindCard(card));
        }

        private static Vector2 GetScreenPoint(Component target)
        {
            var camera = Object.FindFirstObjectByType<LocationCamera>().Camera;
            return camera.WorldToScreenPoint(target.transform.position);
        }

        private IEnumerator Point(Vector2 position)
        {
            return Send(new MouseState { position = position });
        }

        private IEnumerator Press(Vector2 position)
        {
            return Send(new MouseState { position = position }.WithButton(MouseButton.Left));
        }

        // Событие обрабатывается в начале следующего кадра
        private IEnumerator Send(MouseState state)
        {
            InputSystem.QueueStateEvent(m_Mouse, state);
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition)
        {
            var end = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, end, "timeout");
                yield return null;
            }
        }
    }
}
