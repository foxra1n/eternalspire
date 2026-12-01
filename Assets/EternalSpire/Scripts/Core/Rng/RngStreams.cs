using System;
using System.Collections.Generic;

namespace EternalSpire.Rng
{
    public enum RngStream
    {
        Map,
        Shuffle,
        Reward,
        Ai,
        Loot
    }

    /// <summary>
    /// SplitMix64-seeded xorshift64* generator. Its whole state is one ulong, so it can be saved
    /// and restored exactly. It derives from System.Random so it can be passed to any code that
    /// takes a System.Random (the map generator, shuffles).
    /// </summary>
    public sealed class SeededRandom : Random
    {
        private ulong state;

        public SeededRandom(ulong seed)
        {
            state = SplitMix(seed);
            if (state == 0)
                state = 0x9E3779B97F4A7C15UL;
        }

        public ulong State
        {
            get => state;
            set => state = value == 0 ? 0x9E3779B97F4A7C15UL : value;
        }

        public ulong NextULong()
        {
            ulong x = state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        protected override double Sample() => (NextULong() >> 11) * (1.0 / 9007199254740992.0);

        public override double NextDouble() => Sample();

        public override int Next() => (int)(NextULong() >> 33);

        public override int Next(int maxValue)
        {
            if (maxValue < 0)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            return maxValue == 0 ? 0 : (int)(NextULong() % (ulong)maxValue);
        }

        public override int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue)
                throw new ArgumentOutOfRangeException(nameof(minValue));
            ulong range = (ulong)((long)maxValue - minValue);
            return range == 0 ? minValue : (int)(minValue + (long)(NextULong() % range));
        }

        public override void NextBytes(byte[] buffer)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = (byte)(NextULong() >> 56);
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        public static ulong SplitMix(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>
    /// Independent seeded streams. Using one stream (for example drawing extra cards) never shifts
    /// another (the map stays the same for the same seed).
    /// </summary>
    public sealed class RngStreams
    {
        private readonly SeededRandom[] streams;

        public int Seed { get; }

        public RngStreams(int seed)
        {
            Seed = seed;
            int count = Enum.GetValues(typeof(RngStream)).Length;
            streams = new SeededRandom[count];
            for (int i = 0; i < count; i++)
                streams[i] = new SeededRandom(DeriveSeed(seed, (RngStream)i));
        }

        public SeededRandom Map => Get(RngStream.Map);
        public SeededRandom Shuffle => Get(RngStream.Shuffle);
        public SeededRandom Reward => Get(RngStream.Reward);
        public SeededRandom Ai => Get(RngStream.Ai);
        public SeededRandom Loot => Get(RngStream.Loot);

        public SeededRandom Get(RngStream stream) => streams[(int)stream];

        /// <summary>A fresh generator for a sub-purpose (e.g. one chapter's map), independent of call order.</summary>
        public SeededRandom Fork(RngStream stream, int salt) =>
            new SeededRandom(SeededRandom.SplitMix(DeriveSeed(Seed, stream) ^ (ulong)(uint)salt * 0xD1B54A32D192ED03UL));

        public static ulong DeriveSeed(int seed, RngStream stream) =>
            SeededRandom.SplitMix(((ulong)(uint)seed << 8) ^ ((ulong)stream + 1) * 0xA24BAED4963EE407UL);

        /// <summary>Snapshot of every stream's state, for saves.</summary>
        public ulong[] CaptureState()
        {
            var result = new ulong[streams.Length];
            for (int i = 0; i < streams.Length; i++)
                result[i] = streams[i].State;
            return result;
        }

        public void RestoreState(ulong[] state)
        {
            if (state == null || state.Length != streams.Length)
                throw new ArgumentException("State length does not match the stream count.", nameof(state));
            for (int i = 0; i < streams.Length; i++)
                streams[i].State = state[i];
        }
    }
}
