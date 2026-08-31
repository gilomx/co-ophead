using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Coophead.Patches
{
    // La burbuja reflejada nunca avanza Dialoguer ni confirma/cancela con el
    // mando local. Su estado visible llega exclusivamente en UiStateSnapshot.
    [HarmonyPatch(typeof(SpeechBubble), "Update")]
    internal static class ClientMirroredSpeechBubbleUpdatePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(SpeechBubble __instance)
        {
            return !MapUiSynchronizer.ShouldSuppressClientSpeechBubble(
                __instance);
        }
    }

    // show_cr procesa arriba/abajo por su cuenta. Durante cada paso de una
    // lista reflejada se fuerza waiting para saltar esa lectura, y despues se
    // restaura seleccion/cursor desde el ultimo snapshot del host.
    [HarmonyPatch]
    internal static class ClientMirroredSpeechBubbleCoroutinePatch
    {
        private static FieldInfo bubbleField;

        private static MethodBase TargetMethod()
        {
            var nested = typeof(SpeechBubble).GetNestedTypes(
                BindingFlags.Public | BindingFlags.NonPublic);
            for (var i = 0; i < nested.Length; i++)
            {
                if (nested[i].Name.IndexOf("<show_cr>",
                    StringComparison.Ordinal) < 0)
                    continue;
                bubbleField = AccessTools.Field(nested[i], "$this");
                return AccessTools.Method(nested[i], "MoveNext",
                    Type.EmptyTypes);
            }
            return null;
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(object __instance, out bool __state)
        {
            var bubble = bubbleField == null || __instance == null ? null :
                bubbleField.GetValue(__instance) as SpeechBubble;
            __state = MapUiSynchronizer.BeginClientSpeechCoroutineStep(
                bubble);
        }

        private static void Postfix(bool __state)
        {
            MapUiSynchronizer.EndClientSpeechCoroutineStep(__state);
        }

        private static Exception Finalizer(Exception __exception,
            bool __state)
        {
            MapUiSynchronizer.EndClientSpeechCoroutineStep(__state);
            return __exception;
        }
    }

    // Incluso antes de recibir el primer snapshot, el invitado no puede abrir
    // una pausa local ni pausar fisicamente su simulacion.
    [HarmonyPatch(typeof(AbstractPauseGUI), "UpdateInput")]
    internal static class ClientLocalPauseOpenAuthorityPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(AbstractPauseGUI __instance)
        {
            return !(__instance is LevelPauseGUI) ||
                !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }

    // LevelPauseGUI lee seleccion/confirmacion fuera de UpdateInput. Al estar
    // reflejado se omite todo ese Update; el synchronizer pinta la seleccion.
    [HarmonyPatch(typeof(LevelPauseGUI), "Update")]
    internal static class ClientMirroredPauseUpdatePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ClientMirroredPauseActive;
        }
    }

    [HarmonyPatch(typeof(MapDialogueInteraction), "Activate", new[]
    {
        typeof(MapPlayerController)
    })]
    internal static class ClientDialogueActivationAuthorityPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }

    // Defensa final: ninguna ruta residual puede arrancar, continuar o cerrar
    // el grafo Dialoguer en un cliente conectado.
    [HarmonyPatch]
    internal static class ClientDialoguerAuthorityPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var methods = typeof(Dialoguer).GetMethods(BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.Static);
            for (var i = 0; i < methods.Length; i++)
            {
                var name = methods[i].Name;
                if (name == "StartDialogue" || name == "ContinueDialogue" ||
                    name == "EndDialogue")
                    yield return methods[i];
            }
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }

    [HarmonyPatch(typeof(AbstractMapSceneStartUI), "LoadLevel")]
    internal static class ClientStartUiLoadAuthorityPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }

    // Los loaders concretos no comparten siempre la misma implementacion de
    // Activate; se parchea cada override declarado con la firma comprobada.
    [HarmonyPatch]
    internal static class ClientMapLoaderActivationAuthorityPatch
    {
        private static readonly string[] LoaderTypeNames =
        {
            "MapBakeryLoader",
            "MapDiceGateSceneLoader",
            "MapLevelLoader",
            "MapLevelLoaderChaliceTutorial",
            "MapSceneLoader",
            "MapShopLoader",
            "MapTutorialLoader",
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            const BindingFlags flags = BindingFlags.Instance |
                BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;
            for (var i = 0; i < LoaderTypeNames.Length; i++)
            {
                var type = AccessTools.TypeByName(LoaderTypeNames[i]);
                if (type == null)
                    continue;
                var method = type.GetMethod("Activate", flags, null,
                    new[] { typeof(MapPlayerController) }, null);
                if (method != null)
                    yield return method;
            }
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            return !MapUiSynchronizer.ShouldBlockClientAuthorityActivation;
        }
    }
}
