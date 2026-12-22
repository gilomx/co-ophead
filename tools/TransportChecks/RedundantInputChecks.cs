using System.Net;
using System.Net.Sockets;
using Coophead;
using Coophead.Transport;

internal static class RedundantInputChecks
{
    public static void Run(UiStateSnapshot maxUi)
    {
        CheckBoundaries();
        CheckPacketLoss(maxUi);
        Console.WriteLine("UDP: UI máxima, controles redundantes, pérdida, duplicados y reinicio OK");
    }

    private static InputFrame Sample(uint tick, uint nonce = 42, uint transition = 5) =>
        new InputFrame
        {
            Tick = tick,
            InputSessionNonce = nonce,
            GoopyTransitionId = transition,
            PredictedX = tick,
            PredictedY = -20,
            Held = tick == 2 ? InputButtons.Jump : InputButtons.None,
            Pressed = tick == 3 ? InputButtons.Dash : InputButtons.None,
        };

    private static void CheckBoundaries()
    {
        var codec = new RedundantInputPacketCodec();
        var frames = new InputFrame[RedundantInputPacketCodec.MaxFrames];
        int Count(InputFrame frame) => codec.Decode(codec.Encode(frame), frames);
        Assert(Count(Sample(1)) == 1 && Count(Sample(2)) == 2, "Inicio del historial.");
        var packet = codec.Encode(Sample(3));
        Assert(codec.Decode(packet, frames) == 3 && frames[0].Tick == 1 && frames[2].Tick == 3,
            "Orden del historial de Goopy.");
        Assert(codec.Decode(packet[..^1], frames) == 0, "Se aceptó un lote truncado.");
        foreach (var invalid in new[] { Sample(2, 99), Sample(2, 42, 3), Sample(1) })
        {
            var copy = (byte[])packet.Clone();
            var frame = InputFramePacketCodec.Encode(invalid);
            frame.CopyTo(copy, copy.Length - 2 * frame.Length);
            Assert(codec.Decode(copy, frames) == 0, "Se aceptó una mezcla de épocas, escenas o ticks.");
        }
        Assert(Count(Sample(4, 43)) == 1 && Count(Sample(5, 43, 6)) == 1 &&
            Count(Sample(8, 43, 6)) == 1, "El historial cruzó una época, escena o salto de tick.");
        var paused = Sample(9, 43, 6);
        paused.Flags = InputFrameFlags.WaitingForHost;
        Assert(Count(paused) == 1 && Count(Sample(10, 43, 6)) == 1,
            "El historial cruzó una pausa.");
        Assert(Count(new InputFrame { Tick = 11, InputSessionNonce = 43 }) == 1 &&
            Count(new InputFrame { Tick = 12, InputSessionNonce = 43 }) == 1,
            "Se añadió historial fuera de Goopy.");
    }

    private static Socket BoundSocket()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        socket.Blocking = false;
        return socket;
    }

    private static void CheckPacketLoss(UiStateSnapshot maxUi)
    {
        using var hostSocket = BoundSocket();
        using var guestSocket = BoundSocket();
        var hostAddress = (IPEndPoint)hostSocket.LocalEndPoint;
        using var host = UdpInputTransport.CreatePeer(hostSocket, true,
            (IPEndPoint)guestSocket.LocalEndPoint, 123);
        using var guest = UdpInputTransport.CreatePeer(guestSocket, false, hostAddress, 123);
        for (var i = 0; i < 200 && (host.PingMilliseconds < 0 || guest.PingMilliseconds < 0); i++)
        {
            guest.Update();
            host.Update();
            Thread.Sleep(2);
        }
        Assert(guest.IsConnected && host.IsConnected, "Falló el handshake P2P local.");

        byte[] SendMenu(uint session)
        {
            maxUi.StateSessionNonce = session;
            maxUi.Sequence = 0;
            maxUi.Sequence = host.SendUiState(maxUi);
            host.Update();
            var packet = LanUiStatePacketCodec.Encode(maxUi);
            Assert(packet.Length == 1357, "Falta la UI de tamaño máximo.");
            return packet;
        }

        void ReceiveMenu()
        {
            for (var i = 0; i < 100; i++)
            {
                host.Update();
                guest.Update();
                if (guest.TryReceiveUiState(out var ui))
                {
                    Assert(ui.Sequence == maxUi.Sequence && ui.SameAs(maxUi),
                        "Se recuperó la UI de otra sesión.");
                    host.Update();
                    return;
                }
                Thread.Sleep(2);
            }
            throw new Exception("La UI máxima no llegó junto con los controles redundantes.");
        }

        InputFrame Receive(uint expected)
        {
            for (var i = 0; i < 100; i++)
            {
                host.Update();
                if (host.TryReceive(0, out var frame))
                {
                    Assert(frame.Tick == expected, $"Se esperaba el tick {expected} y llegó {frame.Tick}.");
                    return frame;
                }
                Thread.Sleep(2);
            }
            throw new Exception($"Faltó el tick {expected} después de la pérdida.");
        }

        guest.Send(Sample(1));
        Receive(1);
        // Sacar dos paquetes del socket antes del Update y reinyectarlos tarde.
        var delayed = new List<byte[]>();
        for (uint tick = 2; tick <= 3; tick++)
        {
            guest.Send(Sample(tick));
            Assert(hostSocket.Poll(500000, SelectMode.SelectRead), "No se pudo retener el paquete.");
            var packet = new byte[RedundantInputPacketCodec.MaxPacketSize];
            EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            var size = hostSocket.ReceiveFrom(packet, ref sender);
            delayed.Add(packet[..size]);
        }
        var oldMenu = SendMenu(100);
        guest.Send(Sample(4));
        var jump = Receive(2);
        var dash = Receive(3);
        Receive(4);
        ReceiveMenu();
        Assert(jump.HasPressed(InputButtons.Jump) && jump.PredictedX == 2 &&
            dash.HasReleased(InputButtons.Jump) && dash.HasPressed(InputButtons.Dash),
            "Se perdieron el salto, su liberación, el dash o la posición.");
        Assert(host.RecoveredInputFrames == 2 && host.MaxInputTickGap == 2 &&
            host.EstimatedPacketLossPercent == 50, "La recuperación ocultó la pérdida de red.");
        guestSocket.SendTo(delayed[1], hostAddress);
        guestSocket.SendTo(delayed[0], hostAddress);
        guest.Send(Sample(5));
        Receive(5);
        Assert(!host.TryReceive(0, out _) && host.RecoveredInputFrames == 2,
            "Los paquetes atrasados duplicaron el movimiento.");
        host.Reset();
        guest.Reset();
        void SendLatePackets()
        {
            guestSocket.SendTo(delayed[1], hostAddress);
            hostSocket.SendTo(oldMenu, guestSocket.LocalEndPoint);
            for (var i = 0; i < 10; i++)
            {
                host.Update();
                guest.Update();
                Thread.Sleep(2);
            }
            Assert(!host.TryReceive(0, out _) && !guest.TryReceiveUiState(out _),
                "Reapareció una acción o un menú de la sesión anterior.");
        }
        SendLatePackets();
        guest.Send(Sample(1, 88));
        Receive(1);
        SendMenu(101);
        guest.Send(Sample(2, 88));
        Assert(Receive(2).InputSessionNonce == 88 && host.RecoveredInputFrames == 0 &&
            host.MaxInputTickGap == 0, "Un paquete retrasado reactivó la época anterior.");
        ReceiveMenu();
        SendLatePackets();
        guest.Send(Sample(3, 88));
        Assert(Receive(3).InputSessionNonce == 88, "El reinicio descartó el control nuevo.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }
}
