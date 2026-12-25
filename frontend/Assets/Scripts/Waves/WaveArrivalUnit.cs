using System;
using System.Globalization;

namespace ResortIsland.Waves
{
    /// One scheduled unit from a wave plan, with identity stable across repeated delivery.
    public sealed class WaveArrivalUnit : IEquatable<WaveArrivalUnit>
    {
        public const int AnyBuilding = -1;

        public WaveArrivalUnit(int wave, int unitIndex, string needId, int buildingIndex = AnyBuilding)
        {
            if (wave < 1)
                throw new ArgumentOutOfRangeException(nameof(wave), "A wave number must be positive.");
            if (unitIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(unitIndex), "A unit index cannot be negative.");
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("An arrival unit needs a need id.", nameof(needId));
            if (buildingIndex < AnyBuilding)
                throw new ArgumentOutOfRangeException(nameof(buildingIndex), "A building index cannot be negative.");

            Wave = wave;
            UnitIndex = unitIndex;
            NeedId = needId;
            BuildingIndex = buildingIndex;
            Id = wave.ToString(CultureInfo.InvariantCulture) + ":" + unitIndex.ToString(CultureInfo.InvariantCulture);
        }

        public int Wave { get; }
        /// Zero-based index among the units expanded from this wave's plan.
        public int UnitIndex { get; }
        public string NeedId { get; }
        public int BuildingIndex { get; }
        /// Stable, culture-independent identity for this planned unit.
        public string Id { get; }

        public bool Equals(WaveArrivalUnit other)
            => other != null && Wave == other.Wave && UnitIndex == other.UnitIndex;

        public override bool Equals(object obj) => Equals(obj as WaveArrivalUnit);

        public override int GetHashCode() => unchecked((Wave * 397) ^ UnitIndex);
    }
}
