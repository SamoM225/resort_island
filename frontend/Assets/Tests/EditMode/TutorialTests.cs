using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using ResortIsland.Resort;
using ResortIsland.Save;
using ResortIsland.Tutorial;
using ResortIsland.UI;
using ResortIsland.Waves;
using UnityEngine;

namespace ResortIsland.Tests
{
    public class TutorialTests
    {
        private const string TwoSteps = @"{ ""steps"": [
            { ""id"": ""read_panel"", ""wave"": 1, ""state"": ""WaveActive"", ""delay_s"": 4, ""title"": ""Read"", ""body"": ""Panel"", ""button"": ""Got it"" },
            { ""id"": ""move_worker"", ""wave"": 2, ""until_wave"": 3, ""state"": ""WaveActive"", ""complete"": ""signal:worker_moved"", ""title"": ""Move"" }
        ] }";

        private GameStateMachine machine;
        private TutorialSaveData progress;
        private int saves;
        private TutorialRunner runner;
        private readonly List<TutorialStep> shown = new List<TutorialStep>();

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            progress = new TutorialSaveData();
            saves = 0;
            shown.Clear();
        }

        [TearDown]
        public void TearDown() => runner?.Dispose();

        private void Start(string json = TwoSteps)
        {
            runner = new TutorialRunner(TutorialScript.Parse(json), machine, progress, () => saves++);
            runner.Changed += step => shown.Add(step);
        }

        private void StartWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }

        private void FinishWave()
        {
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);
            machine.TryTransitionTo(GameState.AwaitingWave);
        }

        // ---- the file --------------------------------------------------------------------------

        [Test]
        public void TheShippedStepsAreValid()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", TutorialScript.ResourcePath + ".json"));
            TutorialScript script = TutorialScript.Parse(json);

            Assert.IsNotEmpty(script.Steps);
            Assert.AreEqual(GameState.AwaitingWave, script.Steps[0].GameState, "the tour starts before the first wave");
            Assert.AreEqual(1, script.Steps[0].Wave);

            TutorialStep panel = script.Steps.Find(step => step.Id == "read_panel");
            Assert.IsNotNull(panel);
            Assert.AreEqual(GameState.WaveActive, panel.GameState);
            Assert.IsTrue(panel.Pause, "the wave loses nothing while the panel is explained");
            Assert.IsTrue(panel.IsAcknowledge, "no countdown: the player closes it");
            Assert.IsFalse(string.IsNullOrEmpty(panel.Body));

            TutorialStep move = script.Steps.Find(step => step.Id == "move_worker");
            Assert.IsNotNull(move);
            Assert.AreEqual(TutorialController.WorkerMoved, move.SignalName);
            Assert.IsFalse(move.IsAcknowledge, "worker and building taps are gameplay actions, not acknowledgements");
            Assert.IsFalse(move.Pause);
            Assert.IsFalse(move.HasButton, "the assignment step has no skip button");
            Assert.IsTrue(move.Dim, "only the worker and destination remain undimmed");
            Assert.IsTrue(move.AllowOutsideTaps, "the island worker and building controls must remain usable");
            Assert.AreEqual(TutorialTargets.WorkerAssignment, move.Target);
            Assert.Less(move.CardOffsetX, 0f, "the instruction card is shifted slightly left");
            Assert.Less(move.CardOffsetY, -100f, "the instruction card is raised substantially");

            Assert.AreEqual(GameState.WaveIncoming, script.Steps.Find(step => step.Id == "start_wave")?.CompleteState);
        }

        [Test]
        public void TheShippedSteps_PointOnlyAtKnownTargets()
        {
            var known = new HashSet<string>();
            foreach (var field in typeof(TutorialTargets).GetFields())
                if (field.IsLiteral && field.FieldType == typeof(string)) known.Add((string)field.GetRawConstantValue());

            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", TutorialScript.ResourcePath + ".json"));
            foreach (TutorialStep step in TutorialScript.Parse(json).Steps)
                if (!string.IsNullOrEmpty(step.Target))
                    Assert.IsTrue(known.Contains(step.Target), $"step \"{step.Id}\" points at unknown target \"{step.Target}\"");
        }

        [Test]
        public void WorldTutorialTargets_CanFrameWorkerAndBuildingTogether()
        {
            GameObject workerObject = new GameObject("Worker target");
            GameObject buildingObject = new GameObject("Building target");
            Renderer worker = workerObject.AddComponent<SpriteRenderer>();
            Renderer building = buildingObject.AddComponent<SpriteRenderer>();
            try
            {
                TutorialTargets.RegisterWorld(TutorialTargets.WorkerAssignment, new[] { worker, building });

                Assert.IsTrue(TutorialTargets.TryGetWorld(TutorialTargets.WorkerAssignment, out Renderer[] targets));
                CollectionAssert.AreEqual(new[] { worker, building }, targets);
            }
            finally
            {
                TutorialTargets.UnregisterWorld(TutorialTargets.WorkerAssignment);
                UnityEngine.Object.DestroyImmediate(workerObject);
                UnityEngine.Object.DestroyImmediate(buildingObject);
            }
        }

        [Test]
        public void TutorialSpotlights_LeaveSeparateWorkerAndBuildingHoles()
        {
            MethodInfo method = typeof(TutorialView).GetMethod("BuildDimRects", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            var holes = new List<Rect>
            {
                new Rect(10f, 10f, 10f, 10f),
                new Rect(30f, 30f, 10f, 10f)
            };
            var dimRects = new List<Rect>();

            method.Invoke(null, new object[] { 100f, 100f, holes, dimRects, new List<float>(), new List<Vector2>() });

            Assert.IsFalse(Contains(dimRects, new Vector2(15f, 15f)), "worker target stays clear");
            Assert.IsFalse(Contains(dimRects, new Vector2(35f, 35f)), "building target stays clear");
            Assert.IsTrue(Contains(dimRects, new Vector2(5f, 5f)), "the rest of the screen remains dimmed");
        }

        [Test]
        public void TutorialPointer_MovesFromWorkerToTopOfEmptySlotAfterSelection()
        {
            GameObject workerObject = new GameObject("Worker pointer target");
            GameObject slotObject = new GameObject("Empty slot pointer target", typeof(RectTransform));
            Renderer worker = workerObject.AddComponent<SpriteRenderer>();
            RectTransform slot = slotObject.GetComponent<RectTransform>();
            try
            {
                TutorialTargets.SetPointerTarget(TutorialTargets.WorkerAssignment, null, worker, true);
                Assert.IsTrue(TutorialTargets.TryGetPointerTarget(TutorialTargets.WorkerAssignment,
                    out RectTransform uiTarget, out Renderer worldTarget, out bool above));
                Assert.IsNull(uiTarget);
                Assert.AreSame(worker, worldTarget);
                Assert.IsTrue(above, "the initial pointer is placed directly above the worker");

                TutorialTargets.SetPointerTarget(TutorialTargets.WorkerAssignment, slot, null, true);
                Assert.IsTrue(TutorialTargets.TryGetPointerTarget(TutorialTargets.WorkerAssignment,
                    out uiTarget, out worldTarget, out above));
                Assert.AreSame(slot, uiTarget);
                Assert.IsNull(worldTarget);
                Assert.IsTrue(above);
            }
            finally
            {
                TutorialTargets.ClearPointerTarget(TutorialTargets.WorkerAssignment);
                UnityEngine.Object.DestroyImmediate(workerObject);
                UnityEngine.Object.DestroyImmediate(slotObject);
            }
        }

        private static bool Contains(List<Rect> rects, Vector2 point)
        {
            foreach (Rect rect in rects)
                if (rect.Contains(point)) return true;
            return false;
        }

        [TestCase(@"{ ""steps"": [ { ""wave"": 1, ""title"": ""x"" } ] }", "no id")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""title"": ""x"" }, { ""id"": ""a"", ""title"": ""y"" } ] }", "twice")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""state"": ""Lunch"", ""title"": ""x"" } ] }", "unknown state")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""complete"": ""tap"", ""title"": ""x"" } ] }", "complete must be")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""wave"": 3, ""until_wave"": 2, ""title"": ""x"" } ] }", "until_wave")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"" } ] }", "no text")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""complete"": ""state:Lunch"", ""title"": ""x"" } ] }", "complete must be")]
        [TestCase(@"{ ""steps"": [ { ""id"": ""a"", ""state"": ""AwaitingWave"", ""complete"": ""state:AwaitingWave"", ""title"": ""x"" } ] }", "would finish")]
        public void Parse_RejectsABrokenStep(string json, string message)
        {
            var error = Assert.Throws<FormatException>(() => TutorialScript.Parse(json));
            StringAssert.Contains(message, error.Message);
        }

        // ---- the runner ------------------------------------------------------------------------

        [Test]
        public void TheFirstStep_ShowsInWaveOneAfterItsDelay()
        {
            Start();
            Assert.IsNull(runner.Current, "not before the wave");

            StartWave();
            runner.Tick(3.9);
            Assert.IsNull(runner.Current);

            runner.Tick(0.2);
            Assert.AreEqual("read_panel", runner.Current?.Id);
            CollectionAssert.AreEqual(new[] { "read_panel" }, shown.ConvertAll(step => step?.Id));
        }

        [Test]
        public void Acknowledge_FinishesTheStepAndSavesIt()
        {
            Start();
            StartWave();
            runner.Tick(5);

            Assert.IsTrue(runner.Acknowledge());

            Assert.IsNull(runner.Current);
            Assert.IsNull(shown[shown.Count - 1], "the card goes away");
            CollectionAssert.Contains(progress.completed, "read_panel");
            Assert.Greater(saves, 0);
            Assert.IsFalse(runner.Acknowledge(), "nothing left to acknowledge in wave 1");
        }

        [Test]
        public void ASignalStep_IgnoresTheButtonAndOtherSignals()
        {
            Start();
            StartWave();
            runner.Tick(5);
            runner.Acknowledge();
            FinishWave();
            StartWave(); // wave 2

            Assert.AreEqual("move_worker", runner.Current?.Id);
            Assert.IsFalse(runner.Acknowledge());
            Assert.IsFalse(runner.Signal("something_else"));
            Assert.IsTrue(runner.Signal("worker_moved"));

            Assert.IsTrue(runner.Finished);
            Assert.IsTrue(progress.finished);
        }

        [Test]
        public void WorkerAssignmentStep_CompletesOnlyOnTheMoveSignal()
        {
            const string json = @"{ ""steps"": [
                { ""id"": ""move_worker"", ""state"": ""AwaitingWave"", ""complete"": ""signal:worker_moved"", ""pause"": false, ""title"": ""Move"", ""button"": ""Skip"" }
            ] }";
            Start(json);

            Assert.AreEqual("move_worker", runner.Current?.Id);
            Assert.IsFalse(runner.Acknowledge(), "the instruction card cannot complete an assignment step");
            Assert.IsFalse(runner.Signal("worker_selected"), "selecting a worker is not an assignment");
            Assert.IsFalse(runner.Signal("building_tapped"), "tapping a building is not an assignment");
            Assert.IsTrue(runner.Signal(TutorialController.WorkerMoved));
            CollectionAssert.Contains(progress.completed, "move_worker");
            Assert.IsFalse(runner.Signal(TutorialController.WorkerMoved), "repeated events cannot complete it twice");
            Assert.AreEqual(1, saves);
        }

        [Test]
        public void WorkersPanel_CannotBeClosedUntilWorkerAssignmentTutorialCompletes()
        {
            const string json = @"{ ""steps"": [
                { ""id"": ""move_worker"", ""state"": ""AwaitingWave"", ""complete"": ""signal:worker_moved"", ""pause"": false, ""title"": ""Move"" }
            ] }";
            GameObject controllerObject = new GameObject("Tutorial controller test");
            GameObject panelObject = new GameObject("Guest needs panel test");
            TutorialRunner activeRunner = new TutorialRunner(TutorialScript.Parse(json), machine, progress);
            PropertyInfo controllerInstance = typeof(TutorialController).GetProperty(nameof(TutorialController.Instance));
            try
            {
                TutorialController controller = controllerObject.AddComponent<TutorialController>();
                controllerInstance.SetValue(null, controller); // edit mode does not call Awake
                GuestNeedsPanel panel = panelObject.AddComponent<GuestNeedsPanel>();
                typeof(TutorialController).GetField("runner", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(controller, activeRunner);

                Assert.AreEqual(TutorialController.WorkerAssignmentStep, controller.Current?.Id);
                panel.SetOpen(true);
                panel.Toggle();
                Assert.IsTrue(panel.IsOpen, "the Workers button cannot close the panel during the assignment step");
                panel.SetOpen(false);
                Assert.IsTrue(panel.IsOpen, "other close requests cannot hide the panel during the assignment step");

                Assert.IsTrue(activeRunner.Signal(TutorialController.WorkerMoved));
                panel.Toggle();
                Assert.IsFalse(panel.IsOpen, "normal panel controls return after a successful assignment");
            }
            finally
            {
                controllerInstance.SetValue(null, null);
                UnityEngine.Object.DestroyImmediate(panelObject);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void WorkersPanel_OpensWhenTheGameRestartsInTheWorkerAssignmentStep()
        {
            const string json = @"{ ""steps"": [
                { ""id"": ""move_worker"", ""state"": ""AwaitingWave"", ""complete"": ""signal:worker_moved"", ""pause"": false, ""title"": ""Move"" }
            ] }";
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            GameObject controllerObject = new GameObject("Tutorial controller test");
            GameObject panelObject = new GameObject("Guest needs panel test");
            GameObject resortObject = new GameObject("Resort test");
            PropertyInfo panelInstance = typeof(GuestNeedsPanel).GetProperty(nameof(GuestNeedsPanel.Instance));
            try
            {
                TutorialController controller = controllerObject.AddComponent<TutorialController>();
                GuestNeedsPanel panel = panelObject.AddComponent<GuestNeedsPanel>();
                panelInstance.SetValue(null, panel);
                typeof(TutorialController).GetField("runner", hidden)
                    .SetValue(controller, new TutorialRunner(TutorialScript.Parse(json), machine, progress));
                typeof(TutorialController).GetField("resort", hidden)
                    .SetValue(controller, resortObject.AddComponent<ResortManager>());
                Assert.IsFalse(panel.IsOpen, "the panel starts closed");

                typeof(TutorialController).GetMethod("RefreshWorkerAssignmentHighlights", hidden).Invoke(controller, null);

                Assert.IsTrue(panel.IsOpen, "the step points into the panel, so it opens it");
            }
            finally
            {
                panelInstance.SetValue(null, null);
                UnityEngine.Object.DestroyImmediate(controllerObject);
                UnityEngine.Object.DestroyImmediate(panelObject);
                UnityEngine.Object.DestroyImmediate(resortObject);
            }
        }

        [Test]
        public void AStepNotDoneInItsWaves_IsSkipped()
        {
            Start();
            StartWave();
            FinishWave(); // wave 1 ended before the delay ran out

            CollectionAssert.Contains(progress.skipped, "read_panel");
            CollectionAssert.DoesNotContain(progress.completed, "read_panel");
        }

        [Test]
        public void AnOlderSave_DoesNotGetWaveOneLessonsLate()
        {
            machine.Restore(5, GameState.AwaitingWave);
            Start();

            Assert.IsTrue(runner.Finished);
            CollectionAssert.AreEquivalent(new[] { "read_panel", "move_worker" }, progress.skipped);
            StartWave();
            runner.Tick(10);
            Assert.IsNull(runner.Current);
        }

        [Test]
        public void AFinishedTutorial_NeverRunsAgain()
        {
            progress.finished = true;
            Start();
            StartWave();
            runner.Tick(10);

            Assert.IsNull(runner.Current);
            CollectionAssert.IsEmpty(shown);
        }

        [Test]
        public void AfterARestartInTheSameWave_TheUnfinishedStepShowsAgain()
        {
            Start();
            StartWave();
            runner.Tick(5);
            runner.Dispose();

            // the game closed in wave 1; the wave starts again from the beginning
            machine = new GameStateMachine();
            Start();
            StartWave();
            runner.Tick(5);

            Assert.AreEqual("read_panel", runner.Current?.Id);
        }

        private const string Tour = @"{ ""steps"": [
            { ""id"": ""welcome"", ""state"": ""AwaitingWave"", ""title"": ""Hi"", ""button"": ""Go"" },
            { ""id"": ""move"", ""state"": ""AwaitingWave"", ""complete"": ""signal:worker_moved"", ""pause"": false, ""dim"": false, ""title"": ""Move"", ""button"": ""Skip"" },
            { ""id"": ""start"", ""state"": ""AwaitingWave"", ""complete"": ""state:WaveIncoming"", ""pause"": false, ""title"": ""Start"" },
            { ""id"": ""read_panel"", ""state"": ""WaveActive"", ""delay_s"": 4, ""title"": ""Read"" }
        ] }";

        [Test]
        public void TheTour_ShowsBeforeTheFirstWave_AndEndsWhenTheWaveStarts()
        {
            Start(Tour);
            Assert.AreEqual("welcome", runner.Current?.Id, "right at the start of a new game");

            runner.Acknowledge();
            Assert.AreEqual("move", runner.Current?.Id);
            Assert.IsFalse(runner.Current.Dim);
            runner.Signal("worker_moved");

            Assert.AreEqual("start", runner.Current?.Id);
            Assert.IsFalse(runner.Acknowledge(), "only starting the wave finishes it");
            Assert.IsFalse(runner.Skip(), "it has no skip button");
            machine.TryStartWave();

            CollectionAssert.Contains(progress.completed, "start");
            machine.TryTransitionTo(GameState.WaveActive);
            runner.Tick(4.1);
            Assert.AreEqual("read_panel", runner.Current?.Id);
        }

        [Test]
        public void Skip_FinishesATaskStepWithASkipButton()
        {
            Start(Tour);
            runner.Acknowledge();

            Assert.IsTrue(runner.Skip());

            CollectionAssert.Contains(progress.skipped, "move");
            Assert.AreEqual("start", runner.Current?.Id);
        }

        [Test]
        public void StartingTheWaveEarly_SkipsTheRestOfTheTour_ButNotTheWaveSteps()
        {
            Start(Tour);
            runner.Acknowledge(); // the move step is on screen and the screen is not dimmed
            StartWave();

            CollectionAssert.IsSubsetOf(new[] { "move", "start" }, progress.skipped);
            runner.Tick(4.1);
            Assert.AreEqual("read_panel", runner.Current?.Id);
        }

        [Test]
        public void DoneSteps_AreRememberedByTheSave()
        {
            progress.completed.Add("read_panel");
            Start();
            StartWave();
            runner.Tick(10);

            Assert.IsNull(runner.Current, "wave 1 has nothing left");
        }

        // ---- screens that cover the game --------------------------------------------------------

        [Test]
        public void TheBlockers_AreOpenOnlyWhileARegisteredScreenIs()
        {
            var menu = new object();
            bool open = false;
            TutorialBlockers.Register(menu, () => open);
            try
            {
                Assert.IsFalse(TutorialBlockers.Any());
                open = true;
                Assert.IsTrue(TutorialBlockers.Any(), "the step waits while the build menu is open");
                open = false;
                Assert.IsFalse(TutorialBlockers.Any(), "and comes back once it is closed");
            }
            finally
            {
                TutorialBlockers.Unregister(menu);
            }
        }

        [Test]
        public void TheBlockers_ForgetDestroyedAndBrokenScreens()
        {
            var screen = new GameObject("Screen");
            var broken = new object();
            TutorialBlockers.Register(screen, () => true);
            TutorialBlockers.Register(broken, () => throw new InvalidOperationException());
            try
            {
                Assert.IsTrue(TutorialBlockers.Any());
                UnityEngine.Object.DestroyImmediate(screen);
                Assert.IsFalse(TutorialBlockers.Any(), "a destroyed screen and a screen that throws count as closed");
            }
            finally
            {
                TutorialBlockers.Unregister(broken);
                if (screen != null) UnityEngine.Object.DestroyImmediate(screen);
            }
        }
    }
}
