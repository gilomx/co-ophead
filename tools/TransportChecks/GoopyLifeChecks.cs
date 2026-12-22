using Coophead;
using Coophead.Transport;
using Life = Coophead.AuthoritativePlayerLifeState;

internal static class GoopyLifeChecks
{
    internal static void Run()
    {
        // El parry local podía poner HP=1 antes de llegar los frames del host.
        // La confirmación acumulada de Dead no debe volver a generar el alma.
        Cycle(1, Life.Alive, Life.Dead, Life.Dead, Life.Dead, Life.Reviving,
            Life.Reviving, Life.Alive, Life.Alive);
        Cycle(1, Life.Alive, Life.Dead, Life.Alive, Life.Alive);
        Cycle(2, Life.Alive, Life.Dead, Life.Reviving, Life.Alive, Life.Dead,
            Life.Dead, Life.Reviving, Life.Alive);
        if (!GoopyLifeSync.ShouldApplyDamage(Life.Alive, Life.Alive, 3, 2) ||
            GoopyLifeSync.ShouldApplyDamage(Life.Dead, Life.Dead, 1, 0) ||
            GoopyLifeSync.ShouldApplyDamage(Life.Dead, Life.Reviving, 1, 0))
            throw new Exception("Daño repetido o golpe normal descartado.");
        var snapshot = new PlayerStateSnapshot
        {
            PresentMask = 3, DeadMask = 2, PlayerTwoMotionFlags = PlayerMotionFlags.Hit,
            TransitionId = 7,
        };
        if (!GoopyLifeSync.AcceptsPlayerState(snapshot, 7, false) ||
            GoopyLifeSync.AcceptsPlayerState(snapshot, 7, true) ||
            GoopyLifeSync.AcceptsPlayerState(snapshot, 6, false) ||
            GoopyLifeSync.AcceptsPlayerState(snapshot, 0, false))
            throw new Exception("Se aceptó una muerte fuera del intento actual o después del KO.");
        if (GoopyLifeSync.CanReconcileImpact(snapshot))
            throw new Exception("Se aplicó retroceso al morir.");
        snapshot.DeadMask = 0;
        snapshot.PlayerTwoMotionFlags |= PlayerMotionFlags.Reviving;
        if (GoopyLifeSync.CanReconcileImpact(snapshot))
            throw new Exception("El golpe mortal interrumpió el rebote de la reanimación.");
        snapshot.PlayerTwoMotionFlags = PlayerMotionFlags.Hit;
        if (!GoopyLifeSync.CanReconcileImpact(snapshot))
            throw new Exception("Se descartó un nuevo golpe tras revivir.");
        Console.WriteLine("Goopy: muerte repetida, reanimación, pérdida de transición y retroceso OK");
    }

    private static void Cycle(int expected, params Life[] states)
    {
        var deaths = 0;
        var revives = 0;
        var previous = Life.Unknown;
        foreach (var current in states)
        {
            // Forzar la discrepancia local en cada repetición de Dead.
            if (GoopyLifeSync.ShouldApplyDamage(previous, current, 1, current == Life.Dead ? 0 : 1))
                deaths++;
            if (GoopyLifeSync.ShouldBeginRevive(previous, current))
                revives++;
            previous = current;
        }
        if (deaths != expected || revives != expected)
            throw new Exception($"Se esperaban {expected} ciclos y se recibieron {deaths}/{revives}.");
    }
}
