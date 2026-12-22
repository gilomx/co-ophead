using System;
using Coophead.Transport;

namespace Coophead
{
    // Si una ráfaga recupera un salto seguido de un dash, el OR de botones
    // los metería en el mismo paso de física y perdería la dirección original.
    internal sealed class GoopyMovementQueue
    {
        internal const InputButtons Actions = InputButtons.Jump | InputButtons.Dash;
        private readonly System.Collections.Generic.Queue<InputFrame> actions =
            new System.Collections.Generic.Queue<InputFrame>(3);
        private InputButtons previouslyHeld;

        internal void Reset()
        {
            actions.Clear();
            previouslyHeld = InputButtons.None;
        }

        internal void Offer(InputFrame input)
        {
            if ((input.Pressed & Actions) == 0 || input.GoopyTransitionId == 0)
                return;
            if (actions.Count == 3)
                actions.Dequeue();
            actions.Enqueue(input);
        }

        internal InputFrame Consume(InputFrame latest, ref InputButtons pressed, ref InputButtons released)
        {
            pressed &= ~Actions;
            while (actions.Count > 0)
            {
                var action = actions.Dequeue();
                if (action.GoopyTransitionId != latest.GoopyTransitionId ||
                    action.InputSessionNonce != latest.InputSessionNonce ||
                    unchecked(latest.GoopyTimeMs - action.GoopyTimeMs) > 80)
                    continue;
                pressed |= action.Pressed & Actions;
                released = (released & ~Actions) | (action.Released & Actions);
                action.Held = (action.Held & Actions) | (latest.Held & ~Actions);
                latest = action;
                break;
            }
            released |= previouslyHeld & ~latest.Held;
            previouslyHeld = latest.Held & Actions;
            return latest;
        }
    }

    // Las posiciones se registran al salir del motor, no al recibir UDP. La
    // diferencia entre el tick confirmado y el actual ya contiene el movimiento
    // pendiente (incluidas las colisiones). No volvemos a ejecutar efectos de EX.
    internal sealed class GoopyPredictionHistory
    {
        private struct Sample
        {
            internal uint Tick, Session, Scene;
            internal float X, Y;
            internal bool Dashing;
        }

        private readonly Sample[] samples = new Sample[128];
        private uint lastAck;
        private float shiftedX, shiftedY;
        private float remainingX, remainingY;

        internal void Reset()
        {
            Array.Clear(samples, 0, samples.Length);
            shiftedX = shiftedY = remainingX = remainingY = 0f;
            lastAck = 0;
        }

        internal void Record(InputFrame frame, float x, float y, bool dashing)
        {
            if (frame.GoopyTransitionId == 0 || frame.Tick == 0 || frame.InputSessionNonce == 0)
                return;
            samples[frame.Tick % samples.Length] = new Sample
            {
                Tick = frame.Tick, Scene = frame.GoopyTransitionId,
                Session = frame.InputSessionNonce, Dashing = dashing,
                X = x - shiftedX, Y = y - shiftedY,
            };
        }

        internal bool Acknowledge(PlayerStateSnapshot state, uint scene, uint session,
            out float error)
        {
            error = 0f;
            var tick = state.PlayerTwoAppliedInputTick;
            if (tick == 0 || (lastAck != 0 && unchecked((int)(tick - lastAck)) <= 0) ||
                session == 0 || session != state.PlayerTwoInputSessionNonce ||
                scene == 0 || scene != state.TransitionId)
                return false;
            var sample = samples[tick % samples.Length];
            if (sample.Tick != tick || sample.Session != session || sample.Scene != scene)
                return false;
            lastAck = tick;
            var dx = state.PlayerTwoX - (sample.X + shiftedX);
            var dy = state.PlayerTwoY - (sample.Y + shiftedY);
            error = (float)Math.Sqrt(dx * dx + dy * dy);
            // No confundir dos fases distintas del dash con un error permanente.
            if (sample.Dashing != ((state.PlayerTwoMotionFlags & PlayerMotionFlags.Dashing) != 0))
            {
                remainingX = remainingY = 0f;
                return true;
            }
            remainingX = Math.Abs(dx) > 7f ? dx : 0f;
            remainingY = Math.Abs(dy) > 12f && Math.Abs(dy) < 80f ? dy : 0f;
            return true;
        }

        internal void Step(float seconds, bool grounded, out float dx, out float dy)
        {
            if (grounded)
                remainingY = 0f;
            dx = Consume(ref remainingX, seconds, 240f);
            dy = Consume(ref remainingY, seconds, 100f);
            // Las muestras históricas también cambian de referencia. Así la
            // misma deriva no se corrige de nuevo al llegar el siguiente ACK.
            shiftedX += dx;
            shiftedY += dy;
        }

        private static float Consume(ref float remaining, float seconds, float speed)
        {
            var dt = Math.Min(Math.Max(seconds, 0f), 1f / 30f);
            var limit = speed * dt;
            var step = Math.Max(-limit, Math.Min(limit, remaining * 12f * dt));
            remaining -= step;
            return step;
        }
    }

    internal struct GoopyBox
    {
        internal float Left, Bottom, Right, Top;

        internal GoopyBox(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        internal bool Touches(GoopyBox other)
        {
            return Left <= other.Right && Right >= other.Left &&
                Bottom <= other.Top && Top >= other.Bottom;
        }

        internal GoopyBox Offset(float x, float y)
        {
            return new GoopyBox(Left + x, Bottom + y, Right + x, Top + y);
        }
    }

    // Ventana acotada de revisión de un contacto concreto. Un control enviado
    // después del instante estimado del impacto no sirve para anular el daño.
    internal sealed class GoopyContact
    {
        private readonly GoopyBox[] hazards;
        private readonly GoopyBox original;
        private readonly InputFrame baseline;
        private readonly int windowMs;
        private InputFrame candidate;
        private int lastMs;
        private bool invalid, horizontal, vertical;

        internal GoopyContact(GoopyBox[] hazards, GoopyBox original,
            InputFrame baseline, int windowMs)
        {
            this.hazards = hazards;
            this.original = original;
            this.baseline = baseline;
            this.windowMs = windowMs;
            candidate = baseline;
            RememberControls(baseline);
        }

        internal static int ReviewMilliseconds(int pingMs)
        {
            return pingMs < 80 ? 0 : Math.Min(160, pingMs / 2);
        }

        private void RememberControls(InputFrame frame)
        {
            var buttons = frame.Pressed | frame.Held;
            horizontal |= Math.Abs((int)frame.Horizontal) >= 32 ||
                (buttons & InputButtons.Dash) != 0 ||
                (frame.PredictedMotion & InputFrame.PredictedDashing) != 0;
            vertical |= Math.Abs((int)frame.Vertical) >= 32 ||
                (buttons & (InputButtons.Jump | InputButtons.Dash)) != 0;
        }

        internal void Observe(InputFrame frame)
        {
            if (invalid || frame.GoopyTransitionId != baseline.GoopyTransitionId ||
                frame.InputSessionNonce != baseline.InputSessionNonce)
            {
                invalid = true;
                return;
            }
            var elapsed = unchecked((int)(frame.GoopyTimeMs - baseline.GoopyTimeMs));
            if (elapsed > windowMs)
                return;
            if ((frame.PredictedMotion & (InputFrame.PredictedDeadOrReviving |
                InputFrame.PredictedHit | InputFrame.PredictedUsingSuper)) != 0 ||
                elapsed < lastMs || elapsed - lastMs > 55 ||
                unchecked((int)(frame.Tick - candidate.Tick)) != 1)
            {
                invalid = true;
                return;
            }
            RememberControls(frame);
            candidate = frame;
            lastMs = elapsed;
        }

        internal bool HasEvidence(InputFrame applied)
        {
            var age = unchecked((int)(applied.GoopyTimeMs - candidate.GoopyTimeMs));
            return !invalid && lastMs > 0 && lastMs >= windowMs - 34 &&
                applied.InputSessionNonce == baseline.InputSessionNonce &&
                applied.GoopyTransitionId == baseline.GoopyTransitionId &&
                unchecked((int)(applied.Tick - candidate.Tick)) >= 0 &&
                age >= 0 && age <= 35;
        }

        internal bool Escaped(InputFrame applied, GoopyBox current, float x, float y)
        {
            if (!HasEvidence(applied))
                return false;
            // Deben coincidir la esquiva simulada en el host y la posición
            // predicha. Nunca se coloca P2 en coordenadas enviadas por la red.
            var dx = candidate.PredictedX - x;
            var dy = candidate.PredictedY - y;
            if (dx * dx + dy * dy > 48f * 48f)
                return false;
            var predicted = current.Offset(dx, dy);
            var touched = false;
            foreach (var box in hazards)
            {
                if (current.Touches(box) || predicted.Touches(box))
                    return false;
                if (!original.Touches(box))
                    continue;
                touched = true;
                // Salir por el lado opuesto atravesando al jefe no es esquivar.
                var left = original.Left + original.Right <= box.Left + box.Right;
                var above = original.Bottom + original.Top >= box.Bottom + box.Top;
                var awayX = left ? Math.Max(current.Right, predicted.Right) < box.Left :
                    Math.Min(current.Left, predicted.Left) > box.Right;
                var awayY = above ? Math.Min(current.Bottom, predicted.Bottom) > box.Top :
                    Math.Max(current.Top, predicted.Top) < box.Bottom;
                if (!(horizontal && awayX) && !(vertical && awayY))
                    return false;
            }
            return touched;
        }
    }
}
