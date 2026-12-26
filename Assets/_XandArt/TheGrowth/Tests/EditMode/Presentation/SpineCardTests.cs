using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Cards;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Presentation.Cards;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Анимации модели Spine карты в локации: команды <c>spine play</c> и <c>spine set</c>, сохранение, наведение, осмотр,
    /// повторное использование вьюхи, скрытие с рубашки, проверка префаба. Идёт экспедиция, герой на a1 может
    /// пойти на a2, карта с моделью на c3.
    /// </summary>
    public sealed class SpineCardTests
    {
        private CardTestKit m_Kit;
        private SpineTestKit m_Spine;
        private EntityModel m_Model;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private Entity m_Hero;
        private Entity m_Card;
        private Camera m_Camera;

        private CardView View => m_Scene.Presenter.FindCard(m_Card);
        private string Current => SpineTestKit.Current(View);
        private CardInteraction Interaction => m_Scene.Scope.Get<CardInteraction>();

        [SetUp]
        public void SetUp()
        {
            SetUp(new SpineTestKit());
        }

        private void SetUp(SpineTestKit spine)
        {
            m_Spine = spine;
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            LocationTestScene.AddConfig(m_Kit);
            m_Model = m_Spine.Model(m_Kit, "Animated");
            m_Kit.Deck();
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            m_Hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);
            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, m_Hero));
            m_Cards.Place(m_Kit.Plain, "a2");
            m_Card = m_Cards.Place(m_Model, "c3");
            m_Scene = new LocationTestScene(m_Cards);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Camera != null)
                Object.DestroyImmediate(m_Camera.gameObject);

            m_Scene.Dispose();
            m_Cards.Dispose();
            m_Kit.Dispose();
            m_Spine.Dispose();
        }

        // Другая модель вместо созданной в SetUp
        private void Restart(SpineTestKit spine)
        {
            TearDown();
            SetUp(spine);
        }

        private Probe Run(params string[] lines)
        {
            var file = m_Cards.Parse(lines);
            var context = m_Cards.Runner.RootContext.With(new ActiveCard(m_Card));
            return Probe.Watch(m_Cards.Runner.Run(file, "Start", context));
        }

        private void Advance(float time)
        {
            SpineTestKit.Advance(View, time);
        }

        [Test]
        public void Dimmed_Model_BrightAfterRelease()
        {
            var view = View;
            var skeleton = SpineTestKit.Skeleton(view).Skeleton;

            view.SetDimmed(true);
            Assert.Less(skeleton.GetColor().r, 1f);
            Assert.AreEqual(1f, skeleton.GetColor().a);

            m_Cards.Entities.Destroy(m_Card);
            Assert.AreEqual(1f, skeleton.GetColor().r);
        }

#region Play

        [Test]
        public void Play_ScriptWaitsForEnd_ThenIdle()
        {
            Assert.AreEqual("Idle*", Current);

            var run = Run("spine play \"Action_1\" in [active card]");
            Assert.AreEqual("Action_1", Current);
            Advance(0.9f);
            Assert.IsFalse(run.IsCompleted);

            Advance(0.2f);

            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(run.Exception, run.Exception?.ToString());
            Assert.AreEqual("Idle*", Current);
        }

        // Прежняя доигрывает, пока смешивается с новой, - новую это не заканчивает
        [Test]
        public void Play_NewOne_InterruptsPrevious()
        {
            var first = Run("spine play \"Action_1\" in [active card]");
            Advance(0.95f);

            var second = Run("spine play \"Action_2\" in [active card]");
            Assert.IsTrue(first.IsCompleted);
            Assert.IsNull(first.Exception, first.Exception?.ToString());

            Advance(0.1f);
            Assert.IsFalse(second.IsCompleted);
            Assert.AreEqual("Action_2", Current);

            Advance(1f);
            Assert.IsTrue(second.IsCompleted);
        }

        // Остаток прерванного показа перебил бы новую анимацию
        [Test]
        public void PlayInBackground_NewShow_CancelsPrevious()
        {
            RunShow("Action_1", "Action_2");
            Advance(0.5f);

            RunShow("Idle_2", "Inspect");

            Assert.AreEqual("Idle_2", Current);
            Assert.AreEqual(1, m_Cards.Runner.ActiveCount, "the previous show is canceled");
            Advance(1.1f);
            Assert.AreEqual("Inspect", Current, "the new show goes on");
            Advance(1.1f);
            Assert.AreEqual("Idle*", Current);
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

        [Test]
        public void PlayInBackground_Inspected_ShowIsCancelled()
        {
            RunShow("Action_1", "Action_2");

            Assert.IsTrue(Inspect());

            Assert.AreEqual("Inspect", Current);
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

        [Test]
        public void Play_Interrupted_OtherScriptsContinue()
        {
            Run("spine play \"Action_1\" in [active card]", "trace [active card] script");
            Run("background", "    spine play \"Action_2\" in [active card]", "    trace [active card] background");
            Assert.AreEqual("Animated: script", m_Cards.Trace.ToString());

            RunShow("Action_1");

            Assert.AreEqual("Animated: script | Animated: background", m_Cards.Trace.ToString());
            Assert.AreEqual("Action_1", Current);
        }

        private void RunShow(params string[] animations)
        {
            var commands = animations.Select(animation => $"    spine play \"{animation}\" in [active card]");
            Run(commands.Prepend("background").ToArray());
        }

        // Скрипт продолжается вызовом следующей анимации прямо из завершения прежней
        [Test]
        public void Play_OneAfterAnother()
        {
            var run = Run("spine play \"Action_1\" in [active card]", "spine play \"Action_2\" in [active card]");
            Advance(1.1f);
            Assert.AreEqual("Action_2", Current);
            Assert.IsFalse(run.IsCompleted);

            Advance(1.1f);

            Assert.IsTrue(run.IsCompleted);
            Assert.AreEqual("Idle*", Current);
        }

        [Test]
        public void Play_CardIsNotShown_DoesNotWait()
        {
            m_Card = m_Cards.Place(m_Model, m_Cards.Slots.Inventory);
            Assert.IsNull(View);

            var run = Run("spine play \"Action_1\" in [active card]");

            Assert.IsTrue(run.IsCompleted);
        }

        [TestCase("spine play \"Nope\" in [active card]")]
        [TestCase("spine set \"Nope\" in [active card]")]
        [TestCase("spine set \"\" in [active card]")]
        public void NoAnimation_Warning_ScriptContinues(string command)
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Spine\] test.*Animated.*has no animation"));

            Assert.IsTrue(Run(command, "trace [active card] next").IsCompleted);

            Assert.AreEqual("Animated: next", m_Cards.Trace.ToString());
            Assert.AreEqual("Idle*", Current);
            Assert.IsNull(m_Card.Get<CardVisual>().Idle);
        }

        [Test]
        public void Play_CardWithoutModel_Warning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Hero.*has no animation 'Action_1'"));

            Assert.IsTrue(Run("spine play \"Action_1\" in [hero]").IsCompleted);
        }

        [Test]
        public void Play_CardDestroyed_WaitEnds()
        {
            var run = Run("spine play \"Action_1\" in [active card]");

            CardSession.Complete(m_Cards.Cards.Destroy(m_Card));

            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(run.Exception, run.Exception?.ToString());
        }

        [Test]
        public void Play_LocationClosed_ScriptIsCancelled()
        {
            var run = Run("spine play \"Action_1\" in [active card]", "trace [active card] next");

            m_Scene.Scope.Dispose();

            Assert.IsTrue(run.IsCompleted);
            Assert.IsEmpty(m_Cards.Trace.Entries);
        }

#endregion


#region Set

        [Test]
        public void Set_ChangesIdle_KeptInSave()
        {
            Assert.IsTrue(Run("spine set \"Idle_2\" in [active card]").IsCompleted);
            Assert.AreEqual("Idle_2*", Current);

            Reload();

            Assert.AreEqual("Idle_2", m_Card.Get<ISpineAnimated>().Idle);
            Assert.AreEqual("Idle_2*", Current);
        }

        private void Reload()
        {
            var id = m_Card.InstanceId;
            var loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));
            m_Scene.Dispose();
            m_Cards.Dispose();
            m_Cards = loaded;
            m_Card = m_Cards.Cell("c3").Entities.Single(card => card.InstanceId == id);
            m_Scene = new LocationTestScene(m_Cards);
        }

        [Test]
        public void NotChanged_NoStateInSave()
        {
            Assert.IsNull(((IComponentState)m_Card.Get<CardVisual>()).WriteState());
        }

        // Экспорт мог потерять анимацию временно: имя переживает и следующий сейв
        [Test]
        public void Saved_AnimationIsGone_InitialIdle_NameIsKept()
        {
            m_Card.Get<CardVisual>().SetIdle("Removed");
            for (var i = 0; i < 2; i++)
            {
                LogAssert.Expect(LogType.Warning, new Regex("the saved idle animation 'Removed' is not in the model"));

                Reload();

                Assert.AreEqual("Removed", m_Card.Get<CardVisual>().Idle);
                Assert.AreEqual("Idle*", Current);
            }
        }

        [Test]
        public void Set_CardIsNotShown_AppliedWhenShown()
        {
            m_Card = m_Cards.Place(m_Model, m_Cards.Slots.Inventory);

            Run("spine set \"Idle_2\" in [active card]");
            m_Cards.Slots.Move(m_Card, m_Cards.Cell("b3"));

            Assert.AreEqual("Idle_2*", Current);
        }

        [Test]
        public void Set_DuringPlay_AppliedAfter()
        {
            Run("spine play \"Action_1\" in [active card]");

            Run("spine set \"Idle_2\" in [active card]");
            Assert.AreEqual("Action_1", Current);

            Advance(1.1f);
            Assert.AreEqual("Idle_2*", Current);
        }

#endregion


#region Pointer

        // Взять карту нельзя: поднимаются только те, что можно взять
        [Test]
        public void Pointer_AnyOpenCard_Select()
        {
            Interaction.Point(m_Card);
            Assert.IsNull(Interaction.Hovered);
            Assert.AreEqual("Select*", Current);

            Interaction.Point(null);
            Assert.AreEqual("Idle*", Current);
        }

        [Test]
        public void Pointer_ClosedCard_NoSelect_UntilRevealed()
        {
            var brain = m_Card.Get<CardBrain>();
            brain.SetFaceUp(false);
            Interaction.Point(m_Card);
            Assert.AreEqual("Idle*", Current);

            brain.SetFaceUp(true);
            Interaction.Point(m_Card);
            Assert.AreEqual("Select*", Current);
        }

        [Test]
        public void Pointer_DuringPlay_SelectAfter()
        {
            Run("background", "    spine play \"Action_1\" in [active card]");
            Assert.AreEqual("Action_1", Current);

            View.SetFocused(true);
            Assert.AreEqual("Action_1", Current);

            Advance(1.1f);
            Assert.AreEqual("Select*", Current);
        }

        [Test]
        public void Pointer_OtherCardTaken_NoSelect()
        {
            Interaction.Point(m_Card);

            Assert.IsTrue(Interaction.TryTake(m_Hero));
            Assert.AreEqual("Idle*", Current);

            Interaction.Point(m_Card);
            Assert.AreEqual("Idle*", Current);
        }

        [Test]
        public void Tap_SelectedCard_UntilDeselected()
        {
            Interaction.Tap(m_Hero, new Ray(Vector3.up, Vector3.down));
            Assert.AreSame(m_Hero, Interaction.Focused);

            // Касание: наведение снимается каждый кадр
            Interaction.ClearHovered();
            Assert.AreSame(m_Hero, Interaction.Focused);

            Interaction.Point(null);
            Assert.IsNull(Interaction.Focused);
        }

        [Test]
        public void NoSelectAnimation_StaysIdle()
        {
            Restart(new SpineTestKit("Select", "Inspect"));

            Interaction.Point(m_Card);
            Assert.AreEqual("Idle*", Current);

            Interaction.Point(null);
            Assert.IsTrue(Inspect());
            Assert.AreEqual("Idle*", Current);
        }

#endregion


#region Inspection

        private bool Inspect()
        {
            if (m_Camera == null)
            {
                m_Camera = new GameObject("Camera").AddComponent<Camera>();
                m_Camera.transform.SetPositionAndRotation(new Vector3(0f, 10f, -2f), Quaternion.Euler(80f, 0f, 0f));
            }

            return m_Scene.Scope.Get<CardInspector>().TryOpen(m_Card, m_Camera);
        }

        [Test]
        public void Inspect_OncePerInspection()
        {
            var inspection = m_Cards.Session.Get<CardInspection>();
            for (var i = 0; i < 2; i++)
            {
                Assert.IsTrue(Inspect());
                Assert.AreEqual("Inspect", Current);

                Advance(1.1f);
                Assert.AreEqual("Idle*", Current);
                Advance(1.1f);
                Assert.AreEqual("Idle*", Current);

                inspection.Close();
            }
        }

        [Test]
        public void Inspect_ClosedInTheMiddle_Idle()
        {
            Inspect();
            Advance(0.5f);

            m_Cards.Session.Get<CardInspection>().Close();

            Assert.AreEqual("Idle*", Current);
        }

#endregion


#region View

        [Test]
        public void ReusedView_HasNothingFromPreviousCard()
        {
            var view = View;
            Run("spine set \"Idle_2\" in [active card]");
            var previous = m_Card.Get<CardVisual>();
            view.SetFocused(true);
            var play = Probe.Watch(view.PlaySpine("Action_1").AsUniTask());

            m_Cards.Slots.Move(m_Card, m_Cards.Slots.Inventory);
            Assert.IsNull(view.Entity);
            Assert.IsTrue(play.IsCompleted);

            m_Card = m_Cards.Place(m_Model, "b3");
            Assert.AreSame(view, View);
            Assert.AreEqual("Idle*", Current);

            previous.SetIdle(null);
            previous.SetIdle("Action_2");
            Assert.AreEqual("Idle*", Current, "the view doesn't listen to the previous card");
        }

        [Test]
        public void HiddenSlot_IsNotDrawn()
        {
            Advance(0f);
            Assert.IsNotNull(GetBody());

            var spine = new SpineTestKit();
            spine.HideSlot("body");
            Restart(spine);
            Advance(0f);

            Assert.IsNull(GetBody());
        }

        private Spine.Attachment GetBody()
        {
            return SpineTestKit.Skeleton(View).Skeleton.FindSlot("body").AppliedPose.Attachment;
        }

        // Модель больше карты: иначе закрытая карта закрывала бы ее собой
        [Test]
        public void Model_DrawnOnlyFromFace()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("no graphics device");

            Assert.Greater(RenderWhite(0f), 0.9f);
            Assert.Greater(RenderWhite(80f), 0f);
            Assert.AreEqual(0f, RenderWhite(100f));
            Assert.AreEqual(0f, RenderWhite(180f));
            Assert.Greater(RenderWhite(0f), 0.9f, "shown again in the same frame");
        }

        // Доля белых точек кадра у карты, повернутой вокруг длинной оси
        private float RenderWhite(float angle)
        {
            var view = View;
            var target = new RenderTexture(64, 64, 24);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            try
            {
                view.Flip.localRotation = Quaternion.Euler(0f, 0f, angle);
                view.Spine.GetComponent<Spine.Unity.SkeletonRenderer>().UpdateMesh();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.fieldOfView = 10f;
                camera.targetTexture = target;
                camera.transform.position = view.transform.position + Vector3.up * 10f;
                camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                camera.Render();
                return CountWhite(target);
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target);
            }
        }

        private static float CountWhite(RenderTexture target)
        {
            var image = new Texture2D(target.width, target.height);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            var pixels = image.GetPixels();
            Object.DestroyImmediate(image);
            return pixels.Count(pixel => pixel is { r: > 0.9f, g: > 0.9f, b: > 0.9f }) / (float)pixels.Length;
        }

#endregion


#region Checks

        [Test]
        public void Checks_ModelAndInitialIdle()
        {
            Assert.IsNull(GetError());

            m_Spine.SetIdle("Nope");
            Assert.AreEqual(
                "the view prefab 'SpineCard': the Spine model has no initial idle animation 'Nope'",
                GetError());

            var data = m_Spine.Prefab.Spine.GetComponent<Spine.Unity.SkeletonRenderer>().SkeletonDataAsset;
            m_Spine.RemoveModel();
            Assert.AreEqual("the view prefab 'SpineCard' has no Spine model", GetError());
            Object.DestroyImmediate(data);
        }

        [Test]
        public void Checks_AnimatorNotSetInView()
        {
            m_Spine.UnlinkAnimator();

            Assert.AreEqual(
                "the view prefab 'SpineCard' has a SpineAnimator that is not set in the view",
                GetError());
        }

        [Test]
        public void Checks_HiddenSlots()
        {
            m_Spine.HideSlot("body");
            Assert.IsNull(GetError());

            m_Spine.HideSlot("Nope");
            Assert.AreEqual("the view prefab 'SpineCard': the Spine model has no hidden slot 'Nope'", GetError());
        }

        private string GetError()
        {
            return CardVisualChecks.Check(m_Model)
                .Where(problem => !problem.IsWarning)
                .Select(problem => problem.Message)
                .SingleOrDefault();
        }

#endregion
    }
}
