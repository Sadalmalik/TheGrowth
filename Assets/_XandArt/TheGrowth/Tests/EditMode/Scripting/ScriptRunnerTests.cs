using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Scripting
{
    public sealed class ScriptRunnerTests : ScriptTestBase
    {
#region Sequence and control flow

        [Test]
        public void Run_ExecutesCommandsInOrder_AndWaitsForEach()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", Mark("a"), Wait("w", gate), Mark("b")));

            var probe = RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "w" }));
            Assert.IsFalse(probe.IsCompleted);
            Assert.AreEqual(1, Runner.ActiveCount);
            Assert.IsFalse(Runner.IsIdle);

            gate.Open();

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "w", "w:done", "b" }));
            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.IsTrue(Runner.IsIdle);
        }

        [TestCase(true, "yes")]
        [TestCase(false, "no")]
        public void Branch_EntersBlockByCondition(bool value, string expected)
        {
            var file = AddFile("test", Section(
                "Start",
                If(value, Block(Mark("yes")), Block(Mark("no"))),
                Mark("after")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { expected, "after" }));
        }

        [Test]
        public void Branch_WithoutElse_Continues()
        {
            var file = AddFile("test", Section("Start", If(false, Block(Mark("x"))), Mark("after")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void Goto_FromNestedBlock_JumpsWithoutReturn()
        {
            var file = AddFile(
                "test",
                Section("Start", Mark("a"), If(true, Block(Jump("End"), Mark("x"))), Mark("y")),
                Section("End", Mark("b")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void Goto_ToOtherFile()
        {
            AddFile("other", Section("Target", Mark("other")));
            var file = AddFile("test", Section("Start", Jump("other.Target"), Mark("x")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "other" }));
        }

        [Test]
        public void CallReturn_ContinuesAfterCall()
        {
            var file = AddFile(
                "test",
                Section("Start", Mark("a"), CallTo("Sub"), Mark("c")),
                Section("Sub", Mark("b"), Ret(), Mark("x")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "b", "c" }));
        }

        [Test]
        public void NestedCall_ReturnsThroughEachLevel()
        {
            AddFile("other", Section("B", Mark("b"), If(true, Block(Ret(), Mark("x"))), Mark("y")));
            var file = AddFile(
                "test",
                Section("Start", CallTo("A"), Mark("end")),
                Section("A", Mark("a1"), CallTo("other.B"), Mark("a2")));

            RunFile(file);

            // A завершается без return - неявный возврат
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a1", "b", "a2", "end" }));
        }

        [Test]
        public void Goto_InsideCall_ReturnsToCallerAfterTarget()
        {
            var file = AddFile(
                "test",
                Section("Start", CallTo("Sub"), Mark("end")),
                Section("Sub", Jump("Tail"), Mark("x")),
                Section("Tail", Mark("t")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "t", "end" }));
        }

        [Test]
        public void Return_OutsideCall_EndsExecution()
        {
            var file = AddFile("test", Section("Start", Mark("a"), If(true, Block(Ret())), Mark("x")));

            var probe = RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a" }));
            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void RunSection_NestedReaction_ResolvesTargetsInItsFile()
        {
            var card = AddFile(
                "card",
                Section("OnPlaced", Jump("Tail"), Mark("x")),
                Section("Tail", Mark("card")));
            var file = AddFile(
                "test",
                Section("Start", new ReactCommand { File = card, Section = "OnPlaced" }, Mark("after")));

            RunFile(file);

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "card", "after" }));
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void Run_MissingSection_Throws()
        {
            var file = AddFile("test", Section("Start"));

            Assert.Throws<ArgumentException>(() => Runner.Run(file, "Missing", Context));
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void ControlCommand_ExecuteDirectly_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new Return().Execute(Context));
        }

        [Test]
        public void DebugLog_WritesMessage()
        {
            var file = AddFile("test", Section("Start", new DebugLog { Message = "hello from script" }));

            LogAssert.Expect(LogType.Log, "hello from script");
            RunFile(file);
        }

#endregion


#region Parallel and background

        [Test]
        public void Parallel_WaitsForAllChildren()
        {
            var first = new Gate();
            var second = new Gate();
            var file = AddFile(
                "test",
                Section("Start", InParallel(Wait("p1", first), Wait("p2", second)), Mark("after")));

            var probe = RunFile(file);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "p1", "p2" }));

            second.Open();
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "p1", "p2", "p2:done" }));
            Assert.IsFalse(probe.IsCompleted);

            first.Open();
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "p1", "p2", "p2:done", "p1:done", "after" }));
            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void Background_DoesNotBlockParent_AndKeepsRunnerBusy()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", InBackground(Wait("bg", gate), Mark("bg-end")), Mark("main")));

            var probe = RunFile(file);

            Assert.IsTrue(probe.IsCompleted);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "bg", "main" }));
            Assert.AreEqual(1, Runner.ActiveCount);
            Assert.IsFalse(Runner.IsIdle);

            gate.Open();

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "bg", "main", "bg:done", "bg-end" }));
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.IsTrue(Runner.IsIdle);
        }

        [Test]
        public void Background_SurvivesParentAbort()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", InBackground(Wait("bg", gate)), Throw("parent failed", 2)));

            LogAssert.Expect(LogType.Error, new Regex("parent failed"));
            var probe = RunFile(file);

            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(1, Runner.ActiveCount);

            gate.Open();

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "bg", "bg:done" }));
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void Background_CancelledWithScope()
        {
            var gate = new Gate();
            using var scope = new CancellationTokenSource();
            var file = AddFile("test", Section("Start", InBackground(Wait("bg", gate)), Mark("main")));

            RunFile(file, token: scope.Token);
            Assert.AreEqual(1, Runner.ActiveCount);

            scope.Cancel();

            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "bg", "main" }));
        }

        [Test]
        public void Background_OnlyShow_RunnerIsIdle_BecameIdleOnce()
        {
            var gate = new Gate();
            var idle = 0;
            Runner.BecameIdle += () => idle++;
            var file = AddFile("test", Section("Start", InBackground(Show("a", gate), Show("b", gate)), Mark("main")));

            RunFile(file);

            Assert.AreEqual(1, Runner.ActiveCount);
            Assert.IsTrue(Runner.ActiveExecutions[0].IsPresentation);
            Assert.IsFalse(Runner.HasGameplayRuns);
            Assert.IsTrue(Runner.IsIdle);
            Assert.AreEqual(1, idle, "the script itself");

            gate.Open();
            gate.Open();

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "main", "a:done", "b", "b:done" }));
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.AreEqual(1, idle, "the runner was idle already");
        }

        [Test]
        public void Background_OnlyShow_EndsDuringOtherRun_BecameIdleAfterThatRun()
        {
            var show = new Gate();
            var gate = new Gate();
            var idle = 0;
            Runner.BecameIdle += () => idle++;
            var file = AddFile("test", Section("Start", InBackground(Show("bg", show)), Wait("main", gate)));

            RunFile(file);
            Assert.IsTrue(Runner.HasGameplayRuns);
            Assert.IsFalse(Runner.IsIdle);

            show.Open();
            Assert.AreEqual(1, Runner.ActiveCount);
            Assert.AreEqual(0, idle);

            gate.Open();
            Assert.AreEqual(1, idle);
        }

        // Команды, вложенные в другие, исполнитель не разбирает
        [Test]
        public void Background_ShowWithOtherCommands_KeepsRunnerBusy()
        {
            var gate = new Gate();
            var others = new Command[]
            {
                Mark("other"),
                InBackground(Show("nested", gate)),
                InParallel(Show("nested", gate)),
                If(true, Block(Show("nested", gate))),
            };
            foreach (var other in others)
            {
                var name = other.GetType().Name;
                RunFile(AddFile("test", Section("Start", InBackground(Show("bg", gate), other))));

                Assert.IsTrue(Runner.HasGameplayRuns, name);
                Assert.IsFalse(Runner.IsIdle, name);

                gate.Open();
                gate.Open();
                Assert.AreEqual(0, Runner.ActiveCount, name);
            }
        }

        [Test]
        public void Background_OnlyShow_CancelledWithScope()
        {
            using var scope = new CancellationTokenSource();
            var file = AddFile("test", Section("Start", InBackground(Show("bg", new Gate()))));
            RunFile(file, token: scope.Token);
            Assert.AreEqual(1, Runner.ActiveCount);

            scope.Cancel();

            Assert.AreEqual(0, Runner.ActiveCount);
        }

#endregion


#region Waiting for player and cancellation

        private const float WaitTimeout = 10f;

        [Test]
        public void WaitForPlayer_MakesRunnerIdle()
        {
            var dialog = new Gate();
            var animation = new Gate();
            var file = AddFile(
                "test",
                Section("Start", Wait("line", dialog, forPlayer: true), Mark("after")),
                Section("Busy", Wait("anim", animation)));

            var probe = RunFile(file);

            Assert.AreEqual(1, Runner.ActiveCount);
            Assert.IsTrue(Runner.ActiveExecutions[0].IsWaitingForPlayer);
            Assert.IsTrue(Runner.IsIdle);
            Assert.IsTrue(Runner.HasGameplayRuns, "a dialog is not a show");

            RunFile(file, "Busy");
            Assert.IsFalse(Runner.IsIdle);

            animation.Open();
            Assert.IsTrue(Runner.IsIdle);

            dialog.Open();
            Assert.IsTrue(probe.IsCompleted);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "line", "anim", "anim:done", "line:done", "after" }));
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void Cancellation_AbortsSilently()
        {
            var gate = new Gate();
            using var scope = new CancellationTokenSource();
            var file = AddFile("test", Section("Start", Wait("w", gate), Mark("after")));

            var probe = RunFile(file, token: scope.Token);
            scope.Cancel();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
            Assert.AreEqual(0, Runner.ActiveCount);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Wait_ContinuesAfterDuration()
        {
            var file = AddFile("test", Section("Start", Pause(0.05f), Mark("after")));
            var start = Time.realtimeSinceStartupAsDouble;

            var probe = RunFile(file);
            Assert.IsFalse(probe.IsCompleted);
            Assert.IsFalse(Runner.IsIdle);

            while (!probe.IsCompleted && Time.realtimeSinceStartupAsDouble - start < WaitTimeout)
                yield return null;

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "after" }));
            // Пауза 0.05 с допуском на точность таймера
            Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble - start, 0.04);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Wait_ZeroOrLess_DoesNotWait(float duration)
        {
            var file = AddFile("test", Section("Start", Pause(duration), Mark("after")));

            Assert.IsTrue(RunFile(file).IsCompleted);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "after" }));
        }

        // Без игрового цикла: запуск завершается внутри Cancel
        [Test]
        public void Wait_CancelledAtOnce()
        {
            using var scope = new CancellationTokenSource();
            var file = AddFile("test", Section("Start", Pause(60f), Mark("after")));

            var probe = RunFile(file, token: scope.Token);
            Assert.IsFalse(probe.IsCompleted);
            scope.Cancel();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.IsEmpty(Trace.Entries);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void ExecutionCancel_AbortsSilently()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", Wait("w", gate), Mark("after")));

            var probe = RunFile(file);
            var execution = Runner.ActiveExecutions[0];
            execution.Cancel();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsTrue(execution.IsFinished);
            Assert.IsNull(execution.Error);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ScopeCancel_CancelsExecutions_WithoutExplicitToken()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", Wait("w", gate), Mark("after")));

            var probe = RunFile(file);
            var execution = Runner.ActiveExecutions[0];
            Scope.Cancel();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsTrue(execution.IsFinished);
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
        }

        [Test]
        public void RunnerDispose_CancelsExecutions()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", Wait("w", gate), Mark("after")));

            var probe = RunFile(file);
            Runner.Dispose();

            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
        }

        private static Wait Pause(float duration)
        {
            return new Wait { Duration = new Constant<float>(duration) };
        }

#endregion


#region Errors and loop guard

        [Test]
        public void Exception_AbortsExecution_AndLogsLocation()
        {
            var file = AddFile("test", Section("Start", Mark("a"), Throw("boom", 7), Mark("x")));

            LogAssert.Expect(LogType.Error, new Regex(@"test:7: boom"));
            var probe = RunFile(file);

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a" }));
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void Exception_WithoutLocation_DescribesFrame()
        {
            var file = AddFile("test", Section("Start", Mark("a"), Throw("boom")));

            LogAssert.Expect(LogType.Error, new Regex(@"ThrowCommand' at test\.Start\[1\]: boom"));
            RunFile(file);
        }

        [Test]
        public void Exception_InNestedRun_AbortsWholeExecution()
        {
            var gate = new Gate();
            var file = AddFile(
                "test",
                Section("Start", InParallel(Wait("w", gate), Throw("nested", 5)), Mark("after")));

            LogAssert.Expect(LogType.Error, new Regex(@"test:5: nested"));
            var probe = RunFile(file);

            Assert.IsTrue(probe.IsCompleted);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
            Assert.AreEqual(0, Runner.ActiveCount);

            gate.Open();
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "w" }));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void MissingGotoTarget_AbortsWithLocation()
        {
            var file = AddFile("test", Section("Start", At(Jump("Missing"), 3), Mark("x")));

            LogAssert.Expect(LogType.Error, new Regex(@"'goto' at test:3: Section 'Missing' not found"));
            RunFile(file);

            Assert.IsEmpty(Trace.Entries);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void LoopGuard_AbortsInfiniteGoto()
        {
            Runner.StepLimit = 100;
            var file = AddFile("test", Section("Start", Mark("a"), At(Jump("Start"), 2)));

            LogAssert.Expect(LogType.Error, new Regex(@"more than 100 commands without waiting for player"));
            var probe = RunFile(file);

            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(50, Trace.Entries.Count);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void LoopGuard_DefaultLimit()
        {
            var file = AddFile("test", Section("Start", Mark("a"), Jump("Start")));

            LogAssert.Expect(LogType.Error, new Regex($"more than {ScriptRunner.DefaultStepLimit} commands"));
            RunFile(file);

            Assert.AreEqual(ScriptRunner.DefaultStepLimit / 2, Trace.Entries.Count);
        }

        [Test]
        public void LoopGuard_ResetsOnWaitForPlayer()
        {
            Runner.StepLimit = 5;
            var gate = new Gate();
            var counter = new Counter();
            var file = AddFile("test", Section(
                "Start",
                new IncrementCommand(),
                Wait("w", gate, forPlayer: true),
                If(new CounterBelowCondition { Limit = 20 }, Block(Jump("Start")))));

            var probe = Probe.Watch(Runner.Run(file, "Start", Context.With(counter)));
            for (var i = 0; i < 20; i++)
                gate.Open();

            Assert.IsTrue(probe.IsCompleted);
            Assert.AreEqual(20, counter.Value);
            LogAssert.NoUnexpectedReceived();
        }

#endregion


#region Code runs

        [Test]
        public void RunCode_ActiveUntilBodyEnds_RunsInsideDoNotBecomeIdle()
        {
            var gate = new Gate();
            var file = AddFile("test", Section("Start", Mark("a")));
            var idle = 0;
            Runner.BecameIdle += () => idle++;
            ScriptExecution own = null;

            var probe = Probe.Watch(Runner.RunCode("code", async context =>
            {
                own = context.Execution;
                await Runner.Run(file, "Start", Context);
                await gate.Wait(context.Cancellation);
                await Runner.Run(file, "Start", Context);
            }, Context));

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a" }));
            Assert.AreEqual("code", own.Name);
            Assert.That(Runner.ActiveExecutions, Is.EqualTo(new[] { own }));
            Assert.IsFalse(Runner.IsIdle);
            Assert.AreEqual(0, idle, "a run inside the code is not a save point");

            gate.Open();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "a" }));
            Assert.AreEqual(1, idle);
            Assert.IsTrue(own.IsFinished);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

        [Test]
        public void RunCode_BodyThrows_ExceptionGoesToCaller()
        {
            var probe = Probe.Watch(Runner.RunCode("code", _ => throw new InvalidOperationException("boom")));

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsInstanceOf<InvalidOperationException>(probe.Exception);
            Assert.AreEqual(0, Runner.ActiveCount);
            Assert.IsTrue(Runner.IsIdle);
        }

        [Test]
        public void RunCode_Cancelled_OperationCanceledGoesToCaller()
        {
            var gate = new Gate();
            using var source = new CancellationTokenSource();
            var probe = Probe.Watch(
                Runner.RunCode("code", context => gate.Wait(context.Cancellation), Context, source.Token));

            source.Cancel();

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsInstanceOf<OperationCanceledException>(probe.Exception);
            Assert.AreEqual(0, Runner.ActiveCount);
        }

#endregion
    }
}
