using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Tutorial
{
    /// UI or world targets a tutorial step can point at, by the id used in TutorialSteps.json ("target").
    /// A screen registers UI elements when it is built; a target can group multiple elements.
    public static class TutorialTargets
    {
        private struct PointerTarget
        {
            public RectTransform Ui;
            public Renderer World;
            public bool AboveTarget;
        }

        public const string GuestNeedsPanel = "guest_needs_panel";
        public const string Coins = "hud_coins";
        public const string OtherStats = "hud_stats";
        public const string Forecast = "hud_forecast";
        public const string Build = "hud_build";
        public const string Workers = "hud_workers";
        public const string StartWave = "hud_start_wave";
        public const string WorkerAssignment = "worker_assignment_targets";

        private static readonly Dictionary<string, (RectTransform[] Rects, Action Focus)> Targets =
            new Dictionary<string, (RectTransform[], Action)>();
        private static readonly Dictionary<string, (Renderer[] Renderers, Action Focus)> WorldTargets =
            new Dictionary<string, (Renderer[], Action)>();
        private static readonly Dictionary<string, PointerTarget> Pointers =
            new Dictionary<string, PointerTarget>();

        // the editor keeps statics between Play runs (no domain reload); the screens register again
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnPlay()
        {
            Targets.Clear();
            WorldTargets.Clear();
            Pointers.Clear();
        }

        public static void Register(string id, RectTransform rect, Action focus = null)
        {
            if (rect != null) Register(id, new[] { rect }, focus);
        }

        public static void Register(string id, RectTransform[] rects, Action focus = null)
        {
            if (string.IsNullOrEmpty(id) || rects == null || rects.Length == 0) return;
            Targets[id] = ((RectTransform[])rects.Clone(), focus);
        }

        public static void RegisterWorld(string id, Renderer[] renderers, Action focus = null)
        {
            if (string.IsNullOrEmpty(id) || renderers == null || renderers.Length == 0) return;
            WorldTargets[id] = ((Renderer[])renderers.Clone(), focus);
        }

        /// Removes the target if it is still the one registered with this (first) element.
        public static void Unregister(string id, RectTransform rect)
        {
            if (id != null && Targets.TryGetValue(id, out var target) && target.Rects[0] == rect)
                Targets.Remove(id);
        }

        public static void UnregisterWorld(string id) => WorldTargets.Remove(id);

        public static void SetPointerTarget(string id, RectTransform uiTarget, Renderer worldTarget, bool aboveTarget)
        {
            if (string.IsNullOrEmpty(id) || (uiTarget == null && worldTarget == null)) return;
            Pointers[id] = new PointerTarget { Ui = uiTarget, World = worldTarget, AboveTarget = aboveTarget };
        }

        public static bool TryGetPointerTarget(string id, out RectTransform uiTarget, out Renderer worldTarget,
            out bool aboveTarget)
        {
            uiTarget = null;
            worldTarget = null;
            aboveTarget = false;
            if (string.IsNullOrEmpty(id) || !Pointers.TryGetValue(id, out PointerTarget pointer)) return false;
            if (pointer.Ui == null && pointer.World == null)
            {
                Pointers.Remove(id);
                return false;
            }
            uiTarget = pointer.Ui;
            worldTarget = pointer.World;
            aboveTarget = pointer.AboveTarget;
            return true;
        }

        public static void ClearPointerTarget(string id) => Pointers.Remove(id);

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

        public static bool TryGetWorld(string id, out Renderer[] renderers)
        {
            renderers = null;
            if (string.IsNullOrEmpty(id) || !WorldTargets.TryGetValue(id, out var target)) return false;
            bool hasAliveRenderer = false;
            foreach (Renderer renderer in target.Renderers)
                if (renderer != null) hasAliveRenderer = true;
            if (!hasAliveRenderer) return false;
            renderers = target.Renderers;
            return true;
        }

        public static void Focus(string id)
        {
            if (TryGet(id, out _) && Targets.TryGetValue(id, out var target))
                target.Focus?.Invoke();
            else if (TryGetWorld(id, out _) && WorldTargets.TryGetValue(id, out var worldTarget))
                worldTarget.Focus?.Invoke();
        }
    }
}
