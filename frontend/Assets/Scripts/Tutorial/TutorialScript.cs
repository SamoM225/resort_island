using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using ResortIsland.Waves;
using UnityEngine;

namespace ResortIsland.Tutorial
{
    /// One tutorial step as written in Resources/TutorialSteps.json. The texts live in that file, not in code.
    public sealed class TutorialStep
    {
        public const string Acknowledge = "acknowledge";
        public const string SignalPrefix = "signal:";
        public const string StatePrefix = "state:";

        /// Unique id; the save remembers finished steps by it.
        [JsonProperty("id")] public string Id { get; set; }
        /// The first wave the step can show in.
        [JsonProperty("wave")] public int Wave { get; set; } = 1;
        /// The last wave the step can show in (0 = the same as wave). A step not done by then is skipped.
        [JsonProperty("until_wave")] public int UntilWave { get; set; }
        /// The game state the step shows in (a GameState name: AwaitingWave, WaveActive ...).
        [JsonProperty("state")] public string State { get; set; } = nameof(GameState.WaveActive);
        /// Seconds of game time in that state before the step shows.
        [JsonProperty("delay_s")] public float DelaySeconds { get; set; }
        /// How the step is finished: "acknowledge" (the player taps the button), "signal:<name>"
        /// (the game calls TutorialController.Signal("<name>"), e.g. after a worker was moved) or
        /// "state:<GameState>" (the game moves to that state, e.g. state:WaveIncoming once the wave is started).
        [JsonProperty("complete")] public string Complete { get; set; } = Acknowledge;
        /// Id of a UI element to point at (TutorialTargets), or empty.
        [JsonProperty("target")] public string Target { get; set; }
        /// The game stands still while the step is shown, so the wave loses nothing.
        [JsonProperty("pause")] public bool Pause { get; set; } = true;
        /// Dim everything but the target. By default taps outside it are blocked; action steps may let them
        /// through with allow_outside_taps. On acknowledge steps only the card's button works.
        [JsonProperty("dim")] public bool Dim { get; set; } = true;
        /// Let gameplay receive taps outside the target while this task is shown (e.g. worker-to-building moves).
        [JsonProperty("allow_outside_taps")] public bool AllowOutsideTaps { get; set; }
        /// Positive values move the tutorial card down within the safe area.
        [JsonProperty("card_offset_y")] public float CardOffsetY { get; set; }
        /// Positive values move the tutorial card right within the safe area.
        [JsonProperty("card_offset_x")] public float CardOffsetX { get; set; }
        [JsonProperty("title")] public string Title { get; set; }
        [JsonProperty("body")] public string Body { get; set; }
        /// Button text of an acknowledge step. On a signal or state step a button skips the step (e.g. "Skip"),
        /// for when the player cannot do the task; without one the step waits for the task.
        [JsonProperty("button")] public string Button { get; set; }

        public int LastWave => UntilWave > 0 ? UntilWave : Wave;
        public bool IsAcknowledge => Complete == Acknowledge;
        public string SignalName => Complete != null && Complete.StartsWith(SignalPrefix, StringComparison.Ordinal)
            ? Complete.Substring(SignalPrefix.Length)
            : null;
        /// The state that finishes a "state:" step; null for other steps or an unknown state name.
        public GameState? CompleteState
            => Complete != null && Complete.StartsWith(StatePrefix, StringComparison.Ordinal) &&
               Enum.TryParse(Complete.Substring(StatePrefix.Length), out GameState state) && Enum.IsDefined(typeof(GameState), state)
                ? state
                : (GameState?)null;
        public bool HasButton => IsAcknowledge || !string.IsNullOrEmpty(Button);

        public GameState GameState => Enum.TryParse(State, out GameState state) ? state : GameState.WaveActive;
    }

    /// The ordered steps of the tutorial.
    public sealed class TutorialScript
    {
        public const string ResourcePath = "TutorialSteps";

        [JsonProperty("steps")] public List<TutorialStep> Steps { get; set; } = new List<TutorialStep>();

        public static TutorialScript Load()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogError($"[Tutorial] Resources/{ResourcePath}.json is missing, the tutorial is off.");
                return new TutorialScript();
            }
            try
            {
                return Parse(asset.text);
            }
            catch (Exception e) when (e is JsonException || e is FormatException)
            {
                Debug.LogError($"[Tutorial] {ResourcePath}.json is broken, the tutorial is off: {e.Message}");
                return new TutorialScript();
            }
        }

        /// Reads and checks the steps; a mistake in the file is a FormatException naming the step.
        public static TutorialScript Parse(string json)
        {
            TutorialScript script = JsonConvert.DeserializeObject<TutorialScript>(json) ?? new TutorialScript();
            script.Steps = script.Steps ?? new List<TutorialStep>();
            var ids = new HashSet<string>();
            foreach (TutorialStep step in script.Steps)
            {
                if (step == null) throw new FormatException("A step is empty.");
                if (string.IsNullOrEmpty(step.Id)) throw new FormatException("A step has no id.");
                if (!ids.Add(step.Id)) throw new FormatException($"Step id \"{step.Id}\" is used twice.");
                if (step.Wave < 1) throw new FormatException($"Step \"{step.Id}\": wave must be 1 or more.");
                if (step.UntilWave != 0 && step.UntilWave < step.Wave)
                    throw new FormatException($"Step \"{step.Id}\": until_wave is before wave.");
                if (!Enum.TryParse(step.State, out GameState _))
                    throw new FormatException($"Step \"{step.Id}\": unknown state \"{step.State}\".");
                if (step.DelaySeconds < 0) throw new FormatException($"Step \"{step.Id}\": delay_s cannot be negative.");
                if (!step.IsAcknowledge && string.IsNullOrEmpty(step.SignalName) && step.CompleteState == null)
                    throw new FormatException($"Step \"{step.Id}\": complete must be \"acknowledge\", \"signal:<name>\" or \"state:<GameState>\".");
                if (step.CompleteState == step.GameState)
                    throw new FormatException($"Step \"{step.Id}\": it would finish in the state it shows in.");
                if (string.IsNullOrEmpty(step.Title) && string.IsNullOrEmpty(step.Body))
                    throw new FormatException($"Step \"{step.Id}\" has no text.");
            }
            return script;
        }
    }
}
