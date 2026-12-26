using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Настоящая сцена хаба с экраном старта экспедиции - области, на которой стоит <see cref="ExpeditionStartScreen"/>; мышь и
    /// геймпад. К картам новой игры добавлены все герои и способности контента, открыта локация <see cref="Place"/>.
    /// </summary>
    public abstract class ExpeditionStartFixture : ExpeditionSceneFixture
    {
        // Точка карты, не закрытая следующей в столбце, - часть половины высоты от центра
        private const float VisiblePart = 0.8f;

        private VirtualInput m_Input;

        protected Mouse Mouse { get; private set; }

        // Только в своих тестах
        protected Gamepad Gamepad { get; private set; }

        protected LocationAreas Areas => Flow.Location.Get<LocationAreas>();
        protected LocationSystem Locations => Flow.Session.Get<LocationSystem>();
        protected LoadoutSystem Loadout => Flow.Session.Get<LoadoutSystem>();
        protected SceneObjectInteraction Objects => Flow.Location.Get<SceneObjectInteraction>();
        protected SlotView Stack => Presenter.FindSlot(SlotIds.Inventory);
        protected SlotView Heroes => FindColumn(card => HeroRules.CanBeHero(card.Model, out _));
        protected SlotView Abilities => FindColumn(card => card.Model.FindSettings<AbilityCardSettings>() != null);

        protected string StartId => Find<ExpeditionStartScreen>().First().GetComponent<CameraArea>().Id;
        protected LocationPlace Place => Find<LocationPlace>().First();
        protected ExpeditionStartButton Button => Find<ExpeditionStartButton>().Single();
        protected IEnumerable<CardView> DeckCards => Find<LocationDeckView>().SelectMany(deck => deck.Cards);

        [UnitySetUp]
        public IEnumerator EnterHub()
        {
            m_Input = new VirtualInput();
            Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            InputSystem.QueueStateEvent(Mouse, new MouseState { position = new Vector2(Screen.width, Screen.height) * 0.5f });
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
            InputSystem.RemoveDevice(Mouse);
            if (Gamepad != null)
                InputSystem.RemoveDevice(Gamepad);

            Gamepad = null;
            m_Input.Dispose();
            yield break;
        }

        protected void AddGamepad()
        {
            Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
        }

#region Scene

        protected IEnumerable<T> Find<T>()
        {
            return Flow.Location.Get<LocationRoot>().Behaviours.OfType<T>();
        }

        private SlotView FindColumn(Func<Entity, bool> isInRole)
        {
            var cards = Slots.Inventory.Entities.Where(isInRole).ToList();
            return Find<LoadoutFilter>().Single(filter => cards.Any(filter.Accepts)).View;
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

#endregion


#region Input

        protected Vector2 GetScreenPoint(Entity card)
        {
            var height = FieldConfig.GetCardSize(Content).y * 0.5f * VisiblePart;
            var transform = Presenter.FindCard(card).transform;
            return GetScreenPoint(transform.TransformPoint(Vector3.forward * height));
        }

        protected Vector2 GetScreenPoint(Vector3 position)
        {
            return Areas.Camera.Camera.WorldToScreenPoint(position);
        }

        protected IEnumerator Point(Vector2 position)
        {
            return Send(Mouse, new MouseState { position = position });
        }

        protected IEnumerator Press(Vector2 position)
        {
            return Send(Mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
        }

        protected IEnumerator Click(Vector2 position)
        {
            yield return Press(position);
            yield return Point(position);
        }

        protected IEnumerator Step(Vector2 direction)
        {
            yield return Send(Gamepad, new GamepadState { leftStick = direction });
            yield return Send(Gamepad, new GamepadState());
        }

        protected IEnumerator PressButton(GamepadButton button)
        {
            yield return Send(Gamepad, new GamepadState(button));
            yield return Send(Gamepad, new GamepadState());
        }

        // Событие обрабатывается в начале следующего кадра
        protected static IEnumerator Send<TState>(InputDevice device, TState state) where TState : struct, IInputStateTypeInfo
        {
            InputSystem.QueueStateEvent(device, state);
            yield return null;
            yield return null;
        }

#endregion
    }
}
