using Coophead.Transport;

namespace Coophead
{
    internal enum AuthoritativePlayerLifeState : byte
    {
        Unknown,
        Alive,
        Dead,
        Reviving,
    }

    internal static class GoopyLifeSync
    {
        internal static bool AcceptsPlayerState(PlayerStateSnapshot state,
            uint sceneEpoch, bool fightEnding)
        {
            // Un reintento conserva el nombre del nivel, pero cambia de transición.
            return !fightEnding && sceneEpoch != 0 && state.TransitionId == sceneEpoch;
        }

        internal static bool ShouldApplyDamage(AuthoritativePlayerLifeState previous,
            AuthoritativePlayerLifeState current, int localHealth, int hostHealth)
        {
            // OnPreRevive puede haber subido la vida local a 1. Una muestra
            // repetida de la misma muerte nunca debe llamar otra vez a TakeDamage.
            return current != AuthoritativePlayerLifeState.Reviving &&
                previous != AuthoritativePlayerLifeState.Dead && hostHealth < localHealth;
        }

        internal static bool ShouldBeginRevive(AuthoritativePlayerLifeState previous,
            AuthoritativePlayerLifeState current)
        {
            // Si se perdió toda la animación en la red, Dead -> Alive también
            // necesita una única salida del fantasma.
            if (previous == AuthoritativePlayerLifeState.Dead)
                return current == AuthoritativePlayerLifeState.Reviving ||
                    current == AuthoritativePlayerLifeState.Alive;
            return current == AuthoritativePlayerLifeState.Reviving &&
                previous != AuthoritativePlayerLifeState.Reviving;
        }

        internal static bool CanReconcileImpact(PlayerStateSnapshot state)
        {
            // El motor inactivo puede seguir indicando Hit durante la reanimación.
            // Limpiarlo al volver a Alive cancelaría el impulso propio de OnRevive.
            return (state.PresentMask & 2) != 0 && (state.DeadMask & 2) == 0 &&
                (state.PlayerTwoMotionFlags & PlayerMotionFlags.Reviving) == 0;
        }
    }
}
