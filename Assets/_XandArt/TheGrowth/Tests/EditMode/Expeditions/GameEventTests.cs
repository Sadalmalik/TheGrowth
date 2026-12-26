using System.Collections.Generic;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Saves;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Locations;
using TheGrowth.Tests.EditMode.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Expeditions
{
    /// <summary>
    /// Игровые события экспедиции в <c>Game.script</c> (<see cref="GameEventSystem"/>) без сцены: <c>OnExpeditionStarted</c> после
    /// раскладки, <c>OnTurnSkipped</c> внутри пропуска хода до хода монстров (счётчик ходов - скриптом), <c>OnExpeditionEnded</c>
    /// с <c>expedition won</c> - только после подтверждения итогов (<see cref="ExpeditionSystem.ConfirmEnd"/>), один раз, в том
    /// числе после загрузки; старт и пропуск - в той же активности исполнителя, что действие (исполнитель становится
    /// простаивающим один раз, в конце); пропуск хода в <c>Game.script</c> контента (последний ход - поражение). Поле 3 * 3 с
    /// шагом 1,5 * 2, герой - Lucia контента (25 ходов).
    /// </summary>
    public sealed class GameEventTests
    {
        private const string TraceScript =
            "OnExpeditionStarted:\n" +
            "    trace slot [slot of [hero]]\n" +
            "    trace [hero] started\n" +
            "\n" +
            "OnExpeditionEnded:\n" +
            "    if [expedition won]\n" +
            "        trace [hero] won\n" +
            "    else\n" +
            "        trace [hero] lost\n" +
            "\n" +
            "OnTurnSkipped:\n" +
            "    trace [hero] skipped\n" +
            "    add -1 to turns left\n";

        private CardTestKit m_Kit;
        private EntityModel m_Lucia;
        private CardSession m_Cards;
        private AutosaveCounter m_Autosaves;
        private readonly List<string> m_Idle = new List<string>();

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            m_Idle.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            m_Cards?.Dispose();
            m_Cards = null;
            m_Kit.Dispose();
        }

        private ExpeditionSystem Expedition => m_Cards.Expedition;

        private List<string> Trace => m_Cards.Trace.Entries;

        // Файл событий Game и колода локации, затем сессия; простои исполнителя - в m_Idle (с журналом на тот момент)
        private void Open(string gameScript, params DeckEntry[] entries)
        {
            m_Kit.Script(GameEvents.ScriptId, gameScript);
            m_Kit.Deck(entries.Length > 0 ? entries : new[] { new DeckEntry(m_Kit.Herb, 1, true) });
            m_Autosaves = m_Kit.Global.Container.Add(new AutosaveCounter());
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(CardTestKit.DefaultSeed, false));
            m_Cards.Runner.BecameIdle += () => m_Idle.Add(string.Join(" | ", Trace));
        }

        private Entity Start(EntityModel model = null)
        {
            var hero = m_Cards.Slots.Create(model ?? m_Lucia, m_Cards.Slots.Inventory);
            CardSession.Complete(Expedition.Start(m_Kit.Location, hero));
            return hero;
        }

        // Действие завершилось синхронно (анимаций нет) и принято
        private static void Accepted(UniTask<bool> task)
        {
            var awaiter = task.GetAwaiter();
            Assert.IsTrue(awaiter.IsCompleted, "the action is not completed synchronously");
            Assert.IsTrue(awaiter.GetResult(), "the action is accepted");
        }

        private void ClearJournals()
        {
            m_Cards.Trace.Clear();
            m_Idle.Clear();
        }

        [Test]
        public void Started_AfterDeal_OneActivity()
        {
            // Герой без скрипта: раскрытие вокруг (OnFlipped карт) не попадает в журнал
            var plain = m_Kit.HeroModel("Plain", m_Kit.HeroCharacter);
            Open(TraceScript, new DeckEntry(m_Kit.Alpha));

            Start(plain);

            Assert.That(
                Trace,
                Is.EqualTo(new[] { "Alpha: OnPlacedFirstTime", "slot: a1", "Plain: started" }),
                "after OnPlacedFirstTime, the hero is on the field");
            Assert.That(
                m_Idle,
                Is.EqualTo(new[] { "Alpha: OnPlacedFirstTime | slot: a1 | Plain: started" }),
                "no idle moment between the deal and the event");
        }

        [Test]
        public void TurnSkipped_InsideSkip_BeforeMonsters_ScriptSpendsTurn()
        {
            Open(TraceScript);
            Start();
            m_Cards.Place(m_Kit.Alpha, "b2");
            ClearJournals();
            Assert.AreEqual(25, Expedition.TurnsLeft);

            Accepted(Expedition.SkipTurn());

            Assert.That(Trace, Is.EqualTo(new[] { "Lucia: skipped", "Alpha: OnStep" }));
            Assert.AreEqual(24, Expedition.TurnsLeft, "add -1 to turns left in OnTurnSkipped");
            Assert.AreEqual(2, Expedition.TurnNumber);
            Assert.That(m_Idle, Is.EqualTo(new[] { "Lucia: skipped | Alpha: OnStep" }), "one activity");
        }

        [Test]
        public void TurnSkipped_EndExpedition_Accepted_MonstersSkipped()
        {
            Open("OnTurnSkipped:\n    end expedition with defeat\n");
            Start();
            m_Cards.Place(m_Kit.Alpha, "b2");
            ClearJournals();

            Accepted(Expedition.SkipTurn());

            Assert.IsFalse(Expedition.IsActive);
            Assert.IsEmpty(Trace, "the rest of the turn is skipped");
        }

        [Test]
        public void TurnSkipped_ContentScript_SpendsTurn_LastTurn_Defeat_MonstersSkipped()
        {
            Open(
                CardTestKit.ReadContentSection("Scripts/Game.script", GameEvents.OnTurnSkipped) +
                CardTestKit.ReadContentSection("Scripts/Game.script", GameEvents.OnExpeditionEnded));
            Start();
            var results = new List<ExpeditionResult>();
            Expedition.Ended += ended => results.Add(ended.Result);
            m_Cards.Place(m_Kit.Alpha, "b2");
            Expedition.SetTurnsLeft(2);
            ClearJournals();

            Accepted(Expedition.SkipTurn());

            Assert.AreEqual(1, Expedition.TurnsLeft);
            Assert.That(Trace, Is.EqualTo(new[] { "Alpha: OnStep" }));
            Assert.IsTrue(Expedition.IsActive);
            ClearJournals();

            Accepted(Expedition.SkipTurn());

            Assert.IsFalse(Expedition.IsActive);
            Assert.That(results, Is.EqualTo(new[] { ExpeditionResult.Defeat }));
            Assert.IsEmpty(Trace, "no OnStep after the last turn");
            Assert.AreEqual(0, m_Autosaves.Count, "OnExpeditionEnded waits for the player");

            CardSession.Complete(Expedition.ConfirmEnd());

            Assert.AreEqual(1, m_Autosaves.Count, "OnExpeditionEnded: autosave");
        }

        [Test]
        public void Ended_Victory_EventAfterConfirm_Once_ExpeditionWon()
        {
            Open(TraceScript);
            var hero = Start();
            Expedition.Ended += ended => Trace.Add($"ended: {ended.Result}");
            m_Cards.Place(m_Kit.Exit, "a2");
            ClearJournals();

            Accepted(Expedition.Play(hero, m_Cards.Cell("a2")));

            Assert.That(Trace, Is.EqualTo(new[] { "ended: Victory" }), "no event until the player confirms");
            Assert.That(m_Idle, Is.EqualTo(new[] { "ended: Victory" }), "the action is over: a save point");
            Assert.AreSame(m_Cards.Slots.Inventory, m_Cards.Slots.GetSlot(hero));

            CardSession.Complete(Expedition.ConfirmEnd());

            Assert.That(Trace, Is.EqualTo(new[] { "ended: Victory", "none: won" }));
            Assert.IsNull(Expedition.PendingEnd);

            CardSession.Complete(Expedition.ConfirmEnd());

            Assert.AreEqual(2, Trace.Count, "the repeated confirmation does nothing");
        }

        [Test]
        public void Ended_Defeat_ExpeditionWonFalse()
        {
            Open(TraceScript);
            var hero = Start();
            m_Cards.Place(m_Kit.Herb, "a2");
            Expedition.SetTurnsLeft(0);
            ClearJournals();

            Accepted(Expedition.Play(hero, m_Cards.Cell("a2")));

            Assert.IsFalse(Expedition.IsActive);
            CardSession.Complete(Expedition.ConfirmEnd());
            Assert.That(Trace, Is.EqualTo(new[] { "none: lost" }));
        }

        [Test]
        public void ConfirmEnd_NoResult_NothingHappens()
        {
            Open(TraceScript);
            CardSession.Complete(Expedition.ConfirmEnd());
            Start();
            ClearJournals();

            CardSession.Complete(Expedition.ConfirmEnd());

            Assert.IsEmpty(Trace);
            Assert.IsTrue(Expedition.IsActive);
        }

        [Test]
        public void Ended_SavedBeforeConfirm_EventAfterLoad()
        {
            Open(TraceScript);
            m_Cards.Session.Get<LocationSystem>().Enter(m_Kit.Location);
            var hero = Start();
            m_Cards.Place(m_Kit.Exit, "a2");
            Accepted(Expedition.Play(hero, m_Cards.Cell("a2")));

            using var loaded = new CardSession(m_Kit, m_Kit.Reload(m_Cards.Session));
            Assert.IsEmpty(loaded.Trace.Entries, "loading does not invoke the event");
            CardSession.Complete(loaded.Expedition.ConfirmEnd());
            CardSession.Complete(loaded.Expedition.ConfirmEnd());

            Assert.That(loaded.Trace.Entries, Is.EqualTo(new[] { "none: won" }));
        }

        [Test]
        public void ExpeditionWon_OutsideOfEvent_FalseWithWarning()
        {
            Open(TraceScript);
            Start();
            ClearJournals();
            var file = m_Cards.Parse("if [expedition won]", "    trace [hero] yes", "else", "    trace [hero] no");

            LogAssert.Expect(
                LogType.Warning,
                new Regex("expedition won: used outside OnExpeditionEnded, false is used"));
            CardSession.Complete(m_Cards.Runner.Run(file, "Start"));

            Assert.That(Trace, Is.EqualTo(new[] { "Lucia: no" }));
        }

        [Test]
        public void NoGameScriptSection_NothingHappens()
        {
            Open("OnHubEntered:\n    trace [hero] hub\n");
            Start();
            ClearJournals();

            Accepted(Expedition.SkipTurn());

            Assert.IsEmpty(Trace);
            Assert.AreEqual(25, Expedition.TurnsLeft, "without OnTurnSkipped the skip does not spend a turn");
        }

        private sealed class AutosaveCounter : SharedObject, IAutosaveRequests
        {
            public int Count { get; private set; }

            public void RequestAutosave()
            {
                Count++;
            }
        }
    }
}
