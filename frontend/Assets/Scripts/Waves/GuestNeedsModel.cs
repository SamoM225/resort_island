using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    /// One built building as the Guest needs panel sees it.
    public sealed class NeedBuilding
    {
        public NeedBuilding(string buildingId, string needId, int level, int seats, bool staffed)
        {
            BuildingId = buildingId;
            NeedId = needId;
            Level = level;
            Seats = seats;
            Staffed = staffed;
        }

        public string BuildingId { get; }
        public string NeedId { get; }
        public int Level { get; }
        public int Seats { get; }
        public bool Staffed { get; }
    }

    public enum NeedChip
    {
        None,
        Satisfied,
        Ok,
        Bottleneck,
        Recovering
    }

    /// One row of the Guest needs panel: a need that has at least one built building.
    public sealed class GuestNeedRow
    {
        public string NeedId { get; internal set; }
        public string Name { get; internal set; }
        public NeedChip Chip { get; internal set; }
        public string Detail { get; internal set; }
        public int Waiting { get; internal set; }
        /// How much the queue grew lately (0 = not growing).
        public int Growth { get; internal set; }
        public int Served { get; internal set; }
        public int Total { get; internal set; }
        public float Progress => Total > 0 ? Math.Min(1f, Math.Max(0f, Served / (float)Total)) : 0f;
        /// Orange row: the need is a bottleneck.
        public bool Warning => Chip == NeedChip.Bottleneck;
        /// Index (into the buildings given to the model) of the first building without a worker; -1 = all staffed.
        public int EmptyBuilding { get; internal set; } = -1;
        /// Index of the first building with a worker; -1 = none.
        public int StaffedBuilding { get; internal set; } = -1;

        public string WaitingText => Growth > 0 ? $"{Waiting} waiting (+{Growth})" : $"{Waiting} waiting";
        public string ServedText => $"{Served}/{Total} served";
    }

    public sealed class GuestNeedsSummary
    {
        public IReadOnlyList<GuestNeedRow> Rows { get; internal set; }
        public string Subtitle { get; internal set; }
        public string Badge { get; internal set; }
        /// The collapsed tab shows a red "!": a bottleneck, or guests waiting at a building without a worker.
        public bool Attention { get; internal set; }
    }

    /// Builds the Guest needs panel rows. Only needs with a built building are shown, so the panel
    /// lists just what the player has already unlocked.
    public static class GuestNeedsModel
    {
        public static GuestNeedsSummary Build(
            IReadOnlyList<NeedBuilding> buildings,
            IReadOnlyList<NeedRowState> waveRows,
            bool waveRunning,
            int workers,
            double emptySpeed,
            Func<string, int> growth = null,
            int nextWaveGuests = -1)
        {
            buildings = buildings ?? Array.Empty<NeedBuilding>();
            var waveByNeed = new Dictionary<string, NeedRowState>();
            if (waveRows != null)
                foreach (NeedRowState row in waveRows)
                    if (row != null && row.NeedId != null && !waveByNeed.ContainsKey(row.NeedId))
                        waveByNeed[row.NeedId] = row;

            var rows = new List<GuestNeedRow>();
            var order = new List<string>();
            foreach (NeedBuilding building in buildings)
                if (building != null && !string.IsNullOrEmpty(building.NeedId) && !order.Contains(building.NeedId))
                    order.Add(building.NeedId);

            foreach (string needId in order)
            {
                var row = new GuestNeedRow { NeedId = needId, Name = NeedName(needId) };
                var serving = new List<int>();
                for (int i = 0; i < buildings.Count; i++)
                    if (buildings[i] != null && buildings[i].NeedId == needId) serving.Add(i);

                foreach (int index in serving)
                {
                    if (buildings[index].Staffed) { if (row.StaffedBuilding < 0) row.StaffedBuilding = index; }
                    else if (row.EmptyBuilding < 0) row.EmptyBuilding = index;
                }
                row.Detail = Detail(serving.Select(index => buildings[index]).ToList(), emptySpeed);

                if (waveByNeed.TryGetValue(needId, out NeedRowState wave))
                {
                    row.Served = wave.Served;
                    row.Total = wave.Total;
                    row.Waiting = Math.Max(0, wave.Queue);
                    if (waveRunning) row.Chip = ChipFor(wave.State);
                }
                row.Growth = waveRunning && growth != null ? Math.Max(0, growth(needId)) : 0;
                rows.Add(row);
            }

            return new GuestNeedsSummary
            {
                Rows = rows,
                Subtitle = Subtitle(rows, waveRunning, nextWaveGuests),
                Badge = $"{Math.Max(0, workers)} / {buildings.Count(building => building != null)}",
                Attention = rows.Any(row => row.Warning || (row.EmptyBuilding >= 0 && row.Waiting > 0))
            };
        }

        public static NeedChip ChipFor(NeedState? state)
        {
            switch (state)
            {
                case NeedState.Satisfied: return NeedChip.Satisfied;
                case NeedState.Ok: return NeedChip.Ok;
                case NeedState.Bottleneck: return NeedChip.Bottleneck;
                case NeedState.Recovering: return NeedChip.Recovering;
                default: return NeedChip.None;
            }
        }

        public static string ChipText(NeedChip chip)
        {
            switch (chip)
            {
                case NeedChip.Satisfied: return "SATISFIED";
                case NeedChip.Ok: return "OK";
                case NeedChip.Bottleneck: return "BOTTLENECK";
                case NeedChip.Recovering: return "RECOVERING";
                default: return string.Empty;
            }
        }

        /// "Reception · Lv1 · 3 seats · full speed"; with more buildings "Beach Bar ×2 · 6 seats · 1/2 staffed".
        public static string Detail(IReadOnlyList<NeedBuilding> serving, double emptySpeed)
        {
            if (serving == null || serving.Count == 0) return string.Empty;
            NeedBuilding first = serving[0];
            string name = BuildingName(first.BuildingId);
            if (serving.Count == 1)
                return $"{name} · Lv{first.Level} · {Seats(first.Seats)} · {(first.Staffed ? "full speed" : SpeedText(emptySpeed))}";

            int staffed = serving.Count(building => building.Staffed);
            return $"{name} ×{serving.Count} · {Seats(serving.Sum(building => building.Seats))} · {staffed}/{serving.Count} staffed";
        }

        /// Speed of a building without a worker, as a share of the staffed speed: "1/3 speed", "45% speed".
        public static string SpeedText(double ratio)
        {
            if (double.IsNaN(ratio) || ratio <= 0) return "stopped";
            if (ratio >= 0.995) return "full speed";
            for (int denominator = 2; denominator <= 5; denominator++)
                for (int numerator = 1; numerator < denominator; numerator++)
                    if (Math.Abs(ratio - numerator / (double)denominator) < 0.015)
                        return $"{numerator}/{denominator} speed";
            return $"{Math.Round(ratio * 100)}% speed";
        }

        /// <param name="nextWaveGuests">Guests of the next wave (WavePlan.Guests), as the forecast card shows them;
        /// below 0 when unknown, then the wave's needs are counted instead.</param>
        public static string Subtitle(IReadOnlyList<GuestNeedRow> rows, bool waveRunning, int nextWaveGuests = -1)
        {
            rows = rows ?? Array.Empty<GuestNeedRow>();
            GuestNeedRow needsWorker = rows.Where(row => row.EmptyBuilding >= 0)
                .OrderByDescending(row => row.Warning)
                .ThenByDescending(row => row.Waiting)
                .FirstOrDefault();
            string hint = needsWorker != null ? $" · {needsWorker.Name} needs a worker" : string.Empty;

            if (!waveRunning)
            {
                int guests = nextWaveGuests >= 0 ? nextWaveGuests : rows.Sum(row => row.Total);
                return (guests > 0 ? $"Next wave: {guests} {Plural(guests, "guest")}" : "No wave planned") + hint;
            }

            int waiting = rows.Sum(row => row.Waiting);
            if (needsWorker == null)
            {
                GuestNeedRow bottleneck = rows.Where(row => row.Warning).OrderByDescending(row => row.Waiting).FirstOrDefault();
                if (bottleneck != null) hint = $" · {bottleneck.Name} is a bottleneck";
            }
            return (waiting > 0 ? $"{waiting} {Plural(waiting, "guest")} waiting" : "No guests waiting") + hint;
        }

        public static string NeedName(string needId)
        {
            switch (needId)
            {
                case "rooms": return "Rooms";
                case "food": return "Food";
                case "drinks": return "Drinks";
                case "relax": return "Relax";
                case "ocean_view": return "Ocean View";
                default: return TitleCase(needId);
            }
        }

        public static string BuildingName(string buildingId)
        {
            switch (buildingId)
            {
                case "reception": return "Reception";
                case "restaurant": return "Restaurant";
                case "beachbar": return "Beach Bar";
                case "pool": return "Pool";
                case "bungalows": return "Bungalows";
                default: return TitleCase(buildingId);
            }
        }

        /// "0:51" for 51 s; a started second counts as a whole one.
        public static string Clock(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            int total = (int)Math.Ceiling(seconds - 1e-6);
            return $"{total / 60}:{total % 60:00}";
        }

        private static string Seats(int seats) => $"{seats} {Plural(seats, "seat")}";

        private static string Plural(int count, string word) => count == 1 ? word : word + "s";

        private static string TitleCase(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            string[] words = id.Split(new[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", words.Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
        }
    }

    /// The "(+2)" next to the queue: how much a need's queue grew within the last few seconds.
    public sealed class QueueTrend
    {
        private readonly double window;
        private readonly Dictionary<string, Queue<(double At, int Queue)>> samples = new Dictionary<string, Queue<(double, int)>>();

        public QueueTrend(double windowSeconds = 5.0)
        {
            if (windowSeconds <= 0 || double.IsNaN(windowSeconds))
                throw new ArgumentOutOfRangeException(nameof(windowSeconds), "The window must be above 0.");
            window = windowSeconds;
        }

        public void Sample(string needId, double time, int queue)
        {
            if (needId == null) return;
            if (!samples.TryGetValue(needId, out var list))
                samples[needId] = list = new Queue<(double, int)>();
            list.Enqueue((time, queue));
            while (list.Count > 1 && list.Peek().At < time - window)
                list.Dequeue();
        }

        public int Growth(string needId)
        {
            if (needId == null || !samples.TryGetValue(needId, out var list) || list.Count == 0) return 0;
            int oldest = list.Peek().Queue;
            int newest = list.Last().Queue;
            return Math.Max(0, newest - oldest);
        }

        public void Clear() => samples.Clear();
    }
}
