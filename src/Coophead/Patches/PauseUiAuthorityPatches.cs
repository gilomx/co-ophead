using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Coophead.Patches
{
    // La pausa reflejada conserva su Update/animacion, pero no vuelve a leer el
    // mando local: el host es quien decide la seleccion que se muestra.
    [HarmonyPatch]
    internal static class MirroredPauseInputAuthorityPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var method = FindDeclaredParameterlessMethod(
                typeof(AbstractPauseGUI), "UpdateInput");
            if (method != null)
                yield return method;
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !PauseUiAuthorityGuard.ShouldBlockMirroredInput;
        }

        private static MethodInfo FindDeclaredParameterlessMethod(
            Type type, string name)
        {
            return type.GetMethod(name,
                BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
        }
    }

    // Estas hojas realizan cargas, abandonos o cierre del proceso. Aunque una
    // llamada se cuele fuera del flujo visual reflejado, nunca debe ejecutarse
    // en el cliente conectado.
    [HarmonyPatch]
    internal static class ClientPauseDestructiveActionAuthorityPatch
    {
        private static readonly string[] LevelActions =
        {
            "Restart",
            "Exit",
            "Player2Leave",
            "ExitToTitle",
            "ExitToDesktop"
        };

        private static readonly string[] CutsceneActions =
        {
            "Restart",
            "StartNewGame"
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var method in FindDeclaredParameterlessMethods(
                typeof(LevelPauseGUI), LevelActions))
                yield return method;

            foreach (var method in FindDeclaredParameterlessMethods(
                typeof(CutscenePauseGUI), CutsceneActions))
                yield return method;
        }

        // Debe adelantarse a PlayerTwoSessionLeavePatch: devolver false aqui
        // evita que ese otro Prefix cierre la sesion antes de omitir el original.
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !PauseUiAuthorityGuard.ShouldBlockClientDestructiveAction;
        }

        private static IEnumerable<MethodBase> FindDeclaredParameterlessMethods(
            Type type, string[] names)
        {
            const BindingFlags flags = BindingFlags.Instance |
                BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            for (var i = 0; i < names.Length; i++)
            {
                var method = type.GetMethod(names[i], flags,
                    null, Type.EmptyTypes, null);
                if (method != null)
                    yield return method;
            }
        }
    }

    // La pausa de cinemática puede permanecer local, pero aceptar "Skip" no
    // debe ejecutar OnCutsceneOver ni adelantar progreso sólo en el invitado.
    [HarmonyPatch(typeof(Cutscene), "Skip", new Type[0])]
    internal static class ClientCutsceneSkipAuthorityPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }

    internal static class PauseUiAuthorityGuard
    {
        internal static bool ShouldBlockMirroredInput
        {
            get
            {
                return IsConnectedClient &&
                    MapUiSynchronizer.ClientMirroredPauseActive;
            }
        }

        internal static bool ShouldBlockClientDestructiveAction
        {
            get { return IsConnectedClient; }
        }

        private static bool IsConnectedClient
        {
            get
            {
                return RemoteInputLab.IsClientSession &&
                    RemoteInputLab.IsConnected;
            }
        }
    }
}
