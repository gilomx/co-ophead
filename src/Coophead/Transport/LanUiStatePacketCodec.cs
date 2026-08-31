using System;
using System.Collections.Generic;
using System.Text;

namespace Coophead.Transport
{
    internal static class LanUiStatePacketCodec
    {
        public const byte PacketType = 15;
        public const int FixedHeaderSize = 61;
        public const int MaxTextBytes = 600;
        public const int MaxChoices = 8;
        public const int MaxChoiceBytes = 86;
        public const int MaxPacketSize = FixedHeaderSize + MaxTextBytes +
            MaxChoices * (1 + MaxChoiceBytes);

        private const UiStateFlags AllFlags =
            UiStateFlags.Open | UiStateFlags.Loading | UiStateFlags.Waiting |
            UiStateFlags.HasSelection | UiStateFlags.TailOnLeft |
            UiStateFlags.ExpandRight | UiStateFlags.HideTail;
        private static readonly Encoding StrictUtf8 =
            new UTF8Encoding(false, true);

        public static byte[] Encode(UiStateSnapshot state)
        {
            ValidateState(state);
            byte[] textBytes;
            var choiceBytes = new List<byte[]>();
            try
            {
                textBytes = StrictUtf8.GetBytes(state.Text ?? string.Empty);
                if (textBytes.Length > MaxTextBytes)
                    throw new ArgumentException("El texto UI excede el límite UTF-8.", "state");

                var choices = state.Choices ?? new string[0];
                if (choices.Length > MaxChoices)
                    throw new ArgumentException("El UI excede el máximo de opciones.", "state");
                for (var i = 0; i < choices.Length; i++)
                {
                    var encoded = StrictUtf8.GetBytes(choices[i] ?? string.Empty);
                    if (encoded.Length > MaxChoiceBytes)
                        throw new ArgumentException("Una opción UI excede el límite UTF-8.", "state");
                    choiceBytes.Add(encoded);
                }
            }
            catch (EncoderFallbackException ex)
            {
                throw new ArgumentException("El UI contiene UTF-16 inválido.", "state", ex);
            }

            var length = FixedHeaderSize + textBytes.Length;
            for (var i = 0; i < choiceBytes.Count; i++)
                length += 1 + choiceBytes[i].Length;
            if (length > MaxPacketSize || length > 1400)
                throw new ArgumentException("El paquete UI excede el datagrama permitido.", "state");

            var packet = new byte[length];
            packet[0] = (byte)'C';
            packet[1] = (byte)'O';
            packet[2] = (byte)'O';
            packet[3] = (byte)'P';
            packet[4] = InputFramePacketCodec.ProtocolVersion;
            packet[5] = PacketType;
            WriteUInt32(packet, 6, state.Sequence);
            WriteUInt32(packet, 10, state.StateSessionNonce);
            WriteUInt32(packet, 14, state.SceneEpoch);
            WriteUInt32(packet, 18, state.SceneHash);
            packet[22] = (byte)state.Kind;
            packet[23] = (byte)state.Flags;
            packet[24] = state.Owner;
            packet[25] = state.Variant;
            WriteInt16(packet, 26, state.Selection);
            WriteUInt32(packet, 28, unchecked((uint)state.SubjectId));
            WriteUInt32(packet, 32, unchecked((uint)state.StepId));
            WriteUInt32(packet, 36, state.AuxMask);
            WriteSingle(packet, 40, state.BaseX);
            WriteSingle(packet, 44, state.BaseY);
            WriteSingle(packet, 48, state.PanX);
            WriteSingle(packet, 52, state.PanY);
            WriteInt16(packet, 56, state.MaxLines);
            WriteUInt16(packet, 58, (ushort)textBytes.Length);
            packet[60] = (byte)choiceBytes.Count;

            var offset = FixedHeaderSize;
            Buffer.BlockCopy(textBytes, 0, packet, offset, textBytes.Length);
            offset += textBytes.Length;
            for (var i = 0; i < choiceBytes.Count; i++)
            {
                packet[offset++] = (byte)choiceBytes[i].Length;
                Buffer.BlockCopy(choiceBytes[i], 0, packet, offset,
                    choiceBytes[i].Length);
                offset += choiceBytes[i].Length;
            }
            return packet;
        }

        public static bool TryDecode(byte[] packet, out UiStateSnapshot state)
        {
            state = default(UiStateSnapshot);
            if (packet == null || packet.Length < FixedHeaderSize ||
                packet.Length > MaxPacketSize || packet.Length > 1400)
                return false;
            if (packet[0] != 'C' || packet[1] != 'O' ||
                packet[2] != 'O' || packet[3] != 'P' ||
                packet[4] != InputFramePacketCodec.ProtocolVersion ||
                packet[5] != PacketType)
                return false;

            state.Sequence = ReadUInt32(packet, 6);
            state.StateSessionNonce = ReadUInt32(packet, 10);
            state.SceneEpoch = ReadUInt32(packet, 14);
            state.SceneHash = ReadUInt32(packet, 18);
            state.Kind = (UiStateKind)packet[22];
            state.Flags = (UiStateFlags)packet[23];
            state.Owner = packet[24];
            state.Variant = packet[25];
            state.Selection = ReadInt16(packet, 26);
            state.SubjectId = unchecked((int)ReadUInt32(packet, 28));
            state.StepId = unchecked((int)ReadUInt32(packet, 32));
            state.AuxMask = ReadUInt32(packet, 36);
            state.BaseX = ReadSingle(packet, 40);
            state.BaseY = ReadSingle(packet, 44);
            state.PanX = ReadSingle(packet, 48);
            state.PanY = ReadSingle(packet, 52);
            state.MaxLines = ReadInt16(packet, 56);

            if (!IsValidState(state))
            {
                state = default(UiStateSnapshot);
                return false;
            }

            var textLength = ReadUInt16(packet, 58);
            var choiceCount = packet[60];
            if (textLength > MaxTextBytes || choiceCount > MaxChoices ||
                FixedHeaderSize + textLength > packet.Length)
            {
                state = default(UiStateSnapshot);
                return false;
            }

            try
            {
                var offset = FixedHeaderSize;
                state.Text = StrictUtf8.GetString(packet, offset, textLength);
                offset += textLength;
                state.Choices = new string[choiceCount];
                for (var i = 0; i < choiceCount; i++)
                {
                    if (offset >= packet.Length)
                    {
                        state = default(UiStateSnapshot);
                        return false;
                    }
                    var choiceLength = packet[offset++];
                    if (choiceLength > MaxChoiceBytes ||
                        offset + choiceLength > packet.Length)
                    {
                        state = default(UiStateSnapshot);
                        return false;
                    }
                    state.Choices[i] = StrictUtf8.GetString(packet, offset,
                        choiceLength);
                    offset += choiceLength;
                }
                if (offset != packet.Length)
                {
                    state = default(UiStateSnapshot);
                    return false;
                }
                return true;
            }
            catch (DecoderFallbackException)
            {
                state = default(UiStateSnapshot);
                return false;
            }
        }

        private static void ValidateState(UiStateSnapshot state)
        {
            if (!IsValidState(state))
                throw new ArgumentException("Estado UI inválido.", "state");
        }

        private static bool IsValidState(UiStateSnapshot state)
        {
            return state.Sequence != 0 && state.StateSessionNonce != 0 &&
                state.SceneHash != 0 && state.Kind >= UiStateKind.None &&
                state.Kind <= UiStateKind.Pause &&
                (state.Flags & ~AllFlags) == 0 &&
                IsFinite(state.BaseX) && IsFinite(state.BaseY) &&
                IsFinite(state.PanX) && IsFinite(state.PanY);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void WriteUInt16(byte[] buffer, int offset, ushort value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
        }

        private static ushort ReadUInt16(byte[] buffer, int offset)
        {
            return (ushort)(buffer[offset] | buffer[offset + 1] << 8);
        }

        private static void WriteInt16(byte[] buffer, int offset, short value)
        {
            WriteUInt16(buffer, offset, unchecked((ushort)value));
        }

        private static short ReadInt16(byte[] buffer, int offset)
        {
            return unchecked((short)ReadUInt16(buffer, offset));
        }

        private static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        private static uint ReadUInt32(byte[] buffer, int offset)
        {
            return (uint)(buffer[offset] | buffer[offset + 1] << 8 |
                buffer[offset + 2] << 16 | buffer[offset + 3] << 24);
        }

        private static void WriteSingle(byte[] buffer, int offset, float value)
        {
            var bytes = BitConverter.GetBytes(value);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            Buffer.BlockCopy(bytes, 0, buffer, offset, 4);
        }

        private static float ReadSingle(byte[] buffer, int offset)
        {
            var bytes = new byte[4];
            Buffer.BlockCopy(buffer, offset, bytes, 0, 4);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            return BitConverter.ToSingle(bytes, 0);
        }
    }
}
