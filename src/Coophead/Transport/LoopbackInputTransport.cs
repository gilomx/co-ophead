using System.Collections.Generic;

namespace Coophead.Transport
{
    internal sealed class LoopbackInputTransport : IInputFrameTransport
    {
        private readonly Queue<PendingFrame> pending = new Queue<PendingFrame>();
        private readonly Queue<SceneCommand> scenes = new Queue<SceneCommand>();
        private readonly Queue<SessionContext> contexts = new Queue<SessionContext>();
        private readonly Queue<PlayerStateSnapshot> playerStates = new Queue<PlayerStateSnapshot>();
        private readonly Queue<BossStateSnapshot> bossStates = new Queue<BossStateSnapshot>();
        private uint nextSceneSequence = 1;
        private uint nextUiStateSequence = 1;
        private UiStateSnapshot uiState;
        private bool hasUiState;
        private bool isConnected = true;

        public LoopbackInputTransport(uint latencyFrames)
        {
            LatencyFrames = latencyFrames;
        }

        public uint LatencyFrames { get; }

        public string Description => "loopback, " + LatencyFrames + " frames de latencia";
        public string Status => isConnected ? "conectado" : "sesión cerrada";
        public bool IsConnected => isConnected;
        public bool PeerDisconnected { get; private set; }
        public TransportDisconnectReason PeerDisconnectReason { get; private set; }
        public int PingMilliseconds => 0;
        public int EstimatedPacketLossPercent => 0;

        public void Update()
        {
        }

        public void Reset()
        {
            isConnected = true;
            PeerDisconnected = false;
            PeerDisconnectReason = TransportDisconnectReason.None;
            pending.Clear();
            scenes.Clear();
            contexts.Clear();
            playerStates.Clear();
            bossStates.Clear();
            uiState = default(UiStateSnapshot);
            hasUiState = false;
        }

        public void Dispose()
        {
            pending.Clear();
            scenes.Clear();
            contexts.Clear();
            playerStates.Clear();
            bossStates.Clear();
            uiState = default(UiStateSnapshot);
            hasUiState = false;
        }

        public void RequestDisconnect(TransportDisconnectReason reason)
        {
            isConnected = false;
        }

        public void Send(InputFrame frame)
        {
            pending.Enqueue(new PendingFrame(frame.Tick + LatencyFrames, frame));
        }

        public bool TryReceive(uint receiverTick, out InputFrame frame)
        {
            if (pending.Count == 0 || pending.Peek().DeliveryTick > receiverTick)
            {
                frame = default(InputFrame);
                return false;
            }

            frame = pending.Dequeue().Frame;
            return true;
        }

        public uint SendScene(SceneCommand command)
        {
            if (command.Sequence == 0)
                command.Sequence = nextSceneSequence++;
            scenes.Enqueue(command);
            return command.Sequence;
        }

        public bool TryReceiveScene(out SceneCommand command)
        {
            if (scenes.Count == 0)
            {
                command = default(SceneCommand);
                return false;
            }
            command = scenes.Dequeue();
            return true;
        }

        public void SendContext(SessionContext context)
        {
            contexts.Enqueue(context);
        }

        public bool TryReceiveContext(out SessionContext context)
        {
            if (contexts.Count == 0)
            {
                context = default(SessionContext);
                return false;
            }
            context = contexts.Dequeue();
            return true;
        }

        public uint SendUiState(UiStateSnapshot state)
        {
            state.Sequence = UiStateSequence.Assign(
                ref nextUiStateSequence, state.Sequence);
            LanUiStatePacketCodec.Encode(state);
            uiState = state;
            hasUiState = true;
            return state.Sequence;
        }

        public bool TryReceiveUiState(out UiStateSnapshot state)
        {
            if (!hasUiState)
            {
                state = default(UiStateSnapshot);
                return false;
            }
            state = uiState;
            uiState = default(UiStateSnapshot);
            hasUiState = false;
            return true;
        }

        public void SendPlayerState(PlayerStateSnapshot state) { playerStates.Enqueue(state); }

        public bool TryReceivePlayerState(out PlayerStateSnapshot state)
        {
            if (playerStates.Count == 0) { state = default(PlayerStateSnapshot); return false; }
            state = playerStates.Dequeue(); return true;
        }

        public void SendBossState(BossStateSnapshot state) { bossStates.Enqueue(state); }

        public bool TryReceiveBossState(out BossStateSnapshot state)
        {
            if (bossStates.Count == 0) { state = default(BossStateSnapshot); return false; }
            state = bossStates.Dequeue(); return true;
        }

        private struct PendingFrame
        {
            public PendingFrame(uint deliveryTick, InputFrame frame)
            {
                DeliveryTick = deliveryTick;
                Frame = frame;
            }

            public uint DeliveryTick;
            public InputFrame Frame;
        }
    }
}
