using System.Linq;
using ResortIsland.Characters;
using ResortIsland.Resort;
using ResortIsland.Save;
using ResortIsland.UI;
using ResortIsland.Waves;
using UnityEngine;

namespace ResortIsland.Tutorial
{
    /// Runs the tutorial in the game scene: loads the steps, keeps the progress in the save, shows the
    /// shown step (TutorialView) and stops the game while a pausing step is on screen.
    /// Other features finish their steps with TutorialController.Signal("name") (see TutorialStep.Complete).
    public class TutorialController : MonoBehaviour
    {
        public static TutorialController Instance { get; private set; }

        public const string WorkerMoved = "worker_moved";
        public const string WorkersOpened = "workers_opened";
        public const string WorkerAssignmentStep = "move_worker";

        private WaveController waves;
        private ResortManager resort;
        private TutorialRunner runner;
        private ITutorialView view;
        private TutorialStep shown;
        private TutorialStep held;
        private bool paused;
        private float scaleBeforePause = 1f;
        private WorkerAI highlightedWorker;
        private WorkerAI reservedTutorialWorker;
        private PlacedBuilding tutorialAssignmentTarget;
        private Renderer registeredWorkerRenderer;
        private RectTransform registeredBuildingSlot;
        private bool pointerRegistered;
        private bool pointerOnEmpty;

        public TutorialStep Current => runner?.Current;

        public static TutorialController Create(WaveController waves, ResortManager resort = null)
        {
            if (Instance != null) return Instance;
            if (waves == null || waves.State == null) return null;
            var go = new GameObject("Tutorial");
            var controller = go.AddComponent<TutorialController>();
            controller.waves = waves;
            controller.resort = resort;
            controller.Begin();
            return controller;
        }

        /// Finishes the shown step if it waits for this signal; anything else is ignored.
        public static bool Signal(string name) => Instance != null && Instance.runner != null && Instance.runner.Signal(name);

        private void Awake() => Instance = this;

        private void Begin()
        {
            SaveStore store = SaveStore.Shared;
            TutorialSaveData progress;
            if (store.IsLoaded)
            {
                if (store.Data.tutorial == null) store.Data.tutorial = new TutorialSaveData();
                progress = store.Data.tutorial;
            }
            else
            {
                Debug.LogWarning("[Tutorial] The save is not loaded; tutorial progress is kept only until the game closes.");
                progress = new TutorialSaveData();
            }

            if (progress.finished) return;

            runner = new TutorialRunner(TutorialScript.Load(), waves.State, progress, Save);
            if (runner.Finished) return;

            view = TutorialView.Create();
            runner.Changed += OnStepChanged;
            if (resort != null) resort.Moved += OnWorkerMoved;
            Present();
        }

        private void OnWorkerMoved(string _) => runner?.Signal(WorkerMoved);

        // the card's button acknowledges an explanation or skips a signal/state task
        private void OnButton()
        {
            // only for the step on screen (a tap queued while the step changed must not finish the next one)
            if (runner?.Current == null || !ReferenceEquals(runner.Current, shown)) return;
            if (runner.Current.IsAcknowledge) runner.Acknowledge();
            else runner.Skip();
        }

        private void Update()
        {
            if (runner == null) return;
            if (!runner.Finished) runner.Tick(Time.deltaTime);
            RefreshWorkerAssignmentHighlights();
            Present();
        }

        private void OnStepChanged(TutorialStep step)
        {
            if (step?.Id != WorkerAssignmentStep)
                ReleaseWorkerAssignmentOpportunity();
            RefreshWorkerAssignmentHighlights();
            Present();
        }

        // Shows the runner's step, unless a menu or sheet covers the game (TutorialBlockers): then the step
        // waits off the screen, the game runs, and the step comes back when the menu is closed.
        private void Present()
        {
            if (view == null || runner == null) return;
            TutorialStep step = runner.Current;
            if (step != null && step.Id == WorkerAssignmentStep &&
                (highlightedWorker == null || tutorialAssignmentTarget == null || registeredBuildingSlot == null))
                step = null;
            if (step != null && TutorialBlockers.Any())
            {
                if (!ReferenceEquals(held, step)) Debug.Log($"[Tutorial] Step \"{step.Id}\" waits until the open menu is closed.");
                held = step;
                step = null;
            }
            else
            {
                held = null;
            }
            if (ReferenceEquals(step, shown)) return;

            shown = step;
            if (step == null)
            {
                view.Hide();
                Resume();
                return;
            }

            TutorialTargets.Focus(step.Target);
            view.Show(step, OnButton);
            if (step.Pause) Pause();
            else Resume();
            Debug.Log($"[Tutorial] Step \"{step.Id}\".");
        }

        private void RefreshWorkerAssignmentHighlights()
        {
            if (runner?.Current?.Id != WorkerAssignmentStep || resort == null)
            {
                ClearWorkerAssignmentHighlights();
                ReleaseWorkerAssignmentOpportunity();
                return;
            }
            if (TutorialBlockers.Any())
            {
                ClearWorkerAssignmentHighlights();
                return;
            }

            GuestNeedsPanel panel = GuestNeedsPanel.Instance;
            if (panel == null)
            {
                ClearWorkerAssignmentHighlights();
                return;
            }

            // the panel starts closed, so after a restart in the middle of this step nothing else would open it
            if (!panel.IsOpen) panel.SetOpen(true);

            if (tutorialAssignmentTarget == null ||
                !resort.BuildingList.Contains(tutorialAssignmentTarget) ||
                resort.HasWorkerAtBuilding(tutorialAssignmentTarget) ||
                panel.EmptySlotFor(tutorialAssignmentTarget) == null)
            {
                tutorialAssignmentTarget = null;
                foreach (PlacedBuilding candidate in resort.BuildingList)
                {
                    if (candidate == null || resort.HasWorkerAtBuilding(candidate) ||
                        panel.EmptySlotFor(candidate) == null) continue;
                    tutorialAssignmentTarget = candidate;
                    break;
                }
            }

            if (tutorialAssignmentTarget == null)
            {
                ClearWorkerAssignmentHighlights();
                return;
            }

            reservedTutorialWorker = resort.ReserveFirstWorkerForTutorial();
            WorkerAI worker = resort.SelectedWorker;
            if (worker == null || worker.IsOnBreak) worker = reservedTutorialWorker;
            if (worker == null)
            {
                ClearWorkerAssignmentHighlights();
                return;
            }

            Renderer workerRenderer = worker.GetComponent<SpriteRenderer>();
            RectTransform buildingSlot = panel.EmptySlotFor(tutorialAssignmentTarget);
            if (workerRenderer == null || buildingSlot == null)
            {
                ClearWorkerAssignmentHighlights();
                return;
            }
            bool targetsChanged = registeredWorkerRenderer != workerRenderer || registeredBuildingSlot != buildingSlot;
            if (targetsChanged)
            {
                TutorialTargets.Register(TutorialTargets.WorkerAssignment, buildingSlot);
                TutorialTargets.RegisterWorld(TutorialTargets.WorkerAssignment, new[] { workerRenderer });
                registeredWorkerRenderer = workerRenderer;
                registeredBuildingSlot = buildingSlot;
            }

            bool workerSelected = resort.SelectedWorker == worker;
            if (targetsChanged || !pointerRegistered || pointerOnEmpty != workerSelected)
            {
                if (workerSelected)
                    TutorialTargets.SetPointerTarget(TutorialTargets.WorkerAssignment, buildingSlot, null, true);
                else
                    TutorialTargets.SetPointerTarget(TutorialTargets.WorkerAssignment, null, workerRenderer, true);
                pointerRegistered = true;
                pointerOnEmpty = workerSelected;
            }

            if (highlightedWorker != worker)
                highlightedWorker = worker;
        }

        private void ReleaseWorkerAssignmentOpportunity()
        {
            if (resort != null && reservedTutorialWorker != null)
                resort.ReleaseTutorialWorker(reservedTutorialWorker);
            reservedTutorialWorker = null;
            tutorialAssignmentTarget = null;
            ClearWorkerAssignmentTargets();
        }

        private void ClearWorkerAssignmentHighlights()
        {
            highlightedWorker = null;
            ClearWorkerAssignmentTargets();
        }

        private void ClearWorkerAssignmentTargets()
        {
            TutorialTargets.UnregisterWorld(TutorialTargets.WorkerAssignment);
            TutorialTargets.Unregister(TutorialTargets.WorkerAssignment, registeredBuildingSlot);
            TutorialTargets.ClearPointerTarget(TutorialTargets.WorkerAssignment);
            registeredWorkerRenderer = null;
            registeredBuildingSlot = null;
            pointerRegistered = false;
            pointerOnEmpty = false;
        }

        private void Pause()
        {
            if (paused) return;
            scaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            paused = true;
        }

        private void Resume()
        {
            if (!paused) return;
            Time.timeScale = scaleBeforePause;
            paused = false;
        }

        private static void Save()
        {
            SaveStore store = SaveStore.Shared;
            if (!store.IsLoaded) return;
            try
            {
                store.Save();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Tutorial] Saving the tutorial progress failed: " + e.Message);
            }
        }

        private void OnDestroy()
        {
            Resume();
            // only the targets: the resort goes away with the scene, so no worker is assigned again here
            ClearWorkerAssignmentHighlights();
            if (runner != null) runner.Changed -= OnStepChanged;
            if (resort != null) resort.Moved -= OnWorkerMoved;
            runner?.Dispose();
            view?.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
