using System;

namespace Coophead.Transport
{
    [Flags]
    internal enum PlayerStateFlags : byte
    {
        None = 0,
        GameplayStarted = 1 << 0,
    }

    [Flags]
    internal enum PlayerMotionFlags : byte
    {
        None = 0,
        Dashing = 1 << 0,
        Hit = 1 << 1,
        UsingSuperOrEx = 1 << 2,
        Reviving = 1 << 3,
    }

    internal struct PlayerStateSnapshot
    {
        public uint Tick;
        public uint TransitionId;
        public byte PresentMask;
        public byte DeadMask;
        public float PlayerOneX;
        public float PlayerOneY;
        public float PlayerTwoX;
        public float PlayerTwoY;
        public byte PlayerOneHealth;
        public byte PlayerTwoHealth;
        public byte PlayerOneHealthMax;
        public byte PlayerTwoHealthMax;
        public float PlayerOneSuperMeter;
        public float PlayerTwoSuperMeter;
        public sbyte PlayerOneMapHorizontal;
        public sbyte PlayerOneMapVertical;
        public PlayerStateFlags Flags;
        public InputButtons PlayerOneHeld;
        public InputButtons PlayerOnePressed;
        public InputButtons PlayerOneReleased;
        public PlayerMotionFlags PlayerOneMotionFlags;
        public PlayerMotionFlags PlayerTwoMotionFlags;
        public sbyte PlayerTwoHitDirection;
        public uint PlayerOneSuperActionSequence;
        public uint PlayerTwoSuperActionSequence;
        public uint StateSessionNonce;
        // Último control de P2 aplicado por la física del host y sesión de origen.
        // Ambos a cero si aún no se ha aplicado ningún control de Goopy.
        public uint PlayerTwoAppliedInputTick;
        public uint PlayerTwoInputSessionNonce;
    }
}
