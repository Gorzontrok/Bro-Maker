using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using UnityEngine;

namespace BroMakerLib.Abilities
{
    // Gives enemies the hologram of a bro hosting SnakeBroskinSpecial as its position, which vanilla reads only off a SnakeBroskin's own field.
    [HarmonyPatch(typeof(HeroController), "GetPlayerPosition")]
    internal static class HeroController_GetPlayerPosition_Patch
    {
        private static bool Prefix(int playerNum, ref Vector3 __result)
        {
            if (playerNum > 3)
            {
                return true;
            }
            if (playerNum < 0)
            {
                playerNum = HeroController.GetFirstHeroAlive();
            }
            Player player = HeroController.players[playerNum];
            if (player == null || player.character == null)
            {
                return true;
            }
            GrenadeHologram hologram = SnakeBroskinSpecial.GetHologram(player.character);
            if (hologram != null && hologram.hologramActive)
            {
                __result = hologram.transform.position;
                return false;
            }
            return true;
        }
    }

    // Gives the hologram of a bro hosting SnakeBroskinSpecial as its position, which vanilla reads only off a SnakeBroskin's own field.
    [HarmonyPatch(typeof(Player), "GetCharacterPosition")]
    internal static class Player_GetCharacterPosition_Patch
    {
        private static bool Prefix(Player __instance, ref Vector3 __result)
        {
            if (__instance.character == null)
            {
                return true;
            }
            GrenadeHologram hologram = SnakeBroskinSpecial.GetHologram(__instance.character);
            if (hologram != null && hologram.hologramActive)
            {
                __result = hologram.transform.position;
                return false;
            }
            return true;
        }
    }

    // Counts a bro hosting SnakeBroskinSpecial as being the way its hologram is, which vanilla checks only for a SnakeBroskin's own hologram.
    [HarmonyPatch(typeof(Player), "IsThisWay")]
    internal static class Player_IsThisWay_Patch
    {
        private static void Postfix(Player __instance, float x, int xDirection, ref bool __result)
        {
            if (__result || __instance.character == null || !__instance.character.IsAlive())
            {
                return;
            }
            GrenadeHologram hologram = SnakeBroskinSpecial.GetHologram(__instance.character);
            if (hologram != null && Mathf.Sign(hologram.transform.position.x - x) == Mathf.Sign(xDirection))
            {
                __result = true;
            }
        }
    }
}
