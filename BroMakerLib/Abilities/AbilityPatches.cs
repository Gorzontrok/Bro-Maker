using BroMakerLib.CustomObjects;
using BroMakerLib.Vanilla.Melees;
using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using UnityEngine;

namespace BroMakerLib.Abilities
{
    // Routes a returning boomerang to a firer hosting BroMaxSpecial, which vanilla's `firedBy as BroMax` cast never reaches.
    [HarmonyPatch(typeof(Boomerang), "ReturnBoomerang")]
    internal static class Boomerang_ReturnBoomerang_Patch
    {
        private static bool Prefix(Boomerang __instance)
        {
            if (__instance.firedBy == null)
            {
                return true;
            }

            IAbilityOwner customHero = __instance.firedBy as IAbilityOwner;
            if (customHero == null || !(customHero.SpecialAbility is BroMaxSpecial broMaxSpecial))
            {
                return true;
            }

            broMaxSpecial.owner.SpecialAmmo++;
            if (!customHero.UsingSpecial)
            {
                customHero.UsingSpecial = true;
                broMaxSpecial.catchFrame = broMaxSpecial.catchAnimationFrameCount;
                broMaxSpecial.grabbingBoomerang = true;
                customHero.ChangeFrame();
            }
            Sound.GetInstance().PlaySoundEffectAt(__instance.soundHolder.powerUp, 0.7f, __instance.transform.position, 0.95f + (Random.value * 0.1f), true, false, false, 0f);
            __instance.CallMethod("DeregisterProjectile");
            Object.Destroy(__instance.gameObject);
            return false;
        }
    }

    // Routes a caught chakram to a firer hosting XebroSpecial, which vanilla's `firedBy as Xebro` cast never reaches.
    [HarmonyPatch(typeof(Chakram), "RunChakramCatch")]
    internal static class Chakram_RunChakramCatch_Patch
    {
        private static bool Prefix(Chakram __instance)
        {
            if (__instance.firedBy == null)
            {
                return true;
            }

            IAbilityOwner customHero = __instance.firedBy as IAbilityOwner;
            if (customHero == null || !(customHero.SpecialAbility is XebroSpecial xebroSpecial))
            {
                return __instance.firedBy is Xebro;
            }

            TestVanDammeAnim hero = __instance.firedBy as TestVanDammeAnim;
            float num = hero.X - __instance.X;
            float num2 = hero.Y + 10f - __instance.Y;
            if (Mathf.Abs(num) < 9f && Mathf.Abs(num2) < 14f)
            {
                if (xebroSpecial.meleeTypeOverridden)
                {
                    xebroSpecial.owner.meleeType = xebroSpecial.meleeTypeBeforeThrow;
                    xebroSpecial.meleeTypeOverridden = false;
                }
                xebroSpecial.owner.SpecialAmmo++;
                xebroSpecial.thrownChakram.Remove(__instance);
                Sound.GetInstance().PlaySoundEffectAt(__instance.soundHolder.special3Sounds, 0.5f, __instance.transform.position, 1f, true, false, false, 0f);
                Object.Destroy(__instance.gameObject);
            }

            return false;
        }
    }

    // Routes a returning sword to a non-BroveHeart firer hosting BroveHeartMelee, which vanilla's `firedBy as BroveHeart` cast never reaches.
    [HarmonyPatch(typeof(BroveheartSword), "ReturnSword")]
    internal static class BroveheartSword_ReturnSword_Patch
    {
        private static bool Prefix(BroveheartSword __instance)
        {
            if (__instance.firedBy == null || __instance.firedBy is BroveHeart)
            {
                return true;
            }

            IAbilityOwner customHero = __instance.firedBy as IAbilityOwner;
            if (customHero == null || !(customHero.MeleeAbility is BroveHeartMelee broveHeartMelee))
            {
                return true;
            }

            broveHeartMelee.SetDisarmed(false);
            if (customHero.DoingMelee)
            {
                broveHeartMelee.owner.frame = 0;
                customHero.CancelMelee();
            }
            Sound.GetInstance().PlaySoundEffectAt(__instance.soundHolder.powerUp, 0.7f, __instance.transform.position, 0.95f + (Random.value * 0.1f), true, false, false, 0f);
            __instance.CallMethod("DeregisterProjectile");
            Object.Destroy(__instance.gameObject);
            return false;
        }
    }

    // Rotors.Update only recognizes a native Brominator in brominatorMode, so a cross-bro owner in metal mode would pass through the rotors unnoticed.
    [HarmonyPatch(typeof(Rotors), "Update")]
    internal static class Rotors_Update_Patch
    {
        private static void Postfix(Mookopter ___mookKopter, BoxCollider ___boxCollider)
        {
            foreach (Player player in HeroController.players)
            {
                if (player == null || player.character == null || player.character is Brominator)
                {
                    continue;
                }

                IAbilityOwner customHero = player.character as IAbilityOwner;
                if (customHero == null)
                {
                    continue;
                }

                if (!(customHero.SpecialAbility is BrominatorSpecial brominatorSpecial) || !brominatorSpecial.BrominatorMode)
                {
                    continue;
                }

                TestVanDammeAnim character = player.character;
                if (___boxCollider.bounds.Contains(character.transform.position))
                {
                    ___mookKopter.Damage(___mookKopter.health, DamageType.Crush, character.xI, character.yI, (int)Mathf.Sign(character.xI), character, character.X, character.Y);
                }
            }
        }
    }

    [HarmonyPatch(typeof(VanDammeBro), "CalculateKickForce")]
    internal static class VanDammeBro_CalculateKickForce_Patch
    {
        private static void Postfix(VanDammeBro __instance, ref float __result)
        {
            if (__instance is BroniversalSoldier)
            {
                return;
            }
            IAbilityOwner customHero = __instance as IAbilityOwner;
            if (customHero != null && customHero.SpecialAbility is BroniversalSoldierSpecial serum && serum.SerumFrenzy)
            {
                __result *= serum.frenzyKickForceMultiplier;
            }
        }
    }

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
