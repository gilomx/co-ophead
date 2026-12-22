using Coophead;
using Coophead.Transport;

internal static class GoopyLatencyChecks
{
    internal static void Run()
    {
        foreach (var ping in new[] { 32, 80, 265, 285, 450 })
            MovingPlayer(ping);
        RecoveredActions();
        MenuControls();
        Contacts();
        Console.WriteLine("Goopy: predicción 32/80/265/285/450 ms, contactos y épocas OK");
    }

    private static void MenuControls()
    {
        var frame = Input(1);
        frame.Held = frame.Pressed = InputButtons.Jump | InputButtons.Accept |
            InputButtons.Super | InputButtons.MenuRight;
        var blocked = InputButtons.None;
        var held = frame.Held;
        frame.FilterMenuControls(true, ref blocked);
        Check(frame.Horizontal == 0 && frame.Pressed == (InputButtons.Accept | InputButtons.MenuRight)
            && frame.Held == frame.Pressed, "La pausa bloqueó el menú o dejó pasar una acción.");
        frame.Held = held;
        frame.FilterMenuControls(false, ref blocked);
        Check((frame.Held & InputFrame.GameplayButtons) == 0, "Se ejecutó un botón al reanudar.");
        frame.Held = InputButtons.None;
        frame.FilterMenuControls(false, ref blocked);
        frame.Pressed = frame.Held = InputButtons.Jump;
        frame.FilterMenuControls(false, ref blocked);
        Check(frame.HasPressed(InputButtons.Jump), "No se pudo saltar tras soltar la tecla.");
    }

    private static void RecoveredActions()
    {
        var controls = new GoopyMovementQueue();
        var jump = Input(1);
        jump.Pressed = jump.Held = InputButtons.Jump;
        var dash = Input(2);
        dash.Pressed = dash.Held = InputButtons.Dash;
        dash.Released = InputButtons.Jump;
        dash.Horizontal = -127;
        var latest = Input(3);
        controls.Offer(jump);
        controls.Offer(dash);
        controls.Offer(latest);
        var down = InputButtons.Jump | InputButtons.Dash | InputButtons.Shoot;
        var up = InputButtons.Jump | InputButtons.Dash;
        var first = controls.Consume(latest, ref down, ref up);
        Check(first.Tick == jump.Tick && down == (InputButtons.Jump | InputButtons.Shoot) &&
            up == 0 && first.Horizontal == 127, "El salto se combinó con el dash.");
        down = up = InputButtons.None;
        var second = controls.Consume(latest, ref down, ref up);
        Check(second.Tick == dash.Tick && down == InputButtons.Dash && up == InputButtons.Jump &&
            second.Horizontal == -127, "Dash sin dirección o liberación del salto.");
        down = up = InputButtons.None;
        Check(controls.Consume(latest, ref down, ref up).Tick == latest.Tick &&
            down == 0 && up == InputButtons.Dash, "Se repitió una acción o faltó la liberación.");
        controls.Offer(jump);
        Check(controls.Consume(Input(10), ref down, ref up).Tick == 10 && down == 0,
            "Se ejecutó un salto obsoleto.");
        controls.Offer(dash);
        controls.Reset();
        Check(controls.Consume(latest, ref down, ref up).Tick == latest.Tick && down == 0,
            "Quedó un dash pendiente después del reinicio.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static InputFrame Input(uint tick) => new InputFrame
    {
        InputSessionNonce = 18, GoopyTransitionId = 3,
        Tick = tick, GoopyTimeMs = (uint)Math.Round(tick * (1000.0 / 60)),
        PredictedX = (tick - 1) * 5, PredictedY = 0, Horizontal = 127,
    };

    private static void MovingPlayer(int ping)
    {
        var history = new GoopyPredictionHistory();
        // Simula dos viajes a 60 Hz. El jugador sigue avanzando mientras llega
        // cada confirmación. Entre 2 y 27 controles quedan pendientes.
        var delay = (uint)Math.Round(ping * 0.06);
        var shifted = 0f;
        for (uint tick = 1; tick < 320; ++tick)
        {
            var frame = Input(tick);
            history.Record(frame, tick * 5 + shifted, 0f, false);
            if (tick <= delay)
                continue;
            var applied = tick - delay;
            var state = new PlayerStateSnapshot
            {
                Tick = tick, TransitionId = 3,
                PlayerTwoAppliedInputTick = applied, PlayerTwoInputSessionNonce = 18,
                PlayerTwoX = 5 * applied + (applied > 100 ? -40 : 0),
            };
            Check(!history.Acknowledge(state, 4, 18, out _) &&
                !history.Acknowledge(state, 3, 19, out _), "ACK ajeno afectó la predicción.");
            Check(history.Acknowledge(state, 3, 18, out var error), "Falta la muestra del ACK.");
            Check(!history.Acknowledge(state, 3, 18, out _), "ACK repetido.");
            history.Step(1f / 60, true, out var dx, out var dy);
            if (applied <= 100)
                Check(dx == 0 && error == 0, "El RTT por sí solo hizo retroceder al invitado.");
            Check(Math.Abs(dx) <= 4.001f && dy == 0, "Corrección fuera de límites.");
            shifted += dx;
            Check(shifted >= -40.01f, "La misma deriva se descontó dos veces.");
        }
        Check(Math.Abs(shifted + 40) <= 7.01f, "No convergió la corrección tras deriva.");
        history.Reset();
        history.Step(1f / 60, false, out var x, out var y);
        Check(x == 0 && y == 0, "Corrección pendiente tras reiniciar.");
        var ack = new PlayerStateSnapshot
        {
            PlayerTwoAppliedInputTick = 1, PlayerTwoInputSessionNonce = 18,
            TransitionId = 3, PlayerTwoX = 44, PlayerTwoY = 30,
        };
        Check(!history.Acknowledge(ack, 3, 18, out _), "Sobrevivió un tick de otra vida.");
        history.Record(Input(1), 0, 0, true);
        Check(history.Acknowledge(ack, 3, 18, out _), "Falta la predicción del dash.");
        history.Step(1f / 60, false, out x, out y);
        Check(x == 0 && y == 0, "Corrección en mitad de un dash desfasado.");
    }

    private static void Contacts()
    {
        var hazard = new GoopyBox(-80, -40, 10, 30);
        var original = new GoopyBox(-10, -10, 10, 10);
        var window = GoopyContact.ReviewMilliseconds(285);
        Check(GoopyContact.ReviewMilliseconds(40) == 0 && window == 142 &&
            GoopyContact.ReviewMilliseconds(1200) == 160, "Ventana de revisión inválida.");
        bool Review(float guestX, float guestY, float hostX, float hostY,
            bool gap = false, bool stale = false, bool late = false,
            bool neutral = false, bool crossing = false, bool hit = false,
            bool missingPhysics = false, bool secondBox = false, bool lateEx = false)
        {
            var hazardBoxes = secondBox ? new[] { hazard, new GoopyBox(21, 0, 88, 99) } :
                new[] { hazard };
            var baseline = Input(1);
            if (neutral)
                baseline.Horizontal = 0;
            var review = new GoopyContact(hazardBoxes, original, baseline, window);
            var applied = baseline;
            for (uint tick = 2; tick <= 10; ++tick)
            {
                if (gap && tick == 4)
                    continue;
                var frame = Input(tick);
                frame.PredictedX = late && tick < 10 ? 0 : guestX * (tick - 1) / 8;
                frame.PredictedY = guestY * (tick - 1) / 8;
                if (neutral)
                    frame.Horizontal = 0;
                if (guestY > 0)
                    frame.Held |= InputButtons.Jump;
                if (stale && tick == 8)
                    frame.GoopyTransitionId++;
                if (crossing)
                    frame.Held |= InputButtons.Dash;
                if (hit)
                    frame.PredictedMotion = InputFrame.PredictedHit;
                if (tick == 10 && lateEx)
                    frame.PredictedMotion = InputFrame.PredictedUsingSuper;
                review.Observe(frame);
                if (!missingPhysics || tick < 8)
                    applied = frame;
            }
            return review.Escaped(applied, original.Offset(hostX, hostY), hostX, hostY);
        }
        Check(Review(38, 0, 42, 0), "Se perdió la esquiva lateral.");
        Check(Review(0, 60, 0, 64), "Se perdió el salto a tiempo.");
        Check(Review(38, 0, 42, 0, lateEx: true), "EX posterior anuló una esquiva.");
        Check(!Review(0, 0, 0, 0), "Una P2 inmóvil evitó daño.");
        Check(!Review(38, 0, 42, 0, late: true), "Esquiva tardía válida.");
        Check(!Review(38, 0, 42, 0, stale: true), "Se mezclaron escenas.");
        Check(!Review(38, 0, 42, 0, gap: true), "Se usaron entradas incompletas.");
        Check(!Review(38, 0, 42, 0, neutral: true), "Esquiva sin controles.");
        Check(!Review(-130, 0, -130, 0, crossing: true), "Dash atravesó al jefe.");
        Check(!Review(38, 0, 42, 0, hit: true), "Se usó un retroceso para esquivar.");
        Check(!Review(38, 0, 42, 0, missingPhysics: true), "Control sin procesar.");
        Check(!Review(38, 0, 42, 0, secondBox: true), "Se ignoró un segundo collider.");
        Check(!Review(38, 0, 0, 0) && !Review(0, 0, 42, 0), "Bastó una sola PC.");
        Check(!Review(380, 0, 42, 0), "Se aceptó una posición no corroborada.");
    }
}
