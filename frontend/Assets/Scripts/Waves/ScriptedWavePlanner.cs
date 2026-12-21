using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Config;

namespace ResortIsland.Waves
{
    /// The scripted wave table, limited to the needs the resort can serve right now: a need whose building
    /// was not bought yet is not spawned (WR9), and it joins the next wave once its building stands.
    ///
    /// Soft debut: the table already plans the debut wave of a need it introduces (Relax in wave 4). A player
    /// who buys the building later would meet the full volume at once; for such a late debut the need gets
    /// new_need_debut_ratio of its table volume in its first wave.
    public class ScriptedWavePlanner : IWavePlanner
    {
        private readonly WavesConfig waves;
        private readonly Func<IEnumerable<string>> activeNeeds;
        private readonly Func<string, bool> isNewNeed;
        private readonly float debutRatio;

        public ScriptedWavePlanner(WavesConfig waves, IEnumerable<string> activeNeeds)
            : this(waves, Fixed(activeNeeds))
        {
        }

        /// activeNeeds: needs the resort has a building for, asked at every plan. isNewNeed: the need has never
        /// been in a played wave (null = never). debutRatio: share of the table volume for a late debut.
        public ScriptedWavePlanner(WavesConfig waves, Func<IEnumerable<string>> activeNeeds, Func<string, bool> isNewNeed = null, float debutRatio = 1f)
        {
            this.waves = waves ?? throw new ArgumentNullException(nameof(waves));
            this.activeNeeds = activeNeeds ?? throw new ArgumentNullException(nameof(activeNeeds));
            this.isNewNeed = isNewNeed;
            this.debutRatio = Math.Clamp(debutRatio, 0f, 1f);
        }

        public WavePlan Plan(int wave)
        {
            WaveConfig config = waves.Waves.FirstOrDefault(entry => entry.Wave == wave);
            if (config == null)
                return null;

            var active = new HashSet<string>(activeNeeds() ?? Enumerable.Empty<string>());
            WaveConfig previous = waves.Waves.FirstOrDefault(entry => entry.Wave == wave - 1);
            List<NeedDemand> needs = config.Demand
                .Where(demand => active.Contains(demand.Key))
                .Select(demand => new NeedDemand(demand.Key, Units(demand.Key, demand.Value, previous)))
                .ToList();
            return new WavePlan(wave, config.Guests, needs);
        }

        private int Units(string needId, int units, WaveConfig previous)
        {
            bool lateDebut = isNewNeed != null && isNewNeed(needId) && previous?.Demand != null &&
                             previous.Demand.ContainsKey(needId);
            return lateDebut ? Math.Max(1, (int)Math.Round(units * debutRatio, MidpointRounding.AwayFromZero)) : units;
        }

        private static Func<IEnumerable<string>> Fixed(IEnumerable<string> needs)
        {
            var set = new HashSet<string>(needs ?? throw new ArgumentNullException(nameof(needs)));
            return () => set;
        }
    }
}
