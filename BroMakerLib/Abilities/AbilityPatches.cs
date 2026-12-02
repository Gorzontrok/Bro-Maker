using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using UnityEngine;

namespace BroMakerLib.Abilities
{
    [HarmonyPatch(typeof(BoondockBro), "ReduceLives")]
    internal static class BoondockBro_ReduceLives_Patch
    {
        private static bool Prefix(BoondockBro __instance)
        {
            if (__instance.GetFieldValue<bool>("_diedFromOOB"))
            {
                return true;
            }
            if (__instance.isLeadBro || __instance.leadingBro == null || (object)__instance.leadingBro is BoondockBro)
            {
                return true;
            }
            BoondockBroSpecial special = BoondockBroSpecial.GetLeadBoondockSpecial(__instance.leadingBro);
            if (special != null)
            {
                special.TrailingBro = null;
                special.SetEnraged(true);
            }
            if (__instance.connollyBro != null)
            {
                __instance.connollyBro.SetEnraged(true);
            }
            if (__instance.IsMine)
            {
                HeroController.SetAvatarDead(__instance.playerNum, __instance.usePrimaryAvatar);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(BillyConnolly), "ReduceLives")]
    internal static class BillyConnolly_ReduceLives_Patch
    {
        private static bool Prefix(BillyConnolly __instance)
        {
            if (__instance.leadingBro == null || (object)__instance.leadingBro is BoondockBro)
            {
                return true;
            }
            BoondockBroSpecial special = BoondockBroSpecial.GetLeadBoondockSpecial(__instance.leadingBro);
            if (special != null)
            {
                special.SetEnraged(true);
                if (special.TrailingBro != null)
                {
                    special.TrailingBro.SetEnraged(true);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(ZipLine), "CheckUnits")]
    internal static class ZipLine_CheckUnits_Patch
    {
        private static void Postfix(ZipLine __instance)
        {
            for (int i = 0; i < 4; i++)
            {
                if (HeroController.players[i] == null || !HeroController.IsPlaying(i) || HeroController.players[i].character == null)
                {
                    continue;
                }
                BoondockBroSpecial special = BoondockBroSpecial.GetLeadBoondockSpecial(HeroController.players[i].character);
                if (special == null || special.ownerIsBoondock || special.TrailingBro == null)
                {
                    continue;
                }
                if (__instance.ShouldUnitAttach(special.TrailingBro))
                {
                    __instance.AttachUnit(special.TrailingBro);
                }
                if (special.ConnollyBro != null && __instance.ShouldUnitAttach(special.ConnollyBro))
                {
                    __instance.AttachUnit(special.ConnollyBro);
                }
            }
        }
    }

    [HarmonyPatch(typeof(LevelEventAction), "Start")]
    internal static class LevelEventAction_Start_Patch
    {
        private static void Postfix(LevelEventActionInfo ___info)
        {
            if (___info.levelActionType != LevelEventActionType.TeleportBros)
            {
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (!HeroController.IsPlaying(i) || HeroController.players[i] == null || HeroController.players[i].character == null)
                {
                    continue;
                }
                BoondockBroSpecial special = BoondockBroSpecial.GetLeadBoondockSpecial(HeroController.players[i].character);
                if (special == null || special.ownerIsBoondock)
                {
                    continue;
                }
                for (int j = 0; j < 2; j++)
                {
                    BoondockBro companion = j == 0 ? special.TrailingBro : special.ConnollyBro;
                    if (companion != null)
                    {
                        companion.SetXY(Map.GetBlocksX(___info.pos.collumn + i), Map.GetBlocksY(___info.pos.row));
                        companion.ClearAllInput();
                        companion.ClearInputs();
                    }
                }
            }
        }
    }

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
