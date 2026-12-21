using System;
using System.Collections.Generic;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.Tutorial
{
    /// Walks the tutorial steps in their order. The first step not done yet shows when the game is in its
    /// wave window (wave .. until_wave) and state, after its delay. A step whose window has passed is
    /// skipped (an older save, or a wave ended before the step showed), so the tutorial never shows an old
    /// lesson late. Progress goes to the save at once; once every step is done the tutorial never runs again.
    public sealed class TutorialRunner : IDisposable
    {
        private readonly TutorialScript script;
        private readonly IGameState state;
        private readonly TutorialSaveData progress;
        private readonly Action save;
        private double secondsInState;

        public TutorialRunner(TutorialScript script, IGameState state, TutorialSaveData progress, Action save = null)
        {
            this.script = script ?? throw new ArgumentNullException(nameof(script));
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
            if (progress.completed == null) progress.completed = new List<string>();
            if (progress.skipped == null) progress.skipped = new List<string>();
            this.save = save;
            state.Changed += OnStateChanged;
            Evaluate();
        }

        /// The step on screen now; null = none.
        public TutorialStep Current { get; private set; }

        public bool Finished => progress.finished;

        /// The step on screen changed (null = the tutorial shows nothing now).
        public event Action<TutorialStep> Changed;

        public void Dispose() => state.Changed -= OnStateChanged;

        /// Game time (it stops while the game is paused), for the step delays.
        public void Tick(double seconds)
        {
            if (seconds > 0 && !double.IsNaN(seconds)) secondsInState += seconds;
            Evaluate();
        }

        /// The player tapped the button of the shown step.
        public bool Acknowledge() => Current != null && Current.IsAcknowledge && Finish(Current, progress.completed);

        /// Something happened in the game (e.g. "worker_moved"); finishes the shown step that waits for it.
        public bool Signal(string name)
            => Current != null && !string.IsNullOrEmpty(name) && Current.SignalName == name && Finish(Current, progress.completed);

        /// The player tapped the skip button of a signal or state step (one that has a button).
        public bool Skip() => Current != null && !Current.IsAcknowledge && Current.HasButton && Finish(Current, progress.skipped);

        public bool IsDone(string stepId) => progress.completed.Contains(stepId) || progress.skipped.Contains(stepId);

        private void OnStateChanged(GameState newState)
        {
            secondsInState = 0;
            if (Current != null && Current.CompleteState == newState)
            {
                Finish(Current, progress.completed);
                return;
            }
            Evaluate();
        }

        private bool Finish(TutorialStep step, List<string> list)
        {
            if (!list.Contains(step.Id)) list.Add(step.Id);
            Evaluate(saveNow: true);
            return true;
        }

        private void Evaluate(bool saveNow = false)
        {
            TutorialStep before = Current;
            bool changed = saveNow;

            if (!progress.finished)
            {
                TutorialStep next = null;
                foreach (TutorialStep step in script.Steps)
                {
                    if (IsDone(step.Id)) continue;
                    if (Passed(step))
                    {
                        progress.skipped.Add(step.Id);
                        changed = true;
                        continue;
                    }
                    next = step;
                    break;
                }

                if (next == null)
                {
                    progress.finished = true;
                    changed = true;
                    Current = null;
                }
                else if (Current != next)
                {
                    Current = Shows(next) ? next : null;
                }
                else if (!InWindow(next))
                {
                    Current = null; // the state moved on; it shows again when the window comes back
                }
            }
            else
            {
                Current = null;
            }

            if (changed) save?.Invoke();
            if (!ReferenceEquals(before, Current)) Changed?.Invoke(Current);
        }

        // The window is over: a later wave, or the last wave of the window is past the step's state
        // (the states of a wave go in the enum's order), e.g. the wave was started during a step before it.
        private bool Passed(TutorialStep step)
            => state.NextWave > step.LastWave || (state.NextWave == step.LastWave && state.Current > step.GameState);

        private bool InWindow(TutorialStep step)
            => state.NextWave >= step.Wave && state.NextWave <= step.LastWave && state.Current == step.GameState;

        private bool Shows(TutorialStep step) => InWindow(step) && secondsInState + 1e-9 >= step.DelaySeconds;
    }
}
