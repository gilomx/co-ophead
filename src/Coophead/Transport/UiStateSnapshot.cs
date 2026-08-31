using System;
using System.Text;

namespace Coophead.Transport
{
    internal enum UiStateKind : byte
    {
        None = 0,
        MapBasic = 1,
        MapConfirm = 2,
        MapDifficulty = 3,
        Dialogue = 4,
        Pause = 5,
    }

    [Flags]
    internal enum UiStateFlags : byte
    {
        None = 0,
        Open = 1 << 0,
        Loading = 1 << 1,
        Waiting = 1 << 2,
        HasSelection = 1 << 3,
        TailOnLeft = 1 << 4,
        ExpandRight = 1 << 5,
        HideTail = 1 << 6,
    }

    internal struct UiStateSnapshot
    {
        public uint Sequence;
        public uint StateSessionNonce;
        public uint SceneEpoch;
        public uint SceneHash;
        public UiStateKind Kind;
        public UiStateFlags Flags;
        public byte Owner;
        public byte Variant;
        public short Selection;
        public int SubjectId;
        public int StepId;
        public uint AuxMask;
        public float BaseX;
        public float BaseY;
        public float PanX;
        public float PanY;
        public short MaxLines;
        public string Text;
        public string[] Choices;

        public bool SameAs(UiStateSnapshot other)
        {
            if (StateSessionNonce != other.StateSessionNonce ||
                SceneEpoch != other.SceneEpoch || SceneHash != other.SceneHash ||
                Kind != other.Kind || Flags != other.Flags ||
                Owner != other.Owner || Variant != other.Variant ||
                Selection != other.Selection || SubjectId != other.SubjectId ||
                StepId != other.StepId || AuxMask != other.AuxMask ||
                BaseX != other.BaseX || BaseY != other.BaseY ||
                PanX != other.PanX || PanY != other.PanY ||
                MaxLines != other.MaxLines ||
                !string.Equals(Text ?? string.Empty,
                    other.Text ?? string.Empty, StringComparison.Ordinal))
                return false;

            var leftCount = Choices == null ? 0 : Choices.Length;
            var rightCount = other.Choices == null ? 0 : other.Choices.Length;
            if (leftCount != rightCount)
                return false;
            for (var i = 0; i < leftCount; i++)
            {
                if (!string.Equals(Choices[i] ?? string.Empty,
                    other.Choices[i] ?? string.Empty,
                    StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
    }

    internal static class SceneIdentityHash
    {
        private const uint OffsetBasis = 2166136261u;
        private const uint Prime = 16777619u;

        public static uint Compute(string sceneName)
        {
            var bytes = Encoding.UTF8.GetBytes(sceneName ?? string.Empty);
            var hash = OffsetBasis;
            for (var i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash = unchecked(hash * Prime);
            }
            return hash;
        }
    }

    internal static class UiStateSequence
    {
        public static uint Assign(ref uint nextSequence, uint requested)
        {
            if (nextSequence == 0)
                nextSequence = 1;

            if (requested == 0)
            {
                requested = nextSequence;
                nextSequence = Increment(requested);
            }
            else
            {
                var distance = unchecked((int)(requested - nextSequence));
                if (distance >= 0 && distance < int.MaxValue)
                {
                    nextSequence = Increment(requested);
                }
                else
                {
                    requested = nextSequence;
                    nextSequence = Increment(requested);
                }
            }
            return requested;
        }

        private static uint Increment(uint value)
        {
            value++;
            return value == 0 ? 1u : value;
        }
    }
}
