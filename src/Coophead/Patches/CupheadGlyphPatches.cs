using HarmonyLib;

namespace Coophead.Patches
{
    [HarmonyPatch(typeof(CupheadInput), "InputDisplayForButton", new[]
    {
        typeof(CupheadButton), typeof(int)
    })]
    internal static class CupheadInputRemoteGlyphFallbackPatch
    {
        private const string RemotePlayerPrompt = "P2";

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(int rewiredPlayerId,
            ref Localization.Translation __result)
        {
            if (!RemoteInputLab.IsHostSession || !RemoteInputLab.IsConnected ||
                rewiredPlayerId != (int)PlayerId.PlayerTwo ||
                !string.IsNullOrEmpty(__result.text))
                return;

            // El host no tiene el mapa físico del control remoto. P2 identifica
            // la interacción sin afirmar qué tecla o botón usa el invitado.
            __result.text = RemotePlayerPrompt;
        }
    }

    [HarmonyPatch(typeof(CupheadGlyph), "Init")]
    internal static class CupheadGlyphClientBindingPatch
    {
        private struct BindingSwapState
        {
            public bool Applied;
            public int OriginalPlayerId;
        }

        private static void Prefix(ref int ___rewiredPlayerId,
            out BindingSwapState __state)
        {
            __state = new BindingSwapState
            {
                Applied = false,
                OriginalPlayerId = ___rewiredPlayerId,
            };
            if (RemoteInputLab.IsClientSession &&
                ___rewiredPlayerId == (int)PlayerId.PlayerTwo)
            {
                __state.Applied = true;
                ___rewiredPlayerId = (int)PlayerId.PlayerOne;
            }
        }

        private static void Postfix(ref int ___rewiredPlayerId,
            BindingSwapState __state)
        {
            RestoreBinding(ref ___rewiredPlayerId, __state);
        }

        private static System.Exception Finalizer(System.Exception __exception,
            ref int ___rewiredPlayerId, BindingSwapState __state)
        {
            // Harmony ejecuta el finalizer incluso si Init lanzó antes del postfix.
            RestoreBinding(ref ___rewiredPlayerId, __state);
            return __exception;
        }

        private static void RestoreBinding(ref int rewiredPlayerId,
            BindingSwapState state)
        {
            if (state.Applied)
                rewiredPlayerId = state.OriginalPlayerId;
        }
    }
}
