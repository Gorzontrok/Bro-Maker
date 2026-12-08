using System;
using System.Collections.Generic;
using System.Linq;
using BroMakerLib.CustomObjects;
using BroMakerLib.CustomObjects.Projectiles;
using BroMakerLib.Cutscenes;
using BroMakerLib.Extensions;
using BroMakerLib.Infos;
using BroMakerLib.Loaders;
using BroMakerLib.Loggers;
using BroMakerLib.Storages;
using BroMakerLib.Unlocks;
using HarmonyLib;
using UnityEngine;
using BSett = BroMakerLib.Settings;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// ReSharper disable UnusedMember.Local

namespace BroMakerLib
{
    // Automatic spawn
    [HarmonyPatch(typeof(Player), "SpawnHero")]
    internal static class Player_SpawnHero_Patch
    {
        private static void Prefix(Player __instance, ref HeroType nextHeroType)
        {
            if (Main.enabled)
            {
                CustomPockettedSpecial.ClearPockettedSpecials(__instance.playerNum);
                if (BSett.instance.overrideNextBroSpawn)
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = true;
                    nextHeroType = HeroType.Rambro;
                    return;
                }

                if (BSett.instance.disableSpawning)
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = false;
                    return;
                }

                // Force custom bro this level if enabled
                if (BroSpawnManager.ForceCustomThisLevel)
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = true;
                }
                // Don't replace forced bros
                else if (Map.MapData != null && (Map.MapData.forcedBro != HeroType.Random || (Map.MapData.forcedBros != null && Map.MapData.forcedBros.Count() > 0)))
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = false;
                }
                // Handle IronBro spawning
                else if (GameModeController.IsHardcoreMode)
                {
                    if (BSett.instance.automaticSpawn && BroSpawnManager.EnabledBros.Count > 0)
                    {
                        // Check if we're unlocking a bro
                        if (PlayerProgress.Instance.yetToBePlayedUnlockedHeroes.Count() > 0)
                        {
                            if (BSett.instance.onlyCustomInHardcore)
                            {
                                LoadHero.willReplaceBro[__instance.playerNum] = true;

                                PlayerProgress.Instance.yetToBePlayedUnlockedHeroes.Remove(nextHeroType);
                                GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Remove(nextHeroType);
                                if (BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() > 0)
                                {
                                    BroSpawnManager.RescuingHardcoreBro = true;
                                    LoadHero.playCutscene = true;
                                }
                            }
                            else
                            {
                                // Probability of a custom bro being unlocked should be the number of custom bros / (number of custom bros + notUnlocked vanilla bros + dead vanilla bros)
                                // We add 1 because the chosen bro will have already been added to the available bros
                                LoadHero.willReplaceBro[__instance.playerNum] = Random.value <= BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() /
                                    (BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() + PlayerProgress.Instance.unlockedHeroes.Count() -
                                        GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Count() -
                                        GameState.Instance.currentWorldmapSave.hardcoreModeDeadBros.Count() + 1.0f);

                                // If replacing hero, remove previously unlocked one from available bros
                                if (LoadHero.willReplaceBro[__instance.playerNum])
                                {
                                    PlayerProgress.Instance.yetToBePlayedUnlockedHeroes.Remove(nextHeroType);
                                    GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Remove(nextHeroType);
                                    BroSpawnManager.RescuingHardcoreBro = true;
                                    LoadHero.playCutscene = true;
                                }
                            }
                        }
                        else if (BSett.instance.onlyCustomInHardcore)
                        {
                            // Check if this is the first character being spawned
                            if (BroSpawnManager.HardcoreAvailableBros.Count() == 0)
                            {
                                // We use this function to add a character to the pool to start with
                                BroSpawnManager.RescuingHardcoreBro = true;
                                BroSpawnManager.GetRandomSpawnableBro();
                            }
                            LoadHero.willReplaceBro[__instance.playerNum] = true;
                        }
                        else if (BroSpawnManager.HardcoreAvailableBros.Count() > 0)
                        {
                            LoadHero.willReplaceBro[__instance.playerNum] = Random.value <= BroSpawnManager.HardcoreAvailableBros.Count() /
                                ((float)BroSpawnManager.HardcoreAvailableBros.Count() + GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Count());
                        }
                    }
                }
                // Check if we just unlocked a custom bro
                else if (BroUnlockManager.HasPendingUnlockedBro())
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = true;
                    LoadHero.willPlayCutscene[__instance.playerNum] = true;
                }
                // Handle normal spawning
                else if (BSett.instance.automaticSpawn && BroSpawnManager.EnabledBros.Count > 0)
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = Random.value <= BroSpawnManager.CalculateSpawnProbability() / 100.0f;
                }

                if (LoadHero.willReplaceBro[__instance.playerNum])
                {
                    // Ensure player doesn't spawn as boondock bros
                    nextHeroType = HeroType.Rambro;
                }
                LoadHero.playerNum = __instance.playerNum;
            }

        }

        private static void Postfix(Player __instance)
        {
            try
            {
                if (Main.enabled && LoadHero.willReplaceBro[__instance.playerNum])
                {
                    LoadHero.willReplaceBro[__instance.playerNum] = false;

                    StoredHero choice;
                    try
                    {
                        choice = BroSpawnManager.GetRandomSpawnableBro(true);
                    }
                    catch (Exception e)
                    {
                        BMLogger.Error("Failed to choose a custom bro to spawn, keeping the vanilla bro", e);
                        BroSpawnManager.RestoreVanillaSpawn(__instance);
                        return;
                    }

                    if (choice == null)
                    {
                        BMLogger.Error("No spawnable custom bro was found, keeping the vanilla bro");
                        BroSpawnManager.RestoreVanillaSpawn(__instance);
                        return;
                    }

                    LoadHero.spawningCustomBro[__instance.playerNum] = true;
                    LoadHero.willPlayCutscene[__instance.playerNum] = false;
                    LoadHero.anyCustomSpawning = true;

                    TestVanDammeAnim bro;
                    try
                    {
                        if (BroSpawnManager.LastSpawnWasUnlock)
                        {
                            CustomBroInfo info = choice.GetInfo();
                            BroUnlockConfig unlockConfig = info?.UnlockConfig;

                            if (info.Cutscene.Count > 0 && info.Cutscene[0].playCutsceneOnFirstSpawn)
                            {
                                LoadHero.playCutscene = true;
                            }
                        }

                        LoadHero.spawnFromPlayer = __instance.rescuingThisBro != null;

                        bro = choice.LoadBro(__instance.playerNum);
                        if (bro != null && LoadHero.playCutscene)
                        {
                            CustomIntroCutscene cutscene = BroMakerUtilities.GetVariantValue(choice.GetInfo().Cutscene, (bro as ICustomHero).CurrentVariant);
                            if (cutscene != null)
                            {
                                CustomCutsceneController.LoadHeroCutscene(cutscene);
                            }
                        }
                    }
                    finally
                    {
                        __instance.changingBroFromTrigger = false;
                        LoadHero.spawningCustomBro[__instance.playerNum] = false;
                        LoadHero.anyCustomSpawning = false;
                        LoadHero.broBeingRescued = false;
                        LoadHero.playCutscene = false;
                    }

                    if (bro == null)
                    {
                        BMLogger.Log($"Custom bro '{choice.name}' failed to load, keeping the vanilla bro");
                        BroSpawnManager.RestoreVanillaSpawn(__instance);
                    }
                }
            }
            catch (Exception e)
            {
                BMLogger.Error("Failed to spawn a custom bro in place of the vanilla bro", e);
            }
        }
    }

    // Fix vanilla bro being visible for 1 frame in certain spawning situations
    [HarmonyPatch(typeof(Player), "InstantiateHero")]
    internal static class Player_InstantiateHero_Patch
    {
        private static void Postfix(Player __instance, ref TestVanDammeAnim __result)
        {
            // If mod is disabled or if we aren't loading a custom character don't disable
            if (!Main.enabled || !LoadHero.willReplaceBro[__instance.playerNum])
            {
                return;
            }

            __result.gameObject.SetActive(false);
        }
    }

    [HarmonyPatch(typeof(Map), "AddBroToHeroTransport")]
    internal static class Map_AddBroToHeroTransport_Patch
    {
        private static bool Prefix(ref TestVanDammeAnim Bro)
        {
            // If mod is disabled or if we aren't loading a custom character don't disable
            return !Main.enabled || !LoadHero.willReplaceBro[Bro.playerNum];
        }
    }

    [HarmonyPatch(typeof(EffectsController), "CreateHeroIndicator")]
    internal static class EffectsController_CreateHeroIndicator_Patch
    {
        private static bool Prefix(ref Unit unit)
        {
            if (!Main.enabled)
            {
                return true;
            }
            // Check Unit's pos because sometimes this function is called with a unit that has not had its position set yet
            if (LoadHero.anyCustomSpawning && (!LoadHero.broBeingRescued || (unit.X <= 0 && unit.Y <= 0)))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Player), "WorkOutSpawnPosition")]
    internal static class Player_WorkOutSpawnPosition_Patch
    {
        private static void Prefix(Player __instance)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (!LoadHero.spawningCustomBro[__instance.playerNum] && LoadHero.willReplaceBro[__instance.playerNum])
            {
                LoadHero.wasFirstDeployment[__instance.playerNum] = __instance.firstDeployment;
            }
        }
    }

    [HarmonyPatch(typeof(Player), "WorkOutSpawnScenario")]
    internal static class Player_WorkOutSpawnScenario_Patch
    {
        private static void Postfix(Player __instance, ref Player.SpawnType __result)
        {
            if (!Main.enabled)
            {
                return;
            }
            // Store spawning info of normal character so we can pass it on to the custom character
            else if (LoadHero.willReplaceBro[__instance.playerNum])
            {
                LoadHero.previousSpawnInfo[__instance.playerNum] = __result;
                LoadHero.broBeingRescued = __result == Player.SpawnType.RespawnAtRescueBro;
            }
            // Replace custom characters spawning info with stored info
            else if (LoadHero.spawningCustomBro[__instance.playerNum])
            {
                __result = LoadHero.previousSpawnInfo[__instance.playerNum];
            }
        }
    }

    [HarmonyPatch(typeof(Player), "SetSpawnPositon")]
    internal static class Player_SetSpawnPositon_Patch
    {
        public static void Prefix(Player __instance, ref TestVanDammeAnim bro)
        {
            if (!Main.enabled || !LoadHero.willReplaceBro[__instance.playerNum] || LoadHero.spawningCustomBro[__instance.playerNum])
            {
                return;
            }

            // Prevent yeah sound from playing for replaced bro
            if (bro != null)
            {
                __instance.firstDeployment = true;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerHUD), "SetGrenadeMaterials", new Type[] { typeof(HeroType) })]
    internal static class PlayerHUD_SetGrenadeMaterials_Patch
    {
        public static bool Prefix(PlayerHUD __instance, ref HeroType type, int ___playerNum)
        {
            if (!Main.enabled)
            {
                return true;
            }

            int playerNum = ___playerNum;
            TestVanDammeAnim currentCharacter = HeroController.players[playerNum].character;
            if (currentCharacter is ICustomHero)
            {
                ICustomHero customHero = currentCharacter as ICustomHero;
                List<Material> materials = customHero.CurrentSpecialMaterials;

                if (materials != null && materials.Count > 0)
                {
                    Vector2 offset = customHero.CurrentSpecialMaterialOffset;
                    float spacing = customHero.CurrentSpecialMaterialSpacing;

                    BroMakerUtilities.SetSpecialMaterials(playerNum, materials, offset, spacing);
                    return false;
                }
            }
            else
            {
                for (int i = 0; i < __instance.grenadeIcons.Length; i++)
                {
                    __instance.grenadeIcons[i].SetOffset(new Vector3(0f, 0f, 0f));
                }
            }
            return true;
        }
    }

    // The game's switch swaps the avatar materials without re-reading their texture sizes.
    [HarmonyPatch(typeof(PlayerHUD), "GoToDoubleAvatarMode")]
    internal static class PlayerHUD_GoToDoubleAvatarMode_Patch
    {
        private static void Postfix(PlayerHUD __instance)
        {
            if (!Main.enabled || __instance.avatar == null || __instance.secondAvatar == null)
            {
                return;
            }
            __instance.avatar.RefreshTexture();
            __instance.secondAvatar.RefreshTexture();
        }
    }

    [HarmonyPatch(typeof(HeroController), "GetHeroType")]
    internal static class HeroController_GetHeroType_Patch
    {
        public static bool Prefix(HeroController __instance, ref HeroType __result)
        {
            if (!Main.enabled)
            {
                return true;
            }

            // If there are no available vanilla bros but still more custom bros, make sure the herotype is set to rambro so the game still tries to spawn the player in
            if (GameModeController.IsHardcoreMode && GameState.Instance.currentWorldmapSave != null &&
                GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Count() == 0 && BroSpawnManager.HardcoreAvailableBros.Count() > 0)
            {
                __result = HeroType.Rambro;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(SaveSlotsMenu), "SelectSlot")]
    internal static class SaveSlotsMenu_SelectSlot_Patch
    {
        public static void Prefix(SaveSlotsMenu __instance, ref int slot)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (SaveSlotsMenu.createNewGame)
            {
                try
                {
                    // If a new save is being created, remake IronBro lists
                    BroSpawnManager.CreateHardcoreLists(slot);
                }
                catch (Exception e)
                {
                    BMLogger.Error("Failed to set up custom bros for the new save", e);
                }
            }
        }
    }

    // Ensure we can't gain more lives than we should be able to in IronBro, to prevent the game from softlocking
    [HarmonyPatch(typeof(Player), "AddLife")]
    internal static class Player_AddLife_Patch
    {
        public static bool Prefix(Player __instance)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (GameModeController.IsHardcoreMode)
            {
                if (BSett.instance.onlyCustomInHardcore && BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() == 0)
                {
                    return false;
                }

                if (BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() + GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Count() +
                    PlayerProgress.Instance.yetToBePlayedUnlockedHeroes.Count() == 0)
                {
                    return false;
                }
            }
            return true;
        }
    }

    // Ensure we don't remove other characters if we die with a custom character in IronBro
    [HarmonyPatch(typeof(Player), "RemoveLife")]
    internal static class Player_RemoveLife_Patch
    {
        internal class HardcoreDeath
        {
            public string broName;
            public HeroType heroType;
            public int availableIndex;
            public int deadCount;
        }

        public static void Prefix(Player __instance, out HardcoreDeath __state)
        {
            __state = null;
            if (!Main.enabled)
            {
                return;
            }

            if (GameModeController.IsHardcoreMode && __instance.character is ICustomHero)
            {
                ICustomHero customHero = __instance.character as ICustomHero;
                __state = new HardcoreDeath
                {
                    broName = customHero.Info.name,
                    heroType = __instance.character.heroType,
                    availableIndex = GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.IndexOf(__instance.character.heroType),
                    deadCount = GameState.Instance.currentWorldmapSave.hardcoreModeDeadBros.Count
                };
            }
        }

        // Vanilla moves the custom bro's base hero type from the available to the dead list, so move it back
        public static void Finalizer(HardcoreDeath __state)
        {
            if (__state == null)
            {
                return;
            }

            List<HeroType> deadBros = GameState.Instance.currentWorldmapSave.hardcoreModeDeadBros;
            if (deadBros.Count <= __state.deadCount)
            {
                return;
            }
            deadBros.RemoveAt(__state.deadCount);
            if (__state.availableIndex >= 0)
            {
                GameState.Instance.currentWorldmapSave.hardcoreModeAvailableBros.Insert(__state.availableIndex, __state.heroType);
            }
            BroSpawnManager.HardcoreAvailableBros.Remove(__state.broName);
        }
    }

    // Count custom bros for this function so that cages still spawn on the map
    [HarmonyPatch(typeof(HeroUnlockController), "AreAnyMoreBrosAvailableToBeSavedInHardcoreMode")]
    internal static class HeroUnlockController_AreAnyMoreBrosAvailableToBeSavedInHardcoreMode_Patch
    {
        public static void Postfix(HeroUnlockController __instance, ref bool __result)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (BSett.instance.onlyCustomInHardcore)
            {
                __result = BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() > 0;
            }
            else
            {
                __result = __result || BroSpawnManager.HardcoreBrosNotYetUnlocked.Count() > 0;
            }
        }
    }

    // Fix being unable to pilot mech
    [HarmonyPatch(typeof(Unit), "PilotUnit")]
    internal static class Unit_PilotUnit_Patch
    {
        public static bool Prefix(Unit __instance, ref Unit pilotUnit)
        {
            if (!Main.enabled)
            {
                return true;
            }

            // Check CanPilotUnit to ensure custom bros can't pilot things they're not supposed to be able to
            if (pilotUnit is ICustomHero && __instance.CanPilotUnit(pilotUnit.playerNum))
            {
                __instance.PilotUnitRPC(pilotUnit);
                return false;
            }

            return true;
        }
    }

    // Vanilla's consume RPC doesn't run for a custom object the RPC layer can't serialize, so run it locally when it didn't.
    [HarmonyPatch(typeof(AssMouthOrifice), "TryConsumeObject")]
    internal static class AssMouthOrifice_TryConsumeObject_Patch
    {
        public static void Postfix(AssMouthOrifice __instance, BroforceObject obj, bool __result, List<BroforceObject> ___consumedThisFrame)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (__result && (obj is ICustomHero || obj is ICustomProjectile) && !___consumedThisFrame.Contains(obj))
            {
                __instance.CallMethod("ConsumeRPC", obj, Registry.AllocatePlayerUniqueID());
            }
        }
    }

    // Fix being unable to be impaled by spikes
    [HarmonyPatch(typeof(Impaler), "ImpaleUnit")]
    internal static class Impaler_ImpaleUnit_Patch
    {
        public static bool Prefix(Impaler __instance, ref TestVanDammeAnim unit)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (unit.impaledByTransform == null && unit is ICustomHero)
            {
                __instance.ImpaleUnitRPC(unit);
                return false;
            }

            return true;
        }
    }

    // Fix being unable to pickup items
    [HarmonyPatch(typeof(PickupableController), "UsePickupables")]
    internal static class PickupableController_UsePickupables_Patch
    {
        public static bool Prefix(ref TestVanDammeAnim self, ref float range, ref float x, ref float y, ref bool onlyAmmo)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (self is ICustomHero)
            {
                List<Pickupable> pickupables = Traverse.Create(typeof(PickupableController)).GetFieldValue("pickupables") as List<Pickupable>;
                for (int i = pickupables.Count - 1; i >= 0; i--)
                {
                    Pickupable pickupable = pickupables[i];
                    if (pickupable != null && (pickupable.pickupType == PickupType.Ammo || !onlyAmmo))
                    {
                        float f = pickupable.X - x;
                        if (Mathf.Abs(f) - range < pickupable.collectionRadius)
                        {
                            float f2 = pickupable.Y + pickupable.yOffset - y;
                            if (Mathf.Abs(f2) - range < pickupable.collectionRadius && pickupable.pickupDelay <= 0f && !pickupable.collected)
                            {
                                if (pickupable.pickupType == PickupType.FlexAirJump || pickupable.pickupType == PickupType.FlexGoldenLight ||
                                    pickupable.pickupType == PickupType.FlexInvulnerability || pickupable.pickupType == PickupType.FlexTeleport ||
                                    pickupable.pickupType == PickupType.FlexAlluring)
                                {
                                    pickupable.AddFlexPowerRPC(self, pickupable.pickupType);
                                }
                                else
                                {
                                    pickupable.Collect(self);
                                }
                            }
                        }
                    }
                }
                return false;
            }

            return true;
        }
    }

    // Fix default character avatar's being overwritten by custom ones
    [HarmonyPatch(typeof(HeroController), "SwitchAvatarMaterial")]
    internal static class HeroController_SwitchAvatarMaterial_Patch
    {
        public static bool Prefix(ref SpriteSM sprite, ref bool __result)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (LoadHero.tryReplaceAvatar && HeroController.players[LoadHero.playerNum].character is ICustomHero)
            {
                LoadHero.tryReplaceAvatar = false;

                ICustomHero customHero = HeroController.players[LoadHero.playerNum].character as ICustomHero;
                Material mat = customHero.CurrentFirstAvatar;

                PlayerHUD hud = HeroController.players[LoadHero.playerNum].hud;
                if (BSett.instance.disableCustomAvatarFlash && hud != null)
                {
                    // The HUD's only coroutine is the avatar flash, and one started for the previous bro would tint this bro's avatar
                    hud.StopAllCoroutines();
                }

                if (mat != null)
                {
                    sprite.GetComponent<Renderer>().material = mat;

                    __result = false;
                    return false;
                }
            }

            return true;
        }
    }

    // Fix custom bros having wrong sprite show up on death screen
    [HarmonyPatch(typeof(GameModeController), "Start")]
    internal static class GameModeController_Start_Patch
    {
        public static void Prefix()
        {
            if (!Main.enabled)
            {
                return;
            }

            LoadHero.ClearCustomBroDeaths();
        }
    }

    // Fix custom bros having wrong sprite show up on death screen
    [HarmonyPatch(typeof(DeathObject), MethodType.Constructor, new Type[] { typeof(NID), typeof(DeathType), typeof(HeroType), typeof(float), typeof(float) })]
    internal static class DeathObject_Constructor_Patch
    {
        // Recorded at construction because the bro may be gone by the time an end screen draws its death.
        public static void Postfix(DeathObject __instance)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (__instance.unitID.Obj is ICustomHero hero)
            {
                LoadHero.RegisterCustomBroDeath(__instance, new CustomBroDeath(hero.Info, hero.CurrentVariant));
            }
        }
    }

    // Fix custom bros having wrong sprite show up on death screen
    [HarmonyPatch(typeof(VictoryBroDeath), "Setup", new Type[] { typeof(DeathObject), typeof(float), typeof(Transform), typeof(ShakeM) })]
    internal static class VictoryBroDeath_Setup_Patch
    {
        public static void Postfix(VictoryBroDeath __instance, DeathObject deathObject)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (!LoadHero.TryGetCustomBroDeath(deathObject, out CustomBroDeath broDeath))
            {
                return;
            }

            CustomBroInfo bro = broDeath.Info;
            int variant = broDeath.VariantIndex;

            string spritePath = BroMakerUtilities.GetVariantValue(bro.SpritePath, variant);
            string gunSpritePath = BroMakerUtilities.GetVariantValue(bro.GunSpritePath, variant);
            Vector2 gunOffset = BroMakerUtilities.GetVariantValue(bro.GunSpriteOffset, variant);

            // The bro's spawn already reported why a sheet failed to load.
            if (!string.IsNullOrEmpty(spritePath))
            {
                try
                {
                    Material bodyMaterial = ResourcesController.LoadMaterial(bro.path, spritePath);
                    SpriteSM bodySprite = __instance.GetComponent<SpriteSM>();
                    if (bodySprite != null)
                    {
                        bodySprite.SetMaterialAndRefresh(bodyMaterial);
                    }
                    else
                    {
                        __instance.GetComponent<MeshRenderer>().material = bodyMaterial;
                    }
                }
                catch (Exception ex)
                {
                    BMLogger.Log($"Death screen keeps the default sprite for '{bro.name}': {ex.Message}");
                }
            }

            if (!string.IsNullOrEmpty(gunSpritePath))
            {
                try
                {
                    Material gunMaterial = ResourcesController.LoadMaterial(bro.path, gunSpritePath);
                    SpriteSM gunSprite = __instance.gunSprite.GetComponent<SpriteSM>();
                    if (gunSprite != null)
                    {
                        gunSprite.SetMaterialAndRefresh(gunMaterial);
                    }
                    else
                    {
                        __instance.gunSprite.GetComponent<MeshRenderer>().material = gunMaterial;
                    }
                }
                catch (Exception ex)
                {
                    BMLogger.Log($"Death screen keeps the default sprite for '{bro.name}': {ex.Message}");
                }
            }
            __instance.gunSprite.SetOffset(gunOffset.x, gunOffset.y, 0);
        }
    }

    // Fix avatars flashing for custom bros, for some reason vanilla bros don't have flashing avatars, other than the boondock bros
    [HarmonyPatch(typeof(PlayerHUD), "FlashAvatar")]
    internal static class PlayerHUD_FlashAvatar_Patch
    {
        public static bool Prefix(int ___playerNum)
        {
            if (!Main.enabled || !BSett.instance.disableCustomAvatarFlash)
            {
                return true;
            }

            if (___playerNum < 0 || ___playerNum >= HeroController.players.Length || HeroController.players[___playerNum] == null)
            {
                return true;
            }

            return !(HeroController.players[___playerNum].character is ICustomHero);
        }
    }

    // Other clients get only the index, so a prefab BroMaker copied spawns there as the vanilla prefab it was copied from
    [HarmonyPatch(typeof(InstantiationController), "GetPrefabIndex")]
    internal static class InstantiationController_GetPrefabIndex_Patch
    {
        public static void Postfix(Object Prefab, ref int __result)
        {
            if (__result < 0 && (object)Prefab != null && BroMakerUtilities.cloneSources.TryGetValue(Prefab.GetInstanceID(), out GameObject source))
            {
                __result = InstantiationController.PrefabList.IndexOf(source);
            }
        }
    }

    // The game's networked spawn instantiates only a prefab on its spawn list, so any other prefab spawns locally, with no network id
    [HarmonyPatch(typeof(ProjectileController), "SpawnGrenadeOverNetwork")]
    internal static class ProjectileController_SpawnGrenadeOverNetwork_Patch
    {
        public static bool Prefix(ref Grenade grenadePrefab, ref MonoBehaviour firedBy, ref float x, ref float y, ref float radius, ref float force, ref float xI, ref float yI,
            ref int playerNum, ref float lifeM, ref Grenade __result)
        {
            if (!Main.enabled || InstantiationController.GetPrefabIndex(grenadePrefab.gameObject) >= 0)
            {
                return true;
            }

            __result = ProjectileController.SpawnGrenadeLocally(grenadePrefab, firedBy, x, y, radius, force, xI, yI, playerNum, Random.Range(0, 10000));
            if (lifeM < 1f)
            {
                __result.ReduceLife(lifeM);
            }
            return false;
        }
    }

    // The game's networked spawn instantiates only a prefab on its spawn list, so any other prefab spawns locally, with no network id
    [HarmonyPatch(typeof(ProjectileController), "SpawnProjectileOverNetwork")]
    internal static class ProjectileController_SpawnProjectileOverNetwork_Patch
    {
        public static bool Prefix(ref Projectile prefab, ref MonoBehaviour FiredBy, ref float x, ref float y, ref float xI, ref float yI, ref bool synced, ref int playerNum,
            ref bool AddTemporaryPlayerTarget, ref bool executeImmediately, ref float _zOffset, ref Projectile __result)
        {
            if (!Main.enabled || InstantiationController.GetPrefabIndex(prefab.gameObject) >= 0)
            {
                return true;
            }

            __result = ProjectileController.SpawnProjectileLocally(prefab, FiredBy, x, y, xI, yI, playerNum, AddTemporaryPlayerTarget, _zOffset);
            __result.SetSeed(Random.Range(-10000, 10000));
            if (AddTemporaryPlayerTarget)
            {
                HeroController.AddTemporaryPlayerTarget(playerNum, __result.transform);
            }
            return false;
        }
    }

    // Ensures custom projectiles are activated after instantiation.
    [HarmonyPatch(typeof(ProjectileController), "SpawnGrenadeLocally")]
    internal static class ProjectileController_SpawnGrenadeLocally_Patch
    {
        public static bool Prefix(ref Grenade grenadePrefab, ref MonoBehaviour firedBy, ref float x, ref float y, ref float radius, ref float force, ref float xI, ref float yI,
            ref int playerNum, ref int seed, ref Grenade __result)
        {
            if (!Main.enabled || !(grenadePrefab is ICustomProjectile))
            {
                return true;
            }

            GameObject gameObject = Object.Instantiate<GameObject>(grenadePrefab.gameObject);
            gameObject.SetActive(true);
            __result = gameObject.GetComponent<Grenade>();
            __result.SetupGrenade(seed, playerNum, firedBy);
            __result.Launch(x, y, xI, yI);
            __result.NetworkSetup(PID.MyID);
            return false;
        }
    }

    // Ensures custom projectiles are activated after instantiation.
    [HarmonyPatch(typeof(ProjectileController), "SpawnProjectileLocally",
        new Type[] { typeof(Projectile), typeof(MonoBehaviour), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int) })]
    internal static class ProjectileController_SpawnProjectileLocally_Patch
    {
        public static bool Prefix(ref Projectile projectilePrefab, ref MonoBehaviour FiredBy, ref float x, ref float y, ref float xI, ref float yI, ref int playerNum,
            ref Projectile __result)
        {
            if (!Main.enabled || !(projectilePrefab is ICustomProjectile))
            {
                return true;
            }

            __result = Object.Instantiate<Projectile>(projectilePrefab, new Vector3(x, y, 0f), Quaternion.identity);
            __result.gameObject.SetActive(true);
            __result.Fire(x, y, xI, yI, 0f, playerNum, FiredBy);
            return false;
        }
    }

    // Ensures custom projectiles are activated after instantiation.
    [HarmonyPatch(typeof(ProjectileController), "SpawnProjectileLocally",
        new Type[] { typeof(Projectile), typeof(MonoBehaviour), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int), typeof(bool), typeof(float) })]
    internal static class ProjectileController_SpawnProjectileLocally2_Patch
    {
        public static bool Prefix(ref Projectile prefab, ref MonoBehaviour FiredBy, ref float x, ref float y, ref float xI, ref float yI, ref int playerNum,
            ref bool AddTemporaryPlayerTarget, ref float _zOffset, ref Projectile __result)
        {
            if (!Main.enabled || !(prefab is ICustomProjectile))
            {
                return true;
            }

            __result = Object.Instantiate<Projectile>(prefab, new Vector3(x, y, 0f), Quaternion.identity);
            __result.gameObject.SetActive(true);
            __result.Fire(x, y, xI, yI, _zOffset, playerNum, FiredBy);
            return false;
        }
    }

    // Ensures custom projectiles are activated after instantiation.
    [HarmonyPatch(typeof(ProjectileController), "SpawnProjectileLocally", new Type[]
    {
        typeof(Projectile), typeof(MonoBehaviour), typeof(float), typeof(float), typeof(float), typeof(float), typeof(bool), typeof(int), typeof(bool), typeof(bool),
        typeof(float)
    })]
    internal static class ProjectileController_SpawnProjectileLocally3_Patch
    {
        public static bool Prefix(ref Projectile prefab, ref MonoBehaviour FiredBy, ref float x, ref float y, ref float xI, ref float yI, ref bool synced, ref int playerNum,
            ref bool AddTemporaryPlayerTarget, ref bool executeImmediately, ref float _zOffset, ref Projectile __result)
        {
            if (!Main.enabled || !(prefab is ICustomProjectile))
            {
                return true;
            }

            __result = Object.Instantiate(prefab, new Vector3(x, y, 0f), Quaternion.identity);
            __result.gameObject.SetActive(true);
            __result.Fire(x, y, xI, yI, _zOffset, playerNum, FiredBy);
            return false;
        }
    }

    // Handle custom pocketted special ammo
    [HarmonyPatch(typeof(BroBase), "SetPlayerHUDAmmo")]
    internal static class BroBase_SetPlayerHUDAmmo_Patch
    {
        public static bool Prefix(ref BroBase __instance)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (__instance.pockettedSpecialAmmo.Count > 0 && __instance.pockettedSpecialAmmo[__instance.pockettedSpecialAmmo.Count - 1] == PockettedSpecialAmmoType.None &&
                CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Count > 0)
            {
                CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Last().SetSpecialMaterials(__instance);
                __instance.player.hud.SetGrenades(1);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(BroBase), "StartPockettedSpecial")]
    internal static class BroBase_StartPockettedSpecial_Patch
    {
        public static void Postfix(ref BroBase __instance, ref PockettedSpecialAmmoType ___usingPockettedSpecialType)
        {
            if (!Main.enabled)
            {
                return;
            }

            if (__instance.pockettedSpecialAmmo.Count > 0 && __instance.pockettedSpecialAmmo[__instance.pockettedSpecialAmmo.Count - 1] == PockettedSpecialAmmoType.None &&
                CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Count > 0)
            {
                // If the pocketted special uses the throwing animation then we need to set the usingPockettedSpecialType to something other than None, which defaults to the flex animation
                if (CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Last().UseThrowingAnimation())
                {
                    ___usingPockettedSpecialType = PockettedSpecialAmmoType.Airstrike;
                }
            }
        }
    }

    [HarmonyPatch(typeof(BroBase), "UsePockettedSpecial")]
    internal static class BroBase_UsePockettedSpecial_Patch
    {
        public static bool Prefix(ref BroBase __instance, ref int ___pressSpecialFacingDirection)
        {
            if (!Main.enabled)
            {
                return true;
            }

            if (__instance.pockettedSpecialAmmo.Count > 0 && __instance.pockettedSpecialAmmo[__instance.pockettedSpecialAmmo.Count - 1] == PockettedSpecialAmmoType.None &&
                CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Count > 0)
            {
                ___pressSpecialFacingDirection = 0;
                CustomPockettedSpecial special = CustomPockettedSpecial.GetPockettedSpecials(__instance.playerNum).Last();
                special.UseSpecial(__instance);
                CustomPockettedSpecial.RemovePockettedSpecial(__instance.playerNum, special);
                __instance.pockettedSpecialAmmo.RemoveAt(__instance.pockettedSpecialAmmo.Count - 1);

                // Reset bro's specials to original count if this pocketted special allows it
                if (special.RefreshAmmo())
                {
                    __instance.ResetSpecialAmmo();
                }

                __instance.CallMethod("SetPlayerHUDAmmo");
                return false;
            }

            return true;
        }
    }

    // Unity can destroy BroMaker's projectiles after the map at a level unload or quit, when the map's lists are already null
    [HarmonyPatch(typeof(Map), "RemoveProjectile")]
    internal static class Map_RemoveProjectile_Patch
    {
        private static bool Prefix(Projectile projectile)
        {
            return !(projectile is ICustomProjectile && (Map.projectiles == null || Map.damageableProjectiles == null));
        }
    }

    [HarmonyPatch(typeof(Map), "RemoveSachelPack")]
    internal static class Map_RemoveSachelPack_Patch
    {
        private static bool Prefix(SachelPack sachelPack)
        {
            return !(sachelPack is ICustomProjectile && Map.sachelPacks == null);
        }
    }
}
