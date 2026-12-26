using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Анимация модели монстра в <c>background</c>: игра её не ждёт. Модель и длина анимации могут быть любыми, поэтому то,
    /// что анимация ещё идёт, проверяется в кадре её начала. Ошибка в логе роняет тест сама.
    /// </summary>
    public sealed class BackgroundShowTests : ExpeditionSceneFixture
    {
        private ExpeditionSystem Expedition => Flow.Session.Get<ExpeditionSystem>();
        private CardSystem Cards => Flow.Session.Get<CardSystem>();
        private ScriptRunner Runner => Flow.Session.Scripts;

        [UnityTest]
        public IEnumerator CardMovedReplayedDestroyed_PlayerActsMeanwhile()
        {
            yield return EnterExpedition();
            var hero = Slots.Expedition.Hero;
            var monster = PlaceMonster();
            var first = PlayInBackground(monster);
            Assert.IsTrue(Expedition.CanAct);

            var target = Expedition.GetAllowedMoves(hero).First();
            var play = Expedition.Play(hero, target).Preserve();
            Assert.AreSame(target, Slots.GetSlot(hero));
            Assert.IsFalse(first.IsFinished, "the hero goes during the animation");
            PlayInBackground(monster);
            Assert.IsTrue(first.IsFinished, "interrupted by the second one");
            yield return WaitUntil(() => play.Status == UniTaskStatus.Succeeded && Expedition.CanAct);

            var cell = Slots.Expedition.Field.Cells.Last(slot => slot.IsEmpty || slot.Entities[0].Model.Id == "Empty");
            var moved = PlayInBackground(monster);
            var move = Cards.MoveWithoutHooks(monster, cell).Preserve();
            Assert.IsFalse(moved.IsFinished, "a move does not stop the animation");
            yield return WaitUntil(() => move.Status == UniTaskStatus.Succeeded);

            var destroyed = PlayInBackground(monster);
            yield return Cards.Destroy(monster).ToCoroutine();
            yield return WaitUntil(() => destroyed.IsFinished);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_DuringAnimation()
        {
            yield return EnterExpedition();
            var monster = PlaceMonster();
            var slotId = Slots.GetSlot(monster).Id;
            PlayInBackground(monster);
            Assert.IsTrue(Flow.CanSave, "the save does not wait for the animation");

            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            Assert.IsNotNull(save.Saved);

            var session = Flow.Session;
            var run = PlayInBackground(monster);
            yield return Flow.Request(new LoadGameRequest(save.Saved.SlotId)).ToCoroutine();

            Assert.AreNotSame(session, Flow.Session);
            Assert.IsTrue(run.IsFinished);
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.IsTrue(Expedition.CanAct);
            var cell = Slots.Expedition.Field.Cells.Single(slot => slot.Id == slotId);
            Assert.AreEqual(monster.InstanceId, cell.Entities.Last().InstanceId);
        }

        // Последняя клетка без монстра - далеко от героя; заряды есть, монстр никуда не идет
        private Entity PlaceMonster()
        {
            var cell = Slots.Expedition.Field.Cells.Last(
                slot => !slot.HasTag("Exit") && slot.Entities.All(card => !card.Model.HasTag("Monster")));
            var monster = Slots.Create(Content.Get<EntityModel>("Monster"), cell);
            monster.GetRequired<CardBrain>().SetFaceUp(true);
            return monster;
        }

        // Как background в хуке карты: запуск принадлежит локации
        private ScriptExecution PlayInBackground(Entity card)
        {
            var spine = Presenter.FindCard(card).Spine;
            var show = new PlaySpineAnimation { Animation = spine.InitialIdle, Target = new ActiveCardEvaluator() };
            var context = Runner.RootContext.With(new ActiveCard(card));

            ScriptExecution execution = null;
            Runner.RunCode(
                "test",
                own =>
                {
                    execution = own.Runner.StartBackground(new Command[] { show }, own);
                    return UniTask.CompletedTask;
                },
                context,
                Flow.Session.Get<LocationSystem>().Scope).Forget();

            Assert.IsFalse(execution.IsFinished);
            return execution;
        }
    }
}
