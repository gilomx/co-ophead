using Coophead;
using Coophead.Transport;

internal static class PredictionPacketChecks
{
    internal static void Run()
    {
        var input = new InputFrame
        {
            Tick = 0x81234567,
            InputSessionNonce = 0x89ABCDEF,
            GoopyTransitionId = 3,
            GoopyTimeMs = 23456567,
            PredictedX = -432.25f,
            PredictedY = 135.5f,
            PredictedMotion = InputFrame.PredictedDashing,
            Held = InputButtons.Jump,
            PlayerTwoSuperRequestSequence = 9,
        };
        var packet = InputFramePacketCodec.Encode(input);
        Check(InputFramePacketCodec.TryDecode(packet, out var decoded) &&
            decoded.Tick == input.Tick &&
            decoded.InputSessionNonce == input.InputSessionNonce &&
            decoded.GoopyTransitionId == input.GoopyTransitionId &&
            decoded.GoopyTimeMs == input.GoopyTimeMs &&
            decoded.PredictedX == input.PredictedX &&
            decoded.PredictedY == input.PredictedY &&
            decoded.PredictedMotion == input.PredictedMotion &&
            decoded.Held == input.Held &&
            decoded.PlayerTwoSuperRequestSequence == input.PlayerTwoSuperRequestSequence,
            "La muestra de Goopy perdió su posición o su control de origen.");
        Check(!InputFramePacketCodec.TryDecode(packet[..58], out _),
            "Se aceptó un control sin el bloque de predicción.");
        foreach (var badValue in new[] { float.NaN, float.PositiveInfinity,
            float.NegativeInfinity, 8193f, -8193f })
        {
            var bad = input;
            bad.PredictedX = badValue;
            Reject(bad, "X inválida");
            bad = input;
            bad.PredictedY = badValue;
            Reject(bad, "Y inválida");
        }
        var invalid = input;
        invalid.PredictedMotion = 0x10;
        Reject(invalid, "movimiento desconocido");
        invalid = input;
        invalid.GoopyTransitionId = 0;
        Reject(invalid, "predicción sin transición");
        invalid = input;
        invalid.InputSessionNonce = 0;
        Reject(invalid, "predicción sin sesión");
        invalid = input;
        invalid.Tick = 0;
        Reject(invalid, "predicción sin tick");

        var snapshot = new PlayerStateSnapshot
        {
            Tick = 234,
            StateSessionNonce = 0x11111111,
            PresentMask = 3,
            PlayerOneHealthMax = 3,
            PlayerTwoHealthMax = 5,
            TransitionId = input.GoopyTransitionId,
            PlayerTwoAppliedInputTick = input.Tick,
            PlayerTwoInputSessionNonce = input.InputSessionNonce,
        };
        var statePacket = LanPlayerStatePacketCodec.Encode(snapshot);
        Check(LanPlayerStatePacketCodec.TryDecode(statePacket, out var state) &&
            state.Tick == snapshot.Tick &&
            state.StateSessionNonce == snapshot.StateSessionNonce &&
            state.PlayerOneHealthMax == 3 && state.PlayerTwoHealthMax == 5 &&
            state.TransitionId == input.GoopyTransitionId &&
            state.PlayerTwoAppliedInputTick == input.Tick &&
            state.PlayerTwoInputSessionNonce == input.InputSessionNonce,
            "El estado del host perdió la confirmación del control o mezcló sesiones.");
        Check(!LanPlayerStatePacketCodec.TryDecode(statePacket[..74], out _),
            "Se aceptó un estado sin el bloque de confirmación.");
        var incomplete = snapshot;
        incomplete.PlayerTwoInputSessionNonce = 0;
        Check(!LanPlayerStatePacketCodec.TryDecode(
            LanPlayerStatePacketCodec.Encode(incomplete), out _),
            "Se aceptó un tick confirmado sin sesión de P2.");
        incomplete = snapshot;
        incomplete.PlayerTwoAppliedInputTick = 0;
        Check(!LanPlayerStatePacketCodec.TryDecode(
            LanPlayerStatePacketCodec.Encode(incomplete), out _),
            "Se aceptó una sesión confirmada sin tick de P2.");
    }

    private static void Reject(InputFrame input, string reason)
    {
        Check(!InputFramePacketCodec.TryDecode(InputFramePacketCodec.Encode(input), out _),
            "Se aceptó un control de Goopy con " + reason + ".");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
