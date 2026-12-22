using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Coophead.Patches
{
    // Awake copia CurrentMode y crea la vida, las fases y el objetivo de tiempo.
    // Un cambio de menú tardío debe quedar resuelto antes de ese punto.
    [HarmonyPatch(typeof(Level), "Awake")]
    internal static class SlimeLevelDifficultyPatch
    {
        private static void Prefix(Level __instance)
        {
            if (__instance is SlimeLevel)
                RemoteInputLab.RestoreSlimeTransitionMode();
        }
    }

    // El invitado conserva los objetos de las tres formas, pero no ejecuta su IA.
    // La forma, posición y animación visibles llegan desde el host en LateUpdate.
    [HarmonyPatch]
    internal static class SlimeClientSimulationPatches
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var methods = new[]
            {
                AccessTools.Method(typeof(SlimeLevel), "OnLevelStart"),
                AccessTools.Method(typeof(SlimeLevelSlime), "StartJump"),
                AccessTools.Method(typeof(SlimeLevelSlime), "StartPunch"),
                AccessTools.Method(typeof(SlimeLevelSlime), "Transform"),
                AccessTools.Method(typeof(SlimeLevelSlime), "TurnBig"),
                AccessTools.Method(typeof(SlimeLevelSlime), "DeathTransform"),
                AccessTools.Method(typeof(SlimeLevelSlime), "Explode"),
                AccessTools.Method(typeof(SlimeLevelSlime), "PunchTurn"),
                AccessTools.Method(typeof(SlimeLevelSlime), "OnBossDeath"),
                AccessTools.Method(typeof(SlimeLevelSlime), "OnCollisionPlayer"),
                AccessTools.Method(typeof(SlimeLevelTombstone), "StartIntro"),
                AccessTools.Method(typeof(SlimeLevelTombstone), "StartMove"),
                AccessTools.Method(typeof(SlimeLevelTombstone), "StartSmash"),
                AccessTools.Method(typeof(SlimeLevelTombstone), "OnBossDeath"),
                AccessTools.Method(typeof(SlimeLevelTombstone), "OnCollisionPlayer"),
            };
            for (var i = 0; i < methods.Length; i++)
            {
                if (methods[i] != null)
                    yield return methods[i];
            }
        }

        private static bool Prefix()
        {
            return !SlimeBossSynchronizer.ShouldSuppressClientSimulation ||
                SlimeBossSynchronizer.ApplyingAuthoritativeBossEvent;
        }
    }

    // Los proyectiles siguen impactando visualmente, pero el invitado no puede
    // decidir HP, hit-pause ni fases del jefe.
    [HarmonyPatch]
    internal static class SlimeBossDamageReceiverPatches
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(DamageReceiver), "TakeDamage");
            yield return AccessTools.Method(typeof(DamageReceiver),
                "TakeDamageBruteForce");
        }

        private static bool Prefix(DamageReceiver __instance)
        {
            if (!SlimeBossSynchronizer.ShouldSuppressClientSimulation ||
                __instance == null)
                return true;
            return __instance.GetComponent<SlimeLevelSlime>() == null &&
                __instance.GetComponent<SlimeLevelTombstone>() == null;
        }
    }

    // El parry local puede adelantarse al estado de vida enviado por el host.
    // En Goopy sólo el fantasma confirmado puede iniciar su animación de salida.
    // El evento de fin de animación sigue perteneciendo a Cuphead.
    [HarmonyPatch]
    internal static class GoopyGhostRevivePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerDeathEffect), "OnParrySwitch");
            yield return AccessTools.Method(typeof(PlayerDeathEffect), "ReviveOutOfFrame");
        }

        private static bool Prefix(PlayerDeathEffect __instance)
        {
            return SlimeBossSynchronizer.AllowGhostRevive(__instance);
        }
    }

    // El contacto que ve el invitado puede llevar hasta un RTT de diferencia. Sólo
    // se reproduce el golpe cuando aparece en el snapshot autoritativo del host.
    [HarmonyPatch(typeof(PlayerDamageReceiver), "TakeDamage")]
    internal static class SlimePlayerDamageReceiverPatch
    {
        private static bool Prefix(PlayerDamageReceiver __instance, DamageDealer.DamageInfo __0)
        {
            // Al terminar el combate, no dejar que un último contacto de Goopy
            // pase al receptor nativo al cerrarse la ventana de revisión.
            if (GoopyCollisionScope.Source != null && RemoteInputLab.IsConnected &&
                SlimeBossSynchronizer.FightEnding)
                return false;
            return !SlimeBossSynchronizer.ShouldSuppressLocalPlayerDamage &&
                !GoopyCombatSync.DeferContact(GoopyCollisionScope.Source, __instance, __0);
        }
    }

    // DamageInfo no contiene el atacante. La llamada síncrona desde estos dos
    // métodos identifica sólo el daño por contacto del jefe y de su lápida.
    [HarmonyPatch]
    internal static class GoopyCollisionScope
    {
        internal static UnityEngine.Component Source;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SlimeLevelSlime), "OnCollisionPlayer");
            yield return AccessTools.Method(typeof(SlimeLevelTombstone), "OnCollisionPlayer");
        }

        private static void Prefix(UnityEngine.Component __instance, out UnityEngine.Component __state)
        {
            __state = Source;
            Source = __instance;
        }

        private static void Finalizer(UnityEngine.Component __state)
        {
            Source = __state;
        }
    }

    [HarmonyPatch(typeof(LevelPlayerMotor), "FixedUpdate")]
    internal static class GoopyPlayerMotorPatch
    {
        private static void Postfix(LevelPlayerMotor __instance)
        {
            GoopyCombatSync.MotorCompleted(__instance);
        }
    }
}
