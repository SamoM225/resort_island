using System;
using System.Collections.Generic;

namespace ResortIsland.Tutorial
{
    /// Screens that cover the game (the build menu, a building's upgrade sheet, the area unlock offer ...)
    /// say here whether they are open. While one is, the tutorial keeps its step off the screen and shows it
    /// again once the screen is closed, so a card never points at something hidden behind a menu.
    public static class TutorialBlockers
    {
        private static readonly Dictionary<object, Func<bool>> Open = new Dictionary<object, Func<bool>>();

        // the editor keeps statics between Play runs (no domain reload); the screens register again
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnPlay() => Open.Clear();

        public static void Register(object owner, Func<bool> isOpen)
        {
            if (owner != null && isOpen != null) Open[owner] = isOpen;
        }

        public static void Unregister(object owner)
        {
            if (owner != null) Open.Remove(owner);
        }

        /// True while any registered screen is open. Owners that were destroyed are dropped.
        public static bool Any()
        {
            List<object> gone = null;
            bool any = false;
            foreach (KeyValuePair<object, Func<bool>> entry in Open)
            {
                if (entry.Key is UnityEngine.Object unityObject && unityObject == null)
                {
                    (gone ??= new List<object>()).Add(entry.Key);
                    continue;
                }
                bool open;
                try { open = entry.Value(); }
                catch (Exception) { open = false; } // a half-destroyed screen counts as closed
                any |= open;
            }
            if (gone != null) foreach (object owner in gone) Open.Remove(owner);
            return any;
        }
    }
}
