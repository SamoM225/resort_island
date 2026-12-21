using System;
using ResortIsland.Waves;

namespace ResortIsland.Upgrades
{
    /// Everything the upgrade panel shows for one building, computed from the rules. The per-wave numbers
    /// are the rough throughput over the arrival window (build doc §4.8: Lv1 ~22 with a Worker, ~7 alone).
    public class UpgradeOffer
    {
        public string BuildingId { get; private set; }
        public int Level { get; private set; }
        public int NextLevel { get; private set; }
        public int MaxLevel { get; private set; }
        public bool IsMax { get; private set; }
        public int Seats { get; private set; }
        public int NextSeats { get; private set; }
        public int Cost { get; private set; }
        public int MissingCoins { get; private set; }
        public UpgradeStatus Status { get; private set; }
        public int PerWaveStaffed { get; private set; }
        public int NextPerWaveStaffed { get; private set; }
        public int PerWaveAlone { get; private set; }
        public int NextPerWaveAlone { get; private set; }

        public static UpgradeOffer For(string buildingId, int level, int coins, GameState state,
            BuildingLevelRules rules, ServiceRules service, double waveSeconds)
        {
            if (rules == null)
                throw new ArgumentNullException(nameof(rules));
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            int current = rules.Clamp(level);
            bool max = rules.IsMax(current);
            int next = max ? current : current + 1;

            return new UpgradeOffer
            {
                BuildingId = buildingId,
                Level = current,
                NextLevel = next,
                MaxLevel = rules.MaxLevel,
                IsMax = max,
                Seats = rules.Seats(current),
                NextSeats = rules.Seats(next),
                Cost = rules.NextCost(current),
                MissingCoins = BuildingUpgrade.MissingCoins(rules, current, coins),
                Status = BuildingUpgrade.Check(rules, current, coins, state),
                PerWaveStaffed = PerWave(rules.Seats(current), service, true, waveSeconds),
                NextPerWaveStaffed = PerWave(rules.Seats(next), service, true, waveSeconds),
                PerWaveAlone = PerWave(rules.Seats(current), service, false, waveSeconds),
                NextPerWaveAlone = PerWave(rules.Seats(next), service, false, waveSeconds)
            };
        }

        /// Guests the building serves during the arrival window: seats × speed × time, rounded down.
        public static int PerWave(int seats, ServiceRules service, bool staffed, double waveSeconds)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            return (int)Math.Floor(seats * service.ProgressPerSecond(staffed) * Math.Max(0.0, waveSeconds) + 1e-9);
        }
    }
}
