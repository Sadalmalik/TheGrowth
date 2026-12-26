using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Saves;
using TheGrowth.Model;
using TheGrowth.Model.Entities;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.SceneObjects;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.SceneObjects
{
    /// <summary>
    /// Объекты сцены без сцены: создание в новой игре и по сейву, в котором их не было, сохранение места и анимации покоя,
    /// команды и выражения, игровые события в скриптах объектов.
    /// </summary>
    public sealed class SceneObjectTests
    {
        private const string EventName = GameEvents.OnHubEntered;

        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private EntityModel m_Stella;
        private EntityModel m_Adam;

        private List<string> Trace => m_Cards.Trace.Entries;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            m_Cards?.Dispose();
            m_Cards = null;
            m_Kit.Dispose();
        }

        // В реестре контента Adam перед Stella
        private void Open(string stellaScript = null, string adamScript = null)
        {
            m_Adam = m_Kit.SceneObjectModel("Adam", adamScript);
            m_Stella = m_Kit.SceneObjectModel("Stella", stellaScript);
            m_Cards = new CardSession(m_Kit);
        }

        private void Replace(Session session)
        {
            m_Cards.Dispose();
            m_Cards = new CardSession(m_Kit, session);
        }

        private Entity Find(EntityModel model)
        {
            return m_Cards.Session.Get<SceneObjectSystem>().Find(model);
        }

        private SceneObject State(EntityModel model)
        {
            return Find(model).GetRequired<SceneObject>();
        }

        private void InvokeEvent()
        {
            CardSession.Complete(m_Cards.Session.Get<GameEventSystem>().Invoke(EventName));
        }

        [Test]
        public void NewGame_OneEntityPerConfig()
        {
            Open();

            var objects = m_Cards.Session.Get<SceneObjectSystem>().Objects;

            Assert.That(objects.Select(entity => entity.Model), Is.EqualTo(new[] { m_Adam, m_Stella }));
            Assert.That(
                m_Cards.Entities.Entities.Where(entity => entity.Kind == EntityKind.SceneObject),
                Is.EquivalentTo(objects));
            Assert.IsNull(Find(m_Kit.Plain), "a card config");
        }

        [Test]
        public void Reload_SameEntity_PlaceAndIdle()
        {
            Open();
            int id = Find(m_Stella).InstanceId;
            m_Cards.Run(null, "place [object Stella] in \"Garage\"", "spine set \"Idle_2\" in [object Stella]");

            Replace(m_Kit.Reload(m_Cards.Session));

            Assert.AreEqual(id, Find(m_Stella).InstanceId);
            Assert.AreEqual("Garage", State(m_Stella).Place);
            Assert.AreEqual("Idle_2", State(m_Stella).Idle);
            Assert.IsNull(State(m_Adam).Place);
            Assert.IsNull(State(m_Adam).Idle);
            Assert.AreEqual(2, m_Cards.Entities.Entities.Count(entity => entity.Kind == EntityKind.SceneObject));
        }

        // Adam появился в контенте после сохранения: создан позже Stella, но в порядке событий остается перед ней
        [Test]
        public void OldSave_WithoutObject_Created()
        {
            Open();
            int stellaId = Find(m_Stella).InstanceId;
            var save = new SaveGame();
            foreach (var section in m_Cards.Session.Capture().Sections)
            {
                if (section.Key != EntityRegistry.Key)
                {
                    save.AddSection(section);
                    continue;
                }

                var entities = section.Data.ToObject<EntitiesSave>();
                entities.Entities.RemoveAll(entity => entity.Model == "Adam");
                save.AddSection(SaveSection.FromObject(section.Key, section.Version, entities));
            }

            Replace(m_Kit.Load(save));

            Assert.AreEqual(stellaId, Find(m_Stella).InstanceId);
            Assert.IsNotNull(Find(m_Adam));
            Assert.That(
                m_Cards.Session.Get<SceneObjectSystem>().Objects.Select(entity => entity.Model),
                Is.EqualTo(new[] { m_Adam, m_Stella }),
                "the order of the content registry");
        }

        [Test]
        public void Destroy_ScriptError_ObjectStays()
        {
            Open();

            LogAssert.Expect(LogType.Error, new Regex("scene objects exist during the whole game"));
            m_Cards.Run(null, "destroy [object Stella]");

            Assert.IsNotNull(Find(m_Stella));
            Assert.IsTrue(m_Cards.Entities.Contains(Find(m_Stella)));
        }

        [Test]
        public void Place_EmptyNameResets()
        {
            Open();

            m_Cards.Run(null, "place [object Stella] in \"Garage\"");
            Assert.AreEqual("Garage", State(m_Stella).Place);

            m_Cards.Run(null, "place [object Stella] in \"\"");
            Assert.IsNull(State(m_Stella).Place);
        }

        [Test]
        public void Place_NotSceneObject_Warning()
        {
            Open();
            var card = m_Cards.Place(m_Kit.Plain, "b2");

            LogAssert.Expect(LogType.Warning, new Regex("is not a scene object"));
            m_Cards.Run(card, "place [active card] in \"Garage\"");
            m_Cards.Run(null, "place [active object] in \"Garage\"");

            Assert.AreSame(m_Cards.Cell("b2"), m_Cards.Slots.GetSlot(card));
        }

        // Сцена не загружена: модель неизвестна, предупреждения нет, ждать нечего
        [Test]
        public void Spine_WithoutScene()
        {
            Open();

            m_Cards.Run(null, "spine play \"Wave\" in [object Stella]", "spine set \"Sad\" in [object Stella]");

            Assert.AreEqual("Sad", State(m_Stella).Idle);
        }

        [Test]
        public void ActiveObject_OutsideObjectScript_Empty()
        {
            Open();
            var card = m_Cards.Place(m_Kit.Plain, "b2");

            Assert.That(m_Cards.RunTrace(card, "trace [active object] x"), Is.EqualTo(new[] { "none: x" }));
        }

        [Test]
        public void Event_GameScriptThenObjects_OneActivity()
        {
            m_Kit.Script(GameEvents.ScriptId, $"{EventName}:\n    trace [active object] game\n");
            Open(
                $"{EventName}:\n    call Greet\n\nGreet:\n    trace [active object] hello\n",
                $"{EventName}:\n    trace [active object] hello\n");
            var idle = new List<string>();
            m_Cards.Runner.BecameIdle += () => idle.Add(m_Cards.Trace.ToString());

            InvokeEvent();

            Assert.That(Trace, Is.EqualTo(new[] { "none: game", "Adam: hello", "Stella: hello" }));
            Assert.That(
                idle,
                Is.EqualTo(new[] { "none: game | Adam: hello | Stella: hello" }),
                "no save point between the scripts");
        }

        // Отдельный запуск секции, а не действие кода: в диалоге по клику можно будет сохраниться
        [Test]
        public void Hook_OwnRun_OnlyThisObject()
        {
            const string script = "OnClicked:\n    trace [active object] click\n";
            Open(script, script);
            var objects = m_Cards.Session.Get<SceneObjectSystem>();
            var stella = Find(m_Stella);
            Assert.IsTrue(objects.HasHook(stella, SceneObjectHooks.OnClicked));
            Assert.IsFalse(objects.HasHook(stella, EventName));

            CardSession.Complete(objects.InvokeHook(stella, SceneObjectHooks.OnClicked));
            CardSession.Complete(objects.InvokeHook(stella, EventName));

            Assert.That(Trace, Is.EqualTo(new[] { "Stella: click" }));
            Assert.AreEqual("Stella.OnClicked", m_Cards.Trace.Executions.Single().Name);
        }

        [Test]
        public void Event_ErrorInOneObject_OthersRun()
        {
            Open(
                $"{EventName}:\n    trace [active object] hello\n",
                $"{EventName}:\n    destroy [active object]\n    trace [active object] skipped\n");

            LogAssert.Expect(LogType.Error, new Regex("Can't destroy"));
            InvokeEvent();

            Assert.That(Trace, Is.EqualTo(new[] { "Stella: hello" }));
        }

        [Test]
        public void Event_NoSections_NoActivity()
        {
            Open("Helper:\n    trace [active object] hello\n");
            int idleCount = 0;
            m_Cards.Runner.BecameIdle += () => idleCount++;

            InvokeEvent();

            Assert.IsEmpty(Trace);
            Assert.AreEqual(0, idleCount);
        }
    }
}
