using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace Coophead.Transport
{
    internal sealed class UdpInputTransport : IInputFrameTransport
    {
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ReliableRetryInterval = TimeSpan.FromMilliseconds(300);
        private static readonly TimeSpan GoodbyeRetryInterval = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
        private const int GoodbyeBurstCount = 3;
        private const int GoodbyeMaxAttempts = 6;
        private const string IncompatibleClientStatus = "cliente rechazado: versión incompatible";
        private readonly Socket socket;
        private readonly bool host;
        private readonly EndPoint configuredTarget;
        private readonly uint versionToken;
        private readonly Queue<InputFrame> receivedFrames = new Queue<InputFrame>();
        private readonly Queue<SceneCommand> receivedScenes = new Queue<SceneCommand>();
        private readonly Queue<SessionContext> receivedContexts = new Queue<SessionContext>();
        private readonly Queue<PlayerStateSnapshot> receivedPlayerStates = new Queue<PlayerStateSnapshot>();
        private readonly Queue<BossStateSnapshot> receivedBossStates = new Queue<BossStateSnapshot>();
        private readonly HashSet<uint> retiredInputSessionNonces = new HashSet<uint>();
        private readonly HashSet<uint> retiredStateSessionNonces = new HashSet<uint>();
        private readonly RedundantInputPacketCodec inputCodec = new RedundantInputPacketCodec();
        private readonly InputFrame[] decodedInputs = new InputFrame[RedundantInputPacketCodec.MaxFrames];
        private readonly byte[] receiveBuffer = new byte[2048];
        private EndPoint peer;
        private InputButtons lastReceivedHeld;
        private uint lastReceivedTick;
        private bool hasReceivedTick;
        private uint lastReceivedInputSessionNonce;
        private uint lastReceivedStateSessionNonce;
        private DateTime lastHelloSentUtc;
        private DateTime lastPingSentUtc;
        private DateTime lastPacketReceivedUtc;
        private DateTime lastSceneSentUtc;
        private SceneCommand pendingScene;
        private bool hasPendingScene;
        private uint nextSceneSequence = 1;
        private uint lastReceivedSceneSequence;
        private DateTime lastContextSentUtc;
        private SessionContext pendingContext;
        private bool hasPendingContext;
        private uint nextContextSequence = 1;
        private uint lastReceivedContextSequence;
        private DateTime lastUiStateSentUtc;
        private UiStateSnapshot pendingUiState;
        private bool hasPendingUiState;
        private uint nextUiStateSequence = 1;
        private uint lastReceivedUiStateSequence;
        private UiStateSnapshot receivedUiState;
        private bool hasReceivedUiState;
        private uint lastReceivedPlayerStateTick;
        private uint lastReceivedBossStateTick;
        private long receivedRealtimePackets;
        private long estimatedMissingRealtimePackets;
        private EndPoint terminalPeer;
        private bool terminalDisconnect;
        private bool localDisconnectPending;
        private int goodbyeAttempts;
        private DateTime lastGoodbyeSentUtc;
        private TransportDisconnectReason localDisconnectReason;

        private UdpInputTransport(Socket socket, bool host, EndPoint target,
            string description, uint versionToken)
        {
            this.socket = socket;
            this.host = host;
            configuredTarget = target;
            this.versionToken = versionToken;
            Description = description;
            Status = host ? "esperando cliente" : "buscando host";
            PingMilliseconds = -1;
        }

        public string Description { get; }
        public string Status { get; private set; }
        public bool IsConnected { get; private set; }
        public bool PeerDisconnected { get; private set; }
        public TransportDisconnectReason PeerDisconnectReason { get; private set; }
        public int PingMilliseconds { get; private set; }
        public long RecoveredInputFrames { get; private set; }
        public int MaxInputTickGap { get; private set; }
        public int EstimatedPacketLossPercent
        {
            get
            {
                var total = receivedRealtimePackets + estimatedMissingRealtimePackets;
                if (total <= 0)
                    return -1;
                return (int)Math.Min(100L,
                    estimatedMissingRealtimePackets * 100L / total);
            }
        }

        public static UdpInputTransport CreateHost(int port, uint versionToken)
        {
            return CreateHost(port, versionToken, IPAddress.Any);
        }

        internal static UdpInputTransport CreateHost(int port, uint versionToken, IPAddress bindAddress)
        {
            var socket = CreateSocket();
            socket.Bind(new IPEndPoint(bindAddress, port));
            return new UdpInputTransport(socket, true, null, "LAN host UDP :" + port, versionToken);
        }

        internal static UdpInputTransport CreatePeer(Socket socket, bool host,
            IPEndPoint target, uint versionToken)
        {
            return new UdpInputTransport(socket, host, target,
                (host ? "P2P host UDP -> " : "P2P client UDP -> ") + target, versionToken);
        }

        public static UdpInputTransport CreateClient(string hostAddress, int port, uint versionToken)
        {
            IPAddress address;
            if (!IPAddress.TryParse(hostAddress, out address))
            {
                var addresses = Dns.GetHostAddresses(hostAddress);
                if (addresses.Length == 0)
                    throw new InvalidOperationException("No se pudo resolver el host LAN: " + hostAddress);
                address = addresses[0];
            }
            var socket = CreateSocket();
            var target = new IPEndPoint(address, port);
            return new UdpInputTransport(socket, false, target,
                "LAN client UDP -> " + target, versionToken);
        }

        public void Reset()
        {
            ClearSessionPackets();
            lastReceivedSceneSequence = 0;
            lastReceivedContextSequence = 0;
            terminalPeer = null;
            terminalDisconnect = false;
            localDisconnectPending = false;
            goodbyeAttempts = 0;
            lastGoodbyeSentUtc = DateTime.MinValue;
            localDisconnectReason = TransportDisconnectReason.None;
            PeerDisconnected = false;
            PeerDisconnectReason = TransportDisconnectReason.None;
            DrainSocket();
        }

        public void Update()
        {
            var now = DateTime.UtcNow;
            ReceiveAvailable(now);
            if (terminalDisconnect)
                return;
            if (localDisconnectPending)
            {
                UpdatePendingDisconnect(now);
                if (terminalDisconnect)
                    return;
            }
            if (IsConnected && now - lastPacketReceivedUtc > Timeout)
                Disconnect(host ? "cliente desconectado; esperando" : "timeout; buscando host");
            if (!host && !IsConnected && now - lastHelloSentUtc >= RetryInterval)
            {
                SendControl(LanControlPacketCodec.Hello, versionToken, configuredTarget);
                lastHelloSentUtc = now;
                Status = "buscando host";
            }
            if (host && !IsConnected && configuredTarget != null &&
                now - lastHelloSentUtc >= RetryInterval)
            {
                // Abre el mapeo NAT del host; el invitado enviará Hello simultáneamente.
                SendControl(LanControlPacketCodec.Ping, versionToken, configuredTarget);
                lastHelloSentUtc = now;
                Status = "abriendo ruta P2P";
            }
            if (IsConnected && now - lastPingSentUtc >= RetryInterval)
            {
                SendControl(LanControlPacketCodec.Ping, unchecked((uint)Environment.TickCount), peer);
                lastPingSentUtc = now;
            }
            if (host && IsConnected && hasPendingScene &&
                now - lastSceneSentUtc >= ReliableRetryInterval)
            {
                SendPacket(LanScenePacketCodec.Encode(pendingScene), peer);
                lastSceneSentUtc = now;
            }
            if (host && IsConnected && hasPendingContext &&
                now - lastContextSentUtc >= ReliableRetryInterval)
            {
                SendPacket(LanSessionContextPacketCodec.Encode(pendingContext), peer);
                lastContextSentUtc = now;
            }
            if (host && IsConnected && hasPendingUiState &&
                now - lastUiStateSentUtc >= ReliableRetryInterval)
            {
                SendPacket(LanUiStatePacketCodec.Encode(pendingUiState), peer);
                lastUiStateSentUtc = now;
            }
        }

        public void Send(InputFrame frame)
        {
            if (!host && IsConnected)
                SendPacket(inputCodec.Encode(frame), peer);
        }

        public void RequestDisconnect(TransportDisconnectReason reason)
        {
            if (terminalDisconnect || localDisconnectPending)
                return;

            localDisconnectReason = NormalizeDisconnectReason(reason);
            if (!IsConnected || peer == null)
            {
                terminalDisconnect = true;
                Disconnect("sesión cerrada");
                return;
            }

            localDisconnectPending = true;
            goodbyeAttempts = 0;
            lastGoodbyeSentUtc = DateTime.UtcNow;
            for (var i = 0; i < GoodbyeBurstCount; i++)
            {
                SendControl(LanControlPacketCodec.Goodbye,
                    (uint)localDisconnectReason, peer);
                goodbyeAttempts++;
            }
            Status = "cerrando sesión";
        }

        public bool TryReceive(uint receiverTick, out InputFrame frame)
        {
            if (!host || receivedFrames.Count == 0)
            {
                frame = default(InputFrame);
                return false;
            }
            frame = receivedFrames.Dequeue();
            return true;
        }

        public uint SendScene(SceneCommand command)
        {
            if (!host)
                return 0;
            if (command.Sequence == 0)
                command.Sequence = nextSceneSequence++;
            if (nextSceneSequence == 0)
                nextSceneSequence = 1;
            pendingScene = command;
            hasPendingScene = true;
            lastSceneSentUtc = DateTime.MinValue;
            return command.Sequence;
        }

        public bool TryReceiveScene(out SceneCommand command)
        {
            if (host || receivedScenes.Count == 0)
            {
                command = default(SceneCommand);
                return false;
            }
            command = receivedScenes.Dequeue();
            return true;
        }

        public void SendContext(SessionContext context)
        {
            if (!host)
                return;
            context.Sequence = nextContextSequence++;
            if (nextContextSequence == 0)
                nextContextSequence = 1;
            pendingContext = context;
            hasPendingContext = true;
            lastContextSentUtc = DateTime.MinValue;
        }

        public bool TryReceiveContext(out SessionContext context)
        {
            if (host || receivedContexts.Count == 0)
            {
                context = default(SessionContext);
                return false;
            }
            context = receivedContexts.Dequeue();
            return true;
        }

        public uint SendUiState(UiStateSnapshot state)
        {
            if (!host)
                return 0;
            state.Sequence = UiStateSequence.Assign(
                ref nextUiStateSequence, state.Sequence);

            // Valida límites y contenido ahora, no durante un Update posterior.
            LanUiStatePacketCodec.Encode(state);
            pendingUiState = state;
            hasPendingUiState = true;
            lastUiStateSentUtc = DateTime.MinValue;
            return state.Sequence;
        }

        public bool TryReceiveUiState(out UiStateSnapshot state)
        {
            if (host || !hasReceivedUiState)
            {
                state = default(UiStateSnapshot);
                return false;
            }
            state = receivedUiState;
            receivedUiState = default(UiStateSnapshot);
            hasReceivedUiState = false;
            return true;
        }

        public void SendPlayerState(PlayerStateSnapshot state)
        {
            if (host && IsConnected)
                SendPacket(LanPlayerStatePacketCodec.Encode(state), peer);
        }

        public bool TryReceivePlayerState(out PlayerStateSnapshot state)
        {
            if (host || receivedPlayerStates.Count == 0)
            {
                state = default(PlayerStateSnapshot);
                return false;
            }
            state = receivedPlayerStates.Dequeue();
            return true;
        }

        public void SendBossState(BossStateSnapshot state)
        {
            if (host && IsConnected)
                SendPacket(LanBossStatePacketCodec.Encode(state), peer);
        }

        public bool TryReceiveBossState(out BossStateSnapshot state)
        {
            if (host || receivedBossStates.Count == 0)
            {
                state = default(BossStateSnapshot);
                return false;
            }
            state = receivedBossStates.Dequeue();
            return true;
        }

        public void Dispose()
        {
            socket.Close();
        }

        private void ReceiveAvailable(DateTime now)
        {
            var processed = 0;
            while (processed++ < 64 && socket.Poll(0, SelectMode.SelectRead))
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                int length;
                try
                {
                    length = socket.ReceiveFrom(receiveBuffer, 0, receiveBuffer.Length,
                        SocketFlags.None, ref sender);
                }
                catch (SocketException)
                {
                    return;
                }
                var packet = new byte[length];
                Buffer.BlockCopy(receiveBuffer, 0, packet, 0, length);
                HandlePacket(packet, sender, now);
            }
        }

        private void HandlePacket(byte[] packet, EndPoint sender, DateTime now)
        {
            byte type;
            uint value;
            if (LanControlPacketCodec.TryDecode(packet, out type, out value))
            {
                HandleControl(type, value, sender, now);
                return;
            }
            byte[] rejection;
            if (host && configuredTarget == null && !IsConnected && !terminalDisconnect &&
                LanControlPacketCodec.TryRejectLegacyHello(packet, versionToken, out rejection))
            {
                SendPacket(rejection, sender);
                Status = IncompatibleClientStatus;
                return;
            }
            SceneCommand sceneCommand;
            if (LanScenePacketCodec.TryDecode(packet, out sceneCommand))
            {
                if (!host && IsConnected && SameEndpoint(sender, peer))
                {
                    lastPacketReceivedUtc = now;
                    SendControl(LanControlPacketCodec.SceneAck, sceneCommand.Sequence, peer);
                    if (sceneCommand.Sequence > lastReceivedSceneSequence)
                    {
                        lastReceivedSceneSequence = sceneCommand.Sequence;
                        receivedScenes.Enqueue(sceneCommand);
                    }
                }
                return;
            }
            SessionContext context;
            if (LanSessionContextPacketCodec.TryDecode(packet, out context))
            {
                if (!host && IsConnected && SameEndpoint(sender, peer))
                {
                    lastPacketReceivedUtc = now;
                    SendControl(LanControlPacketCodec.ContextAck, context.Sequence, peer);
                    if (context.Sequence > lastReceivedContextSequence)
                    {
                        lastReceivedContextSequence = context.Sequence;
                        receivedContexts.Enqueue(context);
                    }
                }
                return;
            }
            UiStateSnapshot uiState;
            if (LanUiStatePacketCodec.TryDecode(packet, out uiState))
            {
                if (!host && IsConnected && SameEndpoint(sender, peer))
                {
                    if (!TryActivateStateSessionNonce(
                        uiState.StateSessionNonce))
                        return;
                    lastPacketReceivedUtc = now;
                    SendControl(LanControlPacketCodec.UiStateAck,
                        uiState.Sequence, peer);
                    if (lastReceivedUiStateSequence == 0 ||
                        unchecked((int)(uiState.Sequence -
                            lastReceivedUiStateSequence)) > 0)
                    {
                        lastReceivedUiStateSequence = uiState.Sequence;
                        receivedUiState = uiState;
                        hasReceivedUiState = true;
                    }
                }
                return;
            }
            PlayerStateSnapshot playerState;
            if (LanPlayerStatePacketCodec.TryDecode(packet, out playerState))
            {
                if (!host && IsConnected && SameEndpoint(sender, peer))
                {
                    if (!TryActivateStateSessionNonce(playerState.StateSessionNonce))
                        return;
                    lastPacketReceivedUtc = now;
                    if (lastReceivedPlayerStateTick != 0 &&
                        unchecked((int)(playerState.Tick - lastReceivedPlayerStateTick)) <= 0)
                        return;
                    RecordPlayerStatePacket(playerState.Tick);
                    receivedPlayerStates.Enqueue(playerState);
                }
                return;
            }
            BossStateSnapshot bossState;
            if (LanBossStatePacketCodec.TryDecode(packet, out bossState))
            {
                if (!host && IsConnected && SameEndpoint(sender, peer))
                {
                    lastPacketReceivedUtc = now;
                    if (lastReceivedBossStateTick != 0 &&
                        unchecked((int)(bossState.Tick - lastReceivedBossStateTick)) <= 0)
                        return;
                    lastReceivedBossStateTick = bossState.Tick;
                    receivedBossStates.Clear();
                    receivedBossStates.Enqueue(bossState);
                }
                return;
            }
            if (!host || !IsConnected || !SameEndpoint(sender, peer))
                return;
            var count = inputCodec.Decode(packet, decodedInputs);
            if (count == 0)
                return;
            var latest = decodedInputs[count - 1];
            if (!TryActivateInputSessionNonce(latest.InputSessionNonce))
                return;
            if (hasReceivedTick && unchecked((int)(latest.Tick - lastReceivedTick)) <= 0)
                return;
            // La pérdida se estima por datagrama, antes de recuperar muestras.
            RecordInputPacket(latest.Tick);
            lastPacketReceivedUtc = now;
            for (var i = 0; i < count; i++)
            {
                var frame = decodedInputs[i];
                if (hasReceivedTick && unchecked((int)(frame.Tick - lastReceivedTick)) <= 0)
                    continue;
                if (i < count - 1)
                    RecoveredInputFrames++;
                frame.Pressed |= frame.Held & ~lastReceivedHeld;
                frame.Released |= lastReceivedHeld & ~frame.Held;
                lastReceivedHeld = frame.Held;
                lastReceivedTick = frame.Tick;
                hasReceivedTick = true;
                receivedFrames.Enqueue(frame);
            }
        }

        private void HandleControl(byte type, uint value, EndPoint sender, DateTime now)
        {
            if (type == LanControlPacketCodec.Goodbye &&
                ((IsConnected && SameEndpoint(sender, peer)) ||
                    (terminalDisconnect && SameEndpoint(sender, terminalPeer))))
            {
                var reason = DecodeDisconnectReason(value);
                SendControl(LanControlPacketCodec.GoodbyeAck, (uint)reason, sender);
                terminalPeer = sender;
                terminalDisconnect = true;
                localDisconnectPending = false;
                PeerDisconnected = true;
                PeerDisconnectReason = reason;
                Disconnect(reason == TransportDisconnectReason.RemovePlayer ?
                    "el otro jugador removió a Player Two" :
                    "el otro jugador se desconectó");
                return;
            }
            if (type == LanControlPacketCodec.GoodbyeAck &&
                localDisconnectPending && SameEndpoint(sender, peer) &&
                DecodeDisconnectReason(value) == localDisconnectReason)
            {
                terminalPeer = sender;
                terminalDisconnect = true;
                localDisconnectPending = false;
                Disconnect("sesión cerrada");
                return;
            }
            if (terminalDisconnect)
                return;
            if (host && type == LanControlPacketCodec.Hello)
            {
                if (value != versionToken)
                {
                    SendControl(LanControlPacketCodec.Reject, versionToken, sender);
                    if (!IsConnected)
                        Status = IncompatibleClientStatus;
                    return;
                }
                peer = sender;
                IsConnected = true;
                lastPacketReceivedUtc = now;
                Status = "cliente conectado: " + sender;
                SendControl(LanControlPacketCodec.HelloAck, versionToken, peer);
                lastSceneSentUtc = DateTime.MinValue;
                lastContextSentUtc = DateTime.MinValue;
                return;
            }
            if (!host && type == LanControlPacketCodec.HelloAck && value == versionToken &&
                SameEndpoint(sender, configuredTarget))
            {
                peer = sender;
                IsConnected = true;
                lastPacketReceivedUtc = now;
                Status = "conectado al host";
                return;
            }
            if (!host && !IsConnected && type == LanControlPacketCodec.Reject &&
                SameEndpoint(sender, configuredTarget))
            {
                Status = "rechazado: versión incompatible";
                return;
            }
            if (IsConnected && type == LanControlPacketCodec.Ping && SameEndpoint(sender, peer))
            {
                lastPacketReceivedUtc = now;
                SendControl(LanControlPacketCodec.Pong, value, peer);
                return;
            }
            if (IsConnected && type == LanControlPacketCodec.Pong && SameEndpoint(sender, peer))
            {
                lastPacketReceivedUtc = now;
                PingMilliseconds = unchecked(Environment.TickCount - (int)value);
                if (PingMilliseconds < 0)
                    PingMilliseconds = 0;
                Status = host ? "cliente conectado: " + peer : "conectado al host";
                return;
            }
            if (host && IsConnected && type == LanControlPacketCodec.SceneAck &&
                SameEndpoint(sender, peer) && hasPendingScene && value == pendingScene.Sequence)
            {
                lastPacketReceivedUtc = now;
                hasPendingScene = false;
                return;
            }
            if (host && IsConnected && type == LanControlPacketCodec.ContextAck &&
                SameEndpoint(sender, peer) && hasPendingContext && value == pendingContext.Sequence)
            {
                lastPacketReceivedUtc = now;
                hasPendingContext = false;
                return;
            }
            if (host && IsConnected && type == LanControlPacketCodec.UiStateAck &&
                SameEndpoint(sender, peer) && hasPendingUiState &&
                value == pendingUiState.Sequence)
            {
                lastPacketReceivedUtc = now;
                hasPendingUiState = false;
            }
        }

        private void Disconnect(string status)
        {
            IsConnected = false;
            peer = null;
            ClearSessionPackets();
            Status = status;
        }

        private void ClearSessionPackets()
        {
            ResetInputHistory();
            RetireCurrentInputSessionNonce();
            RetireCurrentStateSessionNonce();
            receivedScenes.Clear();
            receivedContexts.Clear();
            receivedPlayerStates.Clear();
            receivedBossStates.Clear();
            receivedUiState = default(UiStateSnapshot);
            hasReceivedUiState = false;
            // Cancelar reintentos pendientes sin reutilizar las secuencias de sus ACK.
            pendingScene = default(SceneCommand);
            hasPendingScene = false;
            pendingContext = default(SessionContext);
            hasPendingContext = false;
            pendingUiState = default(UiStateSnapshot);
            hasPendingUiState = false;
            PingMilliseconds = -1;
            lastReceivedPlayerStateTick = 0;
            lastReceivedBossStateTick = 0;
            lastReceivedUiStateSequence = 0;
            receivedRealtimePackets = 0;
            estimatedMissingRealtimePackets = 0;
        }

        private void UpdatePendingDisconnect(DateTime now)
        {
            if (!localDisconnectPending || terminalDisconnect)
                return;
            if (goodbyeAttempts < GoodbyeMaxAttempts &&
                now - lastGoodbyeSentUtc >= GoodbyeRetryInterval)
            {
                SendControl(LanControlPacketCodec.Goodbye,
                    (uint)localDisconnectReason, peer);
                goodbyeAttempts++;
                lastGoodbyeSentUtc = now;
                return;
            }
            if (goodbyeAttempts >= GoodbyeMaxAttempts &&
                now - lastGoodbyeSentUtc >= GoodbyeRetryInterval)
            {
                terminalPeer = peer;
                terminalDisconnect = true;
                localDisconnectPending = false;
                Disconnect("sesión cerrada");
            }
        }

        private static TransportDisconnectReason DecodeDisconnectReason(uint value)
        {
            return value == (uint)TransportDisconnectReason.RemovePlayer ?
                TransportDisconnectReason.RemovePlayer :
                TransportDisconnectReason.Normal;
        }

        private static TransportDisconnectReason NormalizeDisconnectReason(
            TransportDisconnectReason reason)
        {
            return reason == TransportDisconnectReason.RemovePlayer ?
                TransportDisconnectReason.RemovePlayer :
                TransportDisconnectReason.Normal;
        }

        private void ResetInputHistory()
        {
            inputCodec.Reset();
            lastReceivedTick = 0;
            hasReceivedTick = false;
            lastReceivedHeld = InputButtons.None;
            receivedFrames.Clear();
            RecoveredInputFrames = 0;
            MaxInputTickGap = 0;
        }

        private bool TryActivateInputSessionNonce(uint nonce)
        {
            if (nonce == lastReceivedInputSessionNonce)
                return true;
            if (nonce == 0 || retiredInputSessionNonces.Contains(nonce))
                return false;
            RetireCurrentInputSessionNonce();
            lastReceivedInputSessionNonce = nonce;
            ResetInputHistory();
            return true;
        }

        private bool TryActivateStateSessionNonce(uint nonce)
        {
            if (nonce == lastReceivedStateSessionNonce)
                return true;
            if (nonce == 0 || retiredStateSessionNonces.Contains(nonce))
                return false;
            RetireCurrentStateSessionNonce();
            lastReceivedStateSessionNonce = nonce;
            lastReceivedPlayerStateTick = 0;
            lastReceivedBossStateTick = 0;
            lastReceivedUiStateSequence = 0;
            receivedPlayerStates.Clear();
            receivedBossStates.Clear();
            receivedUiState = default(UiStateSnapshot);
            hasReceivedUiState = false;
            return true;
        }

        private void RetireCurrentInputSessionNonce()
        {
            if (lastReceivedInputSessionNonce != 0)
                retiredInputSessionNonces.Add(lastReceivedInputSessionNonce);
            lastReceivedInputSessionNonce = 0;
        }

        private void RetireCurrentStateSessionNonce()
        {
            if (lastReceivedStateSessionNonce != 0)
                retiredStateSessionNonces.Add(lastReceivedStateSessionNonce);
            lastReceivedStateSessionNonce = 0;
        }

        private void RecordInputPacket(uint tick)
        {
            if (hasReceivedTick)
            {
                var gap = unchecked((int)(tick - lastReceivedTick));
                if (gap > 1)
                {
                    estimatedMissingRealtimePackets += gap - 1;
                    MaxInputTickGap = Math.Max(MaxInputTickGap, gap - 1);
                }
            }
            receivedRealtimePackets++;
        }

        private void RecordPlayerStatePacket(uint tick)
        {
            if (lastReceivedPlayerStateTick != 0)
            {
                var gap = unchecked((int)(tick - lastReceivedPlayerStateTick));
                if (gap > 1 && gap <= 30)
                    estimatedMissingRealtimePackets += gap - 1;
            }
            lastReceivedPlayerStateTick = tick;
            receivedRealtimePackets++;
        }

        private void SendControl(byte type, uint value, EndPoint destination)
        {
            SendPacket(LanControlPacketCodec.Encode(type, value), destination);
        }

        private void SendPacket(byte[] packet, EndPoint destination)
        {
            if (destination == null)
                return;
            try { socket.SendTo(packet, destination); }
            catch (SocketException) { }
        }

        private void DrainSocket()
        {
            while (socket.Poll(0, SelectMode.SelectRead))
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    socket.ReceiveFrom(receiveBuffer, 0, receiveBuffer.Length,
                        SocketFlags.None, ref sender);
                }
                catch (SocketException) { return; }
            }
        }

        private static bool SameEndpoint(EndPoint left, EndPoint right)
        {
            return left != null && right != null && left.ToString() == right.ToString();
        }

        private static Socket CreateSocket()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Blocking = false;
            return socket;
        }
    }
}
