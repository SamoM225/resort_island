using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Tutorial
{
    /// UI elements a tutorial step can point at, by the id used in TutorialSteps.json ("target").
    /// A screen registers its element when it is built; focus brings it on screen (e.g. opens a panel).
    /// A target can be a few elements together (e.g. three stat pills); the step frames all of them.
    public static class TutorialTargets
    {
        public const string GuestNeedsPanel = "guest_needs_panel";
        public const string Coins = "hud_coins";
        public const string OtherStats = "hud_stats";
        public const string Forecast = "hud_forecast";
        public const string Build = "hud_build";
        public const string Workers = "hud_workers";
        public const string StartWave = "hud_start_wave";

        private static readonly Dictionary<string, (RectTransform[] Rects, Action Focus)> Targets =
            new Dictionary<string, (RectTransform[], Action)>();

        // the editor keeps statics between Play runs (no domain reload); the screens register again
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnPlay() => Targets.Clear();

        public static void Register(string id, RectTransform rect, Action focus = null)
        {
            if (rect != null) Register(id, new[] { rect }, focus);
        }

        public static void Register(string id, RectTransform[] rects, Action focus = null)
        {
            if (string.IsNullOrEmpty(id) || rects == null || rects.Length == 0) return;
            Targets[id] = ((RectTransform[])rects.Clone(), focus);
        }

        /// Removes the target if it is still the one registered with this (first) element.
        public static void Unregister(string id, RectTransform rect)
        {
            if (id != null && Targets.TryGetValue(id, out var target) && target.Rects[0] == rect)
                Targets.Remove(id);
        }

        /// The target's elements that still exist (some may be hidden); false if there are none.
        public static bool TryGet(string id, out RectTransform[] rects)
        {
            rects = null;
            if (string.IsNullOrEmpty(id) || !Targets.TryGetValue(id, out var target)) return false;
            var alive = new List<RectTransform>();
            foreach (RectTransform rect in target.Rects)
                if (rect != null) alive.Add(rect);
            if (alive.Count == 0) return false;
            rects = alive.ToArray();
            return true;
        }

        public static void Focus(string id)
        {
            if (TryGet(id, out _) && Targets.TryGetValue(id, out var target))
                target.Focus?.Invoke();
        }
    }
}
