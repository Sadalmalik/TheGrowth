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
    // Интерфейс экспедиции в настоящих сценах: ходы, пропуск хода кнопкой, экран итогов и возврат в хаб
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

            // Ходов нет: следующий ход героя или карты - поражение
            Expedition.SetTurnsLeft(0);
            var card = Slots.Expedition.Hand.Entities.FirstOrDefault(entity => entity.Model.Id == "Teleport")
                ?? Slots.Expedition.Hero;
            Expedition.Play(card, Expedition.GetAllowedMoves(card).First()).Forget();
            yield return WaitUntil(() => !Expedition.IsActive);
            yield return null;

            var result = Object.FindFirstObjectByType<ExpeditionResultView>();
            Assert.AreEqual("Поражение", result.Title.text);
            result.ContinueButton.onClick.Invoke();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });

            Assert.IsNull(FindOpen<ExpeditionResultView>());
            Assert.IsNull(FindOpen<ExpeditionView>());
        }

        // Закрытое окно - выключенный объект в пуле или скрывается
        private static T FindOpen<T>() where T : Component
        {
            var view = Object.FindFirstObjectByType<T>();
            return view != null && view.GetComponent<CanvasGroup>().blocksRaycasts ? view : null;
        }
    }
}
