using System;

namespace ResortIsland.Waves
{
    public sealed class RushTarget : IEquatable<RushTarget>
    {
        public RushTarget(string needId, int index)
        {
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("A rush needs a building that serves a need.", nameof(needId));
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "A building index cannot be negative.");

            NeedId = needId;
            Index = index;
        }

        public string NeedId { get; }
        public int Index { get; }

        public bool Equals(RushTarget other) => other != null && NeedId == other.NeedId && Index == other.Index;

        public override bool Equals(object obj) => Equals(obj as RushTarget);

        public override int GetHashCode() => unchecked((NeedId.GetHashCode() * 397) ^ Index);
    }
}
