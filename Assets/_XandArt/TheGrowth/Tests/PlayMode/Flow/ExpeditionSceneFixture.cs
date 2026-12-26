using System;
using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Игра до главного меню и вход в сцену экспедиции с первым пресетом локации (<see cref="EnterExpedition"/>); в конце -
    /// выход в меню и выгрузка.
    /// </summary>
    public abstract class ExpeditionSceneFixture
    {
        private const string MainScene = "Main";
        private const string LocationName = "TestLocation";
        private const float Timeout = 30f;
        protected const float DealTimeScale = 20f;

        private readonly TestSavesFolder m_Saves = new TestSavesFolder();

        protected GameFlow Flow { get; private set; }
        protected IContentRegistry Content { get; private set; }

        protected SlotSystem Slots => Flow.Session.Get<SlotSystem>();
        protected SlotPresenter Presenter => Flow.Location.Get<SlotPresenter>();

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            m_Saves.Create();
            yield return SceneManager.LoadSceneAsync(MainScene, LoadSceneMode.Additive);

            var starter = Object.FindObjectsByType<GameStarter>(FindObjectsSortMode.None).Single();
            yield return WaitUntil(() => starter.Flow is { State: FlowState.MainMenu, IsTransitioning: false });

            Flow = starter.Flow;
            Content = starter.Global.Get<IContentRegistry>();
        }

        [UnityTearDown]
        public IEnumerator UnloadGame()
        {
            Time.timeScale = 1f;
            if (Flow != null)
            {
                Flow.Request(new ExitToMenuRequest()).Forget();
                yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            }

            Flow = null;
            Content = null;
            yield return SceneManager.UnloadSceneAsync(MainScene);

            m_Saves.Delete();
        }

        // Сцена загружена, раздача только начинается
        protected IEnumerator BeginExpedition()
        {
            Flow.Request(new NewGameRequest(LocationName)).Forget();
            yield return WaitUntil(() => Flow.State == FlowState.Expedition);
        }

        protected IEnumerator EnterExpedition()
        {
            // Раздача идет с анимациями, перевороты вокруг героя - и после перехода
            Time.timeScale = DealTimeScale;
            yield return BeginExpedition();
            yield return WaitUntil(() => !Flow.IsTransitioning && Flow.Session.Get<ExpeditionSystem>().CanAct);

            Time.timeScale = 1f;
        }

        protected static IEnumerator WaitUntil(Func<bool> condition)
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
