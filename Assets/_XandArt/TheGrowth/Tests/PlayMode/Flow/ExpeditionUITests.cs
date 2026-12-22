using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.UI.Expeditions;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Интерфейс экспедиции в настоящих сценах: ходы, пропуск хода кнопкой, экран итогов (и после загрузки), возврат в хаб
    public sealed class ExpeditionUITests : ExpeditionSceneFixture
    {
        private ExpeditionSystem Expedition => Flow.Session.Get<ExpeditionSystem>();

        [UnityTest]
        public IEnumerator SkipTurn_ThenDefeat_ReturnsToHub()
        {
            yield return EnterExpedition();
            var window = Object.FindFirstObjectByType<ExpeditionView>();
            yield return WaitUntil(() => window.SkipButton.interactable);
            Assert.AreEqual("25", window.Turns.text);

            window.SkipButton.onClick.Invoke();
            yield return WaitUntil(() => window.Turns.text == "24" && window.SkipButton.interactable);

            yield return Lose();

            var result = Object.FindFirstObjectByType<ExpeditionResultView>();
            Assert.AreEqual("Поражение", result.Title.text);
            result.ContinueButton.onClick.Invoke();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });

            Assert.IsNull(FindOpen<ExpeditionResultView>());
            Assert.IsNull(FindOpen<ExpeditionView>());
        }

        [UnityTest]
        public IEnumerator SaveWithOpenResult_Load_ShowsItAgain_ThenHub()
        {
            yield return EnterExpedition();
            yield return Lose();
            var request = SaveGameRequest.Manual();
            yield return Flow.Request(request).ToCoroutine();
            Assert.IsNotNull(request.Saved);

            Flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            Flow.Request(new LoadGameRequest(request.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Expedition, IsTransitioning: false });
            yield return WaitUntil(() => FindOpen<ExpeditionResultView>() != null);

            var result = FindOpen<ExpeditionResultView>();
            Assert.AreEqual("Поражение", result.Title.text);
            Assert.IsNull(FindOpen<ExpeditionView>());
            result.ContinueButton.onClick.Invoke();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });

            Assert.IsNull(Expedition.PendingEnd);
            Assert.IsNull(FindOpen<ExpeditionResultView>());
        }

        // Ходов нет: следующий ход героя - поражение
        private IEnumerator Lose()
        {
            Expedition.SetTurnsLeft(0);
            var hero = Slots.Expedition.Hero;
            Expedition.Play(hero, Expedition.GetAllowedMoves(hero).First()).Forget();
            yield return WaitUntil(() => !Expedition.IsActive);
            yield return null;
        }

        // Закрытое окно - выключенный объект в пуле или скрывается
        private static T FindOpen<T>() where T : Component
        {
            var view = Object.FindFirstObjectByType<T>();
            return view != null && view.GetComponent<CanvasGroup>().blocksRaycasts ? view : null;
        }
    }
}
