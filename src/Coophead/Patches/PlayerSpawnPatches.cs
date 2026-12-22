using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Coophead.Patches
{
    [HarmonyPatch(typeof(PlayerData.PlayerLoadouts), "GetPlayerLoadout")]
    internal static class SessionPlayerLoadoutPatch
    {
        private static void Postfix(PlayerId player,
            ref PlayerData.PlayerLoadouts.PlayerLoadout __result)
        {
            PlayerData.PlayerLoadouts.PlayerLoadout sessionLoadout;
            if (RemoteInputLab.TryGetSessionLoadout(player,
                out sessionLoadout))
                __result = sessionLoadout;
        }
    }

    [HarmonyPatch]
    internal static class SessionEquipmentChangePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var methods = new[]
            {
                AccessTools.Method(typeof(MapEquipUICardBackSelect), "Accept"),
                AccessTools.Method(typeof(MapEquipUICardBackSelect), "Unequip"),
                AccessTools.Method(typeof(MapEquipUICardFront), "Unequip"),
                AccessTools.Method(typeof(PlanePlayerWeaponManager), "HandleWeaponSwitch"),
            };
            foreach (var method in methods)
                if (method != null)
                    yield return method;
        }

        private static bool Prefix()
        {
            return !RemoteInputLab.UsesBasicSessionLoadout;
        }
    }

    [HarmonyPatch(typeof(PlayerManager), "Awake")]
    internal static class PlayerManagerAwakePatch
    {
        private static void Postfix()
        {
            RemoteInputLab.EnsureMultiplayerState();
        }
    }

    [HarmonyPatch(typeof(Map), "Awake")]
    internal static class MapAwakePatch
    {
        private static void Prefix()
        {
            RemoteInputLab.EnsureMultiplayerState();
        }
    }

    [HarmonyPatch(typeof(Map), "CreatePlayers")]
    internal static class MapCreatePlayersPatch
    {
        private static void Prefix()
        {
            RemoteInputLab.EnsureMultiplayerState();
        }
    }

    [HarmonyPatch(typeof(Level), "Start")]
    internal static class LevelStartPatch
    {
        private static void Prefix()
        {
            RemoteInputLab.EnsureMultiplayerState();
        }
    }

    [HarmonyPatch(typeof(Level), "CreatePlayers")]
    internal static class LevelCreatePlayersPatch
    {
        private static void Prefix()
        {
            RemoteInputLab.EnsureMultiplayerState();
        }
    }

    [HarmonyPatch(typeof(PlayerData), "SaveCurrentFile")]
    internal static class ClientSaveProtectionPatch
    {
        private static bool Prefix()
        {
            return !RemoteInputLab.PreventLocalSave;
        }
    }

    [HarmonyPatch(typeof(PlayerData), "Save")]
    internal static class ClientDirectSaveProtectionPatch
    {
        private static bool Prefix()
        {
            return !RemoteInputLab.PreventLocalSave;
        }
    }

    [HarmonyPatch(typeof(PlayerData), "SaveAll")]
    internal static class ClientSaveAllProtectionPatch
    {
        private static bool Prefix()
        {
            return !RemoteInputLab.PreventLocalSave;
        }
    }
}
