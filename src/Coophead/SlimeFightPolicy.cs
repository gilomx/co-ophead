using Coophead.Transport;

namespace Coophead
{
    // Valores de LevelProperties.Slime.States y máscara de actores en la red.
    // La fase cambia al cruzar el umbral de vida, antes que el actor visible.
    internal static class SlimeFightPolicy
    {
        internal const string SceneName = "scene_level_slime";
        internal const byte SmallActor = 1;
        internal const byte BigActor = 2;
        internal const byte TombstoneActor = 4;
        private const byte Main = 0;
        private const byte Generic = 1;
        private const byte BigSlime = 2;
        private const byte Tombstone = 3;

        // WinInstantly en Simple puede confirmar el KO con vida restante.
        // Ending también se activa cuando pierden los jugadores.
        internal static float HostHealth(bool won, float health, float totalHealth)
        {
            return won ? 0f : System.Math.Max(0f, System.Math.Min(health, totalHealth));
        }

        internal static bool Accepts(BossStateSnapshot state, uint transitionId,
            bool simple, float totalHealth)
        {
            var defeated = (state.Flags & BossStateFlags.Defeated) != 0;
            if (transitionId == 0 || state.TransitionId != transitionId ||
                state.TotalHealth != totalHealth || state.ActionState > 3 ||
                defeated != (state.CurrentHealth == 0f))
                return false;

            var actors = state.ActiveActor;
            switch (state.Phase)
            {
                case Main:
                    return actors == SmallActor;
                case Generic:
                    return simple && actors == SmallActor;
                case BigSlime:
                    return actors == SmallActor || actors == BigActor;
                case Tombstone:
                    // Un golpe fuerte puede cruzar dos umbrales antes de TurnBig.
                    return !simple && (actors == SmallActor || actors == BigActor ||
                        actors == (BigActor | TombstoneActor) ||
                        actors == TombstoneActor);
                default:
                    return false;
            }
        }

        internal static byte PrimaryActor(byte actors)
        {
            return (actors & TombstoneActor) != 0 ? TombstoneActor : actors;
        }

        internal static bool ContinuesMotion(BossStateSnapshot previous,
            BossStateSnapshot current)
        {
            return PrimaryActor(previous.ActiveActor) ==
                    PrimaryActor(current.ActiveActor) &&
                previous.ActionState == current.ActionState &&
                (current.Flags & BossStateFlags.Defeated) == 0;
        }
    }
}
