using System;

namespace Coophead.Transport
{
    // Durante Goopy se envía el control actual de inmediato, junto con hasta
    // dos controles previos. Cada datagrama es autónomo y se lee en orden.
    internal sealed class RedundantInputPacketCodec
    {
        internal const int MaxFrames = 3;
        private const int HeaderSize = 7;
        internal const byte PacketType = 17;
        private const int FrameSize = InputFramePacketCodec.PacketSize;
        internal const int MaxPacketSize = HeaderSize + MaxFrames * FrameSize;

        private readonly byte[] scratch = new byte[FrameSize];
        private byte[] olderPacket;
        private byte[] previousPacket;
        private InputFrame previous;

        internal void Reset()
        {
            olderPacket = null;
            previousPacket = null;
            previous = default(InputFrame);
        }

        internal byte[] Encode(InputFrame frame)
        {
            var current = InputFramePacketCodec.Encode(frame);
            if (!IsCombatFrame(frame))
            {
                Reset();
                return current;
            }
            if (!Consecutive(previous, frame))
                Reset();

            var packet = current;
            if (previousPacket != null)
            {
                var count = olderPacket == null ? 2 : 3;
                packet = new byte[HeaderSize + count * FrameSize];
                Buffer.BlockCopy(current, 0, packet, 0, 5); // COOP + versión
                packet[5] = PacketType;
                packet[6] = (byte)count;
                if (olderPacket != null)
                    Buffer.BlockCopy(olderPacket, 0, packet, HeaderSize, FrameSize);
                Buffer.BlockCopy(previousPacket, 0, packet,
                    packet.Length - 2 * FrameSize, FrameSize);
                Buffer.BlockCopy(current, 0, packet, packet.Length - FrameSize, FrameSize);
            }
            olderPacket = previousPacket;
            previousPacket = current;
            previous = frame;
            return packet;
        }

        // Validar el lote completo antes de cambiar la época o encolar eventos.
        internal int Decode(byte[] packet, InputFrame[] frames)
        {
            if (packet == null || frames == null || frames.Length < MaxFrames)
                return 0;
            if (packet.Length == FrameSize)
                return InputFramePacketCodec.TryDecode(packet, out frames[0]) ? 1 : 0;
            if (packet.Length < HeaderSize ||
                packet[0] != 'C' || packet[1] != 'O' ||
                packet[2] != 'O' || packet[3] != 'P' ||
                packet[4] != InputFramePacketCodec.ProtocolVersion ||
                packet[5] != PacketType)
                return 0;
            var count = packet[6];
            if (count < 2 || count > MaxFrames ||
                packet.Length != HeaderSize + count * FrameSize)
                return 0;
            for (var i = 0; i < count; i++)
            {
                Buffer.BlockCopy(packet, HeaderSize + i * FrameSize, scratch, 0, FrameSize);
                if (!InputFramePacketCodec.TryDecode(scratch, out frames[i]) ||
                    !IsCombatFrame(frames[i]) ||
                    (i != 0 && !Consecutive(frames[i - 1], frames[i])))
                    return 0;
            }
            return count;
        }

        private static bool IsCombatFrame(InputFrame frame)
        {
            return frame.GoopyTransitionId != 0 && frame.InputSessionNonce != 0 &&
                frame.Tick != 0 && frame.Flags == InputFrameFlags.None &&
                frame.ReadyTransitionId == 0;
        }

        private static bool Consecutive(InputFrame first, InputFrame second)
        {
            return first.InputSessionNonce == second.InputSessionNonce &&
                first.GoopyTransitionId == second.GoopyTransitionId &&
                unchecked(first.Tick + 1u) == second.Tick;
        }
    }
}
