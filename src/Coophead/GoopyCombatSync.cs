using System.Collections.Generic;
using Coophead.Transport;
using UnityEngine;

namespace Coophead
{
    internal static class GoopyCombatSync
    {
        private static readonly GoopyPredictionHistory history = new GoopyPredictionHistory();
        private static InputFrame applied;
        private static float lastArrival, maxGap, lastReport;
        private static int burst, maxBurst;
        private static bool haveSamples;
        private static PendingHit pending;
        private static bool committing;

        private sealed class PendingHit
        {
            internal GoopyContact Contact;
            internal Collider2D[] Colliders;
            internal PlayerDamageReceiver Receiver;
            internal DamageDealer.DamageInfo Info;
            internal LevelPlayerController Player;
            internal uint Transition;
            internal float Deadline;
            internal int Window;
            internal bool Interrupted;
        }

        private static bool FightActive => RemoteInputLab.IsConnected &&
            Level.Current is SlimeLevel && Level.Current.Started &&
            !SlimeBossSynchronizer.FightEnding && RemoteInputLab.CurrentSceneEpoch != 0 &&
            !RemoteInputLab.SceneTransitionActive;

        private static bool Playing => FightActive &&
            !LevelLoadGate.IsHoldingGameplay && !RemoteInputLab.SessionOverlayVisible &&
            PauseManager.state != PauseManager.State.Paused && Time.timeScale > 0f;

        internal static void Reset()
        {
            ResetPrediction();
            applied = default(InputFrame);
            lastArrival = maxGap = lastReport = 0f;
            burst = maxBurst = 0;
            haveSamples = false;
            pending = null;
        }

        internal static void ResetPrediction()
        {
            if (haveSamples)
                history.Reset();
            haveSamples = false;
        }

        private static LevelPlayerController GetPlayer()
        {
            try { return PlayerManager.GetPlayer(PlayerId.PlayerTwo) as LevelPlayerController; }
            catch { return null; }
        }

        internal static void Sample(ref InputFrame frame)
        {
            if (!Playing || frame.Tick == 0 || frame.InputSessionNonce == 0)
                return;
            var player = GetPlayer();
            if (player == null || player.motor == null)
                return;
            var position = player.transform.position;
            if (!(Mathf.Abs(position.x) <= 8192f && Mathf.Abs(position.y) <= 8192f))
                return;
            frame.GoopyTransitionId = RemoteInputLab.CurrentSceneEpoch;
            frame.GoopyTimeMs = (uint)(Time.realtimeSinceStartup * 1000f);
            frame.PredictedX = position.x;
            frame.PredictedY = position.y;
            if (player.motor.Dashing)
                frame.PredictedMotion |= InputFrame.PredictedDashing;
            if (player.motor.IsHit)
                frame.PredictedMotion |= InputFrame.PredictedHit;
            if (player.IsDead || RemoteInputLab.IsPlayerReviving(player))
                frame.PredictedMotion |= InputFrame.PredictedDeadOrReviving;
            if (player.motor.IsUsingSuperOrEx)
                frame.PredictedMotion |= InputFrame.PredictedUsingSuper;
        }

        // Sólo el motor sabe que el control realmente pasó por la simulación.
        // En algunos cuadros hay cero pasos fijos y en otros hay más de uno.
        internal static void MotorCompleted(LevelPlayerMotor motor)
        {
            if (!RemoteInputLab.Enabled || !(Level.Current is SlimeLevel) || !Playing)
                return;
            var input = RemoteInputLab.CurrentPlayerTwoInput;
            if (input.GoopyTransitionId != RemoteInputLab.CurrentSceneEpoch)
                return;
            var player = GetPlayer();
            if (player == null || player.motor != motor || player.IsDead ||
                player.weaponManager == null || player.weaponManager.FreezePosition)
                return;
            if (RemoteInputLab.IsHostSession)
            {
                applied = input;
                return;
            }
            if (RemoteInputLab.IsClientSession && !motor.IsHit &&
                !SlimeBossSynchronizer.ReconcilingImpact && !RemoteInputLab.IsPlayerReviving(player))
            {
                var position = player.transform.position;
                history.Record(input, position.x, position.y, motor.Dashing);
                haveSamples = true;
            }
        }

        internal static void Stamp(ref PlayerStateSnapshot state)
        {
            // La vida pertenece a un intento incluso sin una muestra de movimiento
            // de P2. Durante la carga se conserva el ID que usa la barrera de inicio.
            if (Level.Current is SlimeLevel && !RemoteInputLab.SceneTransitionActive)
                state.TransitionId = RemoteInputLab.CurrentSceneEpoch;
            if (!Playing || (state.PresentMask & 2) == 0 ||
                applied.GoopyTransitionId != RemoteInputLab.CurrentSceneEpoch)
                return;
            state.PlayerTwoAppliedInputTick = applied.Tick;
            state.PlayerTwoInputSessionNonce = applied.InputSessionNonce;
        }

        internal static float Reconcile(PlayerStateSnapshot state, uint nonce)
        {
            if (!Playing || !SlimeBossSynchronizer.ShouldSuppressClientSimulation ||
                SlimeBossSynchronizer.ReconcilingImpact || (state.PresentMask & 2) == 0 ||
                (state.DeadMask & 2) != 0 || (state.PlayerTwoMotionFlags &
                (PlayerMotionFlags.Reviving | PlayerMotionFlags.Hit)) != 0)
            {
                ResetPrediction();
                return 0f;
            }
            if (!haveSamples || state.TransitionId != RemoteInputLab.CurrentSceneEpoch ||
                state.PlayerTwoInputSessionNonce != nonce)
                return 0f;
            var player = GetPlayer();
            if (player == null || player.motor == null || player.IsDead ||
                player.motor.IsHit || RemoteInputLab.IsPlayerReviving(player) ||
                player.weaponManager == null || player.weaponManager.FreezePosition)
                return 0f;
            float error;
            history.Acknowledge(state, RemoteInputLab.CurrentSceneEpoch, nonce, out error);
            if (!player.motor.Dashing)
            {
                float dx, dy;
                history.Step(Time.deltaTime, player.motor.Grounded, out dx, out dy);
                if (dx != 0f || dy != 0f)
                {
                    var pos = player.transform.position;
                    SlimeBossSynchronizer.AlignPlayerToAuthority(player, pos.x + dx, pos.y + dy, true);
                }
            }
            return error;
        }

        internal static void Receive(InputFrame frame)
        {
            var now = Time.realtimeSinceStartup;
            if (lastArrival > 0f)
                maxGap = Mathf.Max(maxGap, now - lastArrival);
            lastArrival = now;
            maxBurst = Mathf.Max(maxBurst, ++burst);
            if (pending != null)
                pending.Contact.Observe(frame);
        }

        private static GoopyBox Box(Collider2D collider)
        {
            var bounds = collider.bounds;
            return new GoopyBox(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }

        internal static bool DeferContact(Component source, PlayerDamageReceiver receiver,
            DamageDealer.DamageInfo info)
        {
            if (committing || source == null || !RemoteInputLab.IsHostSession ||
                !Playing || receiver == null || !receiver.enabled || info == null ||
                info.damageSource != DamageDealer.DamageSource.Enemy || info.damage <= 0f)
                return false;
            if (pending != null)
                return pending.Receiver == receiver;
            var window = GoopyContact.ReviewMilliseconds(RemoteInputLab.PingMilliseconds);
            var now = Time.realtimeSinceStartup;
            if (window == 0 || now - lastArrival > 0.065f ||
                applied.GoopyTransitionId != RemoteInputLab.CurrentSceneEpoch ||
                applied.Tick != RemoteInputLab.CurrentPlayerTwoInput.Tick ||
                (applied.PredictedMotion & ~InputFrame.PredictedDashing) != 0)
                return false;
            var player = GetPlayer();
            if (player == null || player.damageReceiver != receiver || player.IsDead ||
                player.stats == null || player.stats.SuperInvincible || !player.CanTakeDamage ||
                player.motor == null || player.motor.IsHit || RemoteInputLab.IsPlayerReviving(player))
                return false;
            var body = player.GetComponent<BoxCollider2D>();
            if (body == null || !body.enabled)
                return false;
            var original = Box(body);
            var hazards = new List<GoopyBox>();
            var touched = false;
            var colliders = source.GetComponents<Collider2D>();
            foreach (var collider in colliders)
            {
                if (!collider.enabled || !collider.gameObject.activeInHierarchy)
                    continue;
                var hazard = Box(collider);
                hazards.Add(hazard);
                touched |= original.Touches(hazard);
            }
            if (!touched)
                return false;
            // La última muestra aplicada llegó antes de la colisión. Estimamos
            // el instante del impacto en el reloj del invitado sin sincronizar PCs.
            var elapsed = Mathf.Clamp(Mathf.RoundToInt((now - lastArrival) * 1000f), 0, 25);
            pending = new PendingHit
            {
                Player = player, Receiver = receiver, Info = info, Colliders = colliders,
                Transition = applied.GoopyTransitionId,
                Deadline = now + (window + 12) * 0.001f,
                Window = window,
                Contact = new GoopyContact(hazards.ToArray(), original, applied, window + elapsed),
            };
            return true;
        }

        internal static void UpdateHost(IInputFrameTransport transport)
        {
            burst = 0;
            var now = Time.realtimeSinceStartup;
            if (pending != null)
            {
                // Una pausa puede reanudar el mismo contacto. Un KO, otra vida
                // o un cambio de sesión deben descartarlo definitivamente.
                if (!FightActive || pending.Transition != RemoteInputLab.CurrentSceneEpoch ||
                    pending.Player == null || pending.Player.IsDead || pending.Receiver == null ||
                    pending.Player != GetPlayer() || RemoteInputLab.IsPlayerReviving(pending.Player))
                    pending = null;
                else if (!Playing)
                    pending.Interrupted = true;
                else if (pending.Interrupted || now >= pending.Deadline)
                    ResolveContact();
            }
            if (lastArrival == 0f || !Playing || now - lastReport < 5f)
                return;
            var p2p = transport as P2pInputTransport;
            var udp = p2p == null ? transport as UdpInputTransport : p2p.DirectTransport;
            Plugin.Log.LogInfo("[GoopySync] Host ping=" + transport.PingMilliseconds +
                "ms gapP2=" + (1000f * maxGap).ToString("0") + "ms loteMax=" + maxBurst +
                (udp == null ? "" : " recuperados=" + udp.RecoveredInputFrames +
                " huecoMax=" + udp.MaxInputTickGap) + ".");
            lastReport = now;
            maxGap = 0f;
            maxBurst = 0;
        }

        private static void ResolveContact()
        {
            var hit = pending;
            pending = null;
            var player = hit.Player;
            var body = player.GetComponent<BoxCollider2D>();
            var position = player.transform.position;
            var touching = false;
            if (body != null && body.enabled)
            {
                foreach (var collider in hit.Colliders)
                    if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy &&
                        body.IsTouching(collider))
                    {
                        touching = true;
                        break;
                    }
            }
            var escaped = !touching && !hit.Interrupted && body != null && body.enabled &&
                hit.Contact.Escaped(applied, Box(body), position.x, position.y);
            var before = player.stats.Health;
            if (!escaped)
            {
                // El receptor original conserva sus propios i-frames y su
                // retroceso. Nunca se fuerza Vulnerable en el anfitrión.
                committing = true;
                try { hit.Receiver.TakeDamage(hit.Info); }
                finally { committing = false; }
            }
            Plugin.Log.LogInfo("[GoopySync] Contacto P2 " +
                (escaped ? "esquivado" : hit.Interrupted ? "interrumpido" :
                touching ? "persistente" : !hit.Contact.HasEvidence(applied) ?
                "sin historial suficiente" : "sin esquiva confirmada") +
                " ventana=" + hit.Window + "ms HP=" + before + "->" +
                player.stats.Health + " input=" + applied.Tick + ".");
        }
    }
}
