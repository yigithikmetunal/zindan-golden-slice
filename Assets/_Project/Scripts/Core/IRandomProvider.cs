using System;
using System.Collections.Generic;

namespace Zindan.Core
{
    public interface IRandomProvider
    {
        int RollDie(int sides);
        int NextInt(int minInclusive, int maxExclusive);
    }

    public sealed class SystemRandomProvider : IRandomProvider
    {
        private readonly Random _rng;

        public SystemRandomProvider(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public int RollDie(int sides)
        {
            if (sides < 2) return 1;
            return _rng.Next(1, sides + 1);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _rng.Next(minInclusive, maxExclusive);
        }
    }

    public sealed class FixedRandomProvider : IRandomProvider
    {
        private readonly Queue<int> _values;
        private readonly int _fallback;

        public FixedRandomProvider(params int[] values)
        {
            _fallback = 1;
            _values = new Queue<int>(values ?? Array.Empty<int>());
        }

        private FixedRandomProvider(int fallback, int[] values)
        {
            _fallback = fallback;
            _values = new Queue<int>(values ?? Array.Empty<int>());
        }

        public static FixedRandomProvider WithFallback(int fallback, params int[] values)
        {
            return new FixedRandomProvider(fallback, values);
        }

        public int RollDie(int sides)
        {
            int v = _values.Count > 0 ? _values.Dequeue() : _fallback;
            return Math.Max(1, Math.Min(Math.Max(1, sides), v));
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            int v = _values.Count > 0 ? _values.Dequeue() : minInclusive;
            return Math.Max(minInclusive, Math.Min(maxExclusive - 1, v));
        }
    }
}
