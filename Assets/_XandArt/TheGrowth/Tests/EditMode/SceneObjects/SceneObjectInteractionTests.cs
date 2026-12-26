using System;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.SpineModels;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Presentation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.SceneObjects
{
    /// <summary>
    /// Наведение и клик по объектам сцены без устройств ввода: что попадает под луч, когда клики принимаются, анимация
    /// картинки под указателем.
    /// </summary>
    public sealed class SceneObjectInteractionTests
    {
        // Объекты стоят друг за другом в стороне от поля, луч идет вдоль +Z
        private static readonly Vector3 s_Place = new Vector3(50f, 0f, 0f);
        private static readonly Ray s_Ray = new Ray(s_Place + Vector3.back * 10f, Vector3.forward);

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private AnimationProfile m_Profile;
        private EntityModel m_Stella;
        private EntityModel m_Zoe;
        private EntityModel m_Mute;
        private Transform m_Root;

        private SceneObjectInteraction Interaction => m_Scene.Scope.Get<SceneObjectInteraction>();

        [SetUp]
        public void SetUp()
        {
            // Без длительности: в EditMode анимации не идут
            m_Profile = ScriptableObject.CreateInstance<AnimationProfile>();
            m_Profile.time = 0f;
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit);
            m_Stella = m_Kit.SceneObjectModel("Stella", "OnClicked:\n    trace [active object] click\n    wait for gate\n");
            m_Zoe = m_Kit.SceneObjectModel("Zoe", "OnClicked:\n    trace [active object] click\n");
            m_Mute = m_Kit.SceneObjectModel("Mute", "OnHubEntered:\n    trace [active object] hello\n");
            m_Cards = new CardSession(m_Kit);
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene?.Dispose();
            m_Scene = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
            Object.DestroyImmediate(m_Profile);
        }

#region Helpers

        private void Enter(Action fill)
        {
            m_Scene = new LocationTestScene(
                m_Cards,
                root =>
                {
                    m_Root = root;
                    fill();
                });
        }

        private SceneObjectView AddView(EntityModel model, float depth, string place = null)
        {
            var view = AddWall(depth).AddComponent<SceneObjectView>();
            view.Set(model, place, null);
            return view;
        }

        private GameObject AddWall(float depth)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(m_Root);
            wall.transform.position = s_Place + Vector3.forward * depth;
            return wall;
        }

        private Transform AddHover(SceneObjectView view)
        {
            var node = new GameObject("Node").transform;
            node.SetParent(view.transform, worldPositionStays: false);
            var picture = view.gameObject.AddComponent<PictureHover>();
            picture.Set(node, Vector3.up, new Vector3(0f, 30f, 0f), m_Profile, m_Profile);
            view.Set(picture);
            return node;
        }

        private PointerTarget Find(float maxDistance = 100f)
        {
            return new PointerRaycaster().Find(s_Ray, maxDistance);
        }

#endregion


#region Raycast

        [Test]
        public void Find_NearestObject_DecorationIsTransparent()
        {
            SceneObjectView near = null;
            Enter(() =>
            {
                AddWall(0f);
                AddView(m_Zoe, 6f);
                near = AddView(m_Stella, 3f);
            });

            Assert.AreSame(near, Find().Object);
            Assert.IsNull(Find(maxDistance: 5f).Object, "farther than the camera sees");
        }

        // Клика и наведения у объекта нет - он не отличается от декорации
        [Test]
        public void Find_ObjectWithoutHook_IsTransparent_WithHoverIsNot()
        {
            SceneObjectView mute = null;
            SceneObjectView behind = null;
            Enter(() =>
            {
                mute = AddView(m_Mute, 0f);
                behind = AddView(m_Zoe, 3f);
            });
            Assert.AreSame(behind, Find().Object);

            m_Scene.Dispose();
            Enter(() =>
            {
                mute = AddView(m_Mute, 0f);
                AddHover(mute);
                AddView(m_Zoe, 3f);
            });
            Assert.AreSame(mute, Find().Object);

            Interaction.Click(mute);
            Assert.IsEmpty(m_Cards.Trace.Entries, "no hook");
        }

        [Test]
        public void Find_ObjectInOtherPlace_Skipped()
        {
            SceneObjectView hall = null;
            Enter(() =>
            {
                AddView(m_Zoe, 0f, "Garage");
                hall = AddView(m_Zoe, 3f, "Hall");
            });

            m_Cards.Run(null, "place [object Zoe] in \"Hall\"");

            Assert.AreSame(hall, Find().Object);
        }

        [Test]
        public void Find_CardOverObject()
        {
            var card = m_Cards.Place(m_Kit.Plain, "b2");
            Enter(() => AddView(m_Zoe, 0f));
            var view = m_Scene.Presenter.FindCard(card);
            Assert.IsNotNull(Find().Object);

            // Лицом к лучу, ближе объекта
            view.transform.SetPositionAndRotation(s_Place + Vector3.back * 3f, Quaternion.Euler(-90f, 0f, 0f));

            Assert.AreSame(card, Find().Card);
            Assert.IsNull(Find().Object);
        }

        // Больше начального размера буфера попаданий
        [Test]
        public void Find_ManyDecorations_NearestIsNotLost()
        {
            SceneObjectView view = null;
            Enter(() =>
            {
                for (var i = 0; i < 40; i++)
                    AddWall(5f + i);

                view = AddView(m_Zoe, 0f);
                for (var i = 0; i < 40; i++)
                    AddWall(50f + i);
            });

            Assert.AreSame(view, Find(maxDistance: 1000f).Object);
        }

#endregion


#region Click

        [Test]
        public void Click_DuringScript_NotAccepted()
        {
            SceneObjectView stella = null;
            SceneObjectView zoe = null;
            Enter(() =>
            {
                stella = AddView(m_Stella, 0f);
                zoe = AddView(m_Zoe, 3f);
            });

            Interaction.Click(stella);
            Assert.IsFalse(Interaction.IsActive);
            Interaction.Click(stella);
            Interaction.Click(zoe);
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Stella: click" }));

            m_Cards.Gate.Open();
            Interaction.Click(zoe);
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Stella: click", "Zoe: click" }));
        }

        // Переход, осмотр карты и модальные окна блокируют ввод
        [Test]
        public void InputBlocked_NoClickAndHover()
        {
            SceneObjectView view = null;
            Transform node = null;
            Enter(() =>
            {
                view = AddView(m_Zoe, 0f);
                node = AddHover(view);
            });
            Interaction.Point(view);
            Assert.AreEqual(Vector3.up, node.localPosition);

            using (m_Scene.Scope.Get<InputService>().Block(this))
            {
                Interaction.Point(view);
                Interaction.Click(view);
                Assert.IsNull(Interaction.Hovered);
                Assert.AreEqual(Vector3.zero, node.localPosition);
                Assert.IsEmpty(m_Cards.Trace.Entries);
            }

            Interaction.Point(view);
            Assert.AreSame(view, Interaction.Hovered);
        }

        // Клик не уходит в объект за ним
        [Test]
        public void LockedObject_HoldsPointer_NoClickAndHover()
        {
            SceneObjectView view = null;
            Transform node = null;
            Enter(() =>
            {
                view = AddView(m_Zoe, 0f);
                node = AddHover(view);
                AddView(m_Stella, 3f);
            });
            Interaction.Point(view);

            view.IsLocked = true;
            Assert.AreSame(view, Find().Object);
            Interaction.Point(Find().Object);
            Interaction.Click(Find().Object);
            Assert.IsNull(Interaction.Hovered);
            Assert.AreEqual(Vector3.zero, node.localPosition);
            Assert.IsEmpty(m_Cards.Trace.Entries);

            view.IsLocked = false;
            Interaction.Click(view);
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Zoe: click" }));
        }

        [Test]
        public void Click_LocationClosed_ScriptIsCancelled()
        {
            SceneObjectView view = null;
            Enter(() => view = AddView(m_Stella, 0f));
            Interaction.Click(view);
            Assert.AreEqual(1, m_Cards.Runner.ActiveCount);

            m_Scene.Scope.Dispose();

            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

#endregion


#region Hover

        [Test]
        public void Hover_MovesNodeAndReturns()
        {
            var home = new Vector3(1f, 2f, 3f);
            SceneObjectView view = null;
            Transform node = null;
            Enter(() =>
            {
                view = AddView(m_Zoe, 0f);
                node = AddHover(view);
                node.localPosition = home;
            });

            Interaction.Point(view);
            Assert.AreEqual(home + Vector3.up, node.localPosition);
            Assert.AreEqual(30f, node.localEulerAngles.y, 0.01f);

            Interaction.Point(null);
            Assert.AreEqual(home, node.localPosition);
            Assert.AreEqual(0f, node.localEulerAngles.y, 0.01f);
        }

        // Видно две вьюхи одного объекта: под указателем - одна
        [Test]
        public void Hover_OnlyThisView()
        {
            Transform first = null;
            Transform second = null;
            SceneObjectView view = null;
            Enter(() =>
            {
                view = AddView(m_Zoe, 0f, "Garage");
                first = AddHover(view);
                second = AddHover(AddView(m_Zoe, 3f, "Hall"));
            });

            Interaction.Point(view);

            Assert.AreEqual(Vector3.up, first.localPosition);
            Assert.AreEqual(Vector3.zero, second.localPosition);
        }

        // Скрыли под указателем и снова показали: указатель все еще на ней
        [Test]
        public void Hover_ViewHidden_ResetAndHoveredAgain()
        {
            SceneObjectView view = null;
            Transform node = null;
            Enter(() =>
            {
                view = AddView(m_Zoe, 0f, "Garage");
                node = AddHover(view);
            });
            Interaction.Point(view);

            m_Cards.Run(null, "place [object Zoe] in \"Hall\"");
            Assert.AreEqual(Vector3.zero, node.localPosition);

            m_Cards.Run(null, "place [object Zoe] in \"Garage\"");
            Interaction.Point(view);
            Assert.AreEqual(Vector3.up, node.localPosition);
        }

        [Test]
        public void HoverOfSpine_SelectWhilePointed()
        {
            using var spine = new SpineTestKit();
            SceneObjectView view = null;
            Enter(() =>
            {
                view = AddView(m_Mute, 0f);
                view.Set(m_Mute, null, Object.Instantiate(spine.Prefab.Spine, view.transform));
            });
            var animator = view.GetComponentInChildren<SpineAnimator>();
            Assert.AreSame(view, Find().Object, "a model with Select reacts to the pointer");

            Interaction.Point(view);
            Assert.AreEqual("Select*", SpineTestKit.Current(animator));

            Interaction.Point(null);
            Assert.AreEqual("Idle*", SpineTestKit.Current(animator));
        }

#endregion
    }
}
