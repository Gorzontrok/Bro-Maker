using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BroMakerLib.CustomObjects;
using BroMakerLib.Loggers;
using BroMakerLib.Vanilla.Specials;
using HarmonyLib;

namespace BroMakerLib.Abilities
{
    internal static class SpecialStatePatches
    {
        internal static void Apply(Harmony harmony)
        {
            SpecialAbility.specialStateFailures = new List<string>();
            List<string> failures = SpecialAbility.specialStateFailures;
            List<KeyValuePair<MethodBase, MethodInfo>> patched = new List<KeyValuePair<MethodBase, MethodInfo>>();
            MethodInfo transpiler = AccessTools.Method(typeof(SpecialStatePatches), nameof(Transpiler));
            MethodInfo stopBrocAttackPostfix = AccessTools.Method(typeof(SpecialStatePatches), nameof(StopBrocAttackPostfix));
            MethodInfo shouldUnitAttachPrefix = AccessTools.Method(typeof(SpecialStatePatches), nameof(ShouldUnitAttachPrefix));
            MethodBase stopBrocAttack = null;
            MethodBase shouldUnitAttach = null;
            MethodInfo theBrodeTrailPrefix = AccessTools.Method(typeof(SpecialStatePatches), nameof(TheBrodeTrailPrefix));
            MethodBase theBrodeTrail = null;
            try
            {
                FieldInfo usingSpecialField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "usingSpecial");
                FieldInfo wasUsingSpecialField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "wasUsingSpecial");
                FieldInfo turnAroundField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "turnAroundWhhileUsingSpecials");
                SpecialAbility.specialStateUsingSpecialRef = AccessTools.FieldRefAccess<TestVanDammeAnim, bool>("usingSpecial");
                stopBrocAttack = AccessTools.DeclaredMethod(typeof(BrocSnipes), "StopBrocAttack");
                shouldUnitAttach = AccessTools.DeclaredMethod(typeof(ZipLine), "ShouldUnitAttach");
                theBrodeTrail = AccessTools.DeclaredMethod(typeof(TheBrode), "CreateFaderTrailInstance");
                if (usingSpecialField == null || wasUsingSpecialField == null || turnAroundField == null)
                {
                    failures.Add("TestVanDammeAnim.usingSpecial, wasUsingSpecial or turnAroundWhhileUsingSpecials not found");
                }
                if (stopBrocAttack == null || shouldUnitAttach == null)
                {
                    failures.Add("BrocSnipes.StopBrocAttack or ZipLine.ShouldUnitAttach not found");
                }
                if (theBrodeTrail == null)
                {
                    failures.Add("TheBrode.CreateFaderTrailInstance not found");
                }

                // Type, method, the expected `usingSpecial` loads, stores and copies (loads into `wasUsingSpecial`, left alone), then `turnAroundWhhileUsingSpecials` loads.
                object[][] targets =
                {
                    new object[] { typeof(TestVanDammeAnim), "CheckFacingDirection", 1, 0, 0, 1 },
                    new object[] { typeof(TestVanDammeAnim), "AnimateIdle", 2, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "AnimateRunning", 1, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "ChangeFrame", 3, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "SetActionStateToJumping", 1, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "LedgeGrapple", 1, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "ConstrainToWalls", 4, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "MustIgnoreHighFiveMeleePress", 1, 0, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "CheckInput", 1, 3, 1, 0 },
                    new object[] { typeof(TestVanDammeAnim), "ClearFireInput", 0, 1, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "CoverInAcidRPC", 0, 1, 0, 0 },
                    new object[] { typeof(TestVanDammeAnim), "AnimatePockettedSpecial", 0, 1, 0, 0 },
                    new object[] { typeof(BroBase), "SetActionstateToIdle", 1, 0, 0, 0 },
                    new object[] { typeof(BroBase), "AnimatePockettedSpecial", 0, 1, 0, 0 }
                };

                List<MethodBase> methods = new List<MethodBase>();
                foreach (object[] target in targets)
                {
                    Type type = (Type)target[0];
                    string name = (string)target[1];
                    string key = type.Name + "." + name;
                    SpecialAbility.specialStateExpectedCounts[key] = new[] { (int)target[2], (int)target[3], (int)target[4], (int)target[5] };
                    MethodBase method = AccessTools.DeclaredMethod(type, name);
                    if (method == null)
                    {
                        failures.Add(key + " not found");
                    }
                    methods.Add(method);
                }

                for (int i = 0; i < methods.Count && failures.Count == 0; i++)
                {
                    patched.Add(new KeyValuePair<MethodBase, MethodInfo>(methods[i], transpiler));
                    harmony.Patch(methods[i], transpiler: new HarmonyMethod(transpiler));
                }
                if (failures.Count == 0)
                {
                    patched.Add(new KeyValuePair<MethodBase, MethodInfo>(stopBrocAttack, stopBrocAttackPostfix));
                    harmony.Patch(stopBrocAttack, postfix: new HarmonyMethod(stopBrocAttackPostfix));
                    patched.Add(new KeyValuePair<MethodBase, MethodInfo>(shouldUnitAttach, shouldUnitAttachPrefix));
                    harmony.Patch(shouldUnitAttach, prefix: new HarmonyMethod(shouldUnitAttachPrefix));
                    patched.Add(new KeyValuePair<MethodBase, MethodInfo>(theBrodeTrail, theBrodeTrailPrefix));
                    harmony.Patch(theBrodeTrail, prefix: new HarmonyMethod(theBrodeTrailPrefix));
                }
            }
            catch (Exception ex)
            {
                failures.Add(ex.ToString());
            }

            if (failures.Count == 0)
            {
                SpecialAbility.SpecialStateActive = true;
                return;
            }

            foreach (KeyValuePair<MethodBase, MethodInfo> patch in patched)
            {
                try
                {
                    harmony.Unpatch(patch.Key, patch.Value);
                }
                catch (Exception ex)
                {
                    failures.Add("Unpatching " + patch.Key.Name + ": " + ex);
                }
            }
            BMLogger.Log("Special state patches not applied: " + string.Join("; ", failures.ToArray()));
            BMLogger.Error(
                "BroMaker couldn't adjust how the game handles specials, because this version of the game differs from the one BroMaker expects or another mod changes the same part of the game. A custom bro's special can still switch on effects of the bro it is built on, and that bro's own moves can cut it short.");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            string key = original.DeclaringType.Name + "." + original.Name;
            int[] expected;
            if (!SpecialAbility.specialStateExpectedCounts.TryGetValue(key, out expected))
            {
                return codes;
            }

            FieldInfo usingSpecialField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "usingSpecial");
            FieldInfo wasUsingSpecialField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "wasUsingSpecial");
            FieldInfo turnAroundField = AccessTools.DeclaredField(typeof(TestVanDammeAnim), "turnAroundWhhileUsingSpecials");
            Func<int, bool> isCopy = index => codes[index].LoadsField(usingSpecialField) && index + 1 < codes.Count && codes[index + 1].StoresField(wasUsingSpecialField);
            int reads = 0;
            int stores = 0;
            int copies = 0;
            int turnAroundReads = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (isCopy(i))
                {
                    copies++;
                }
                else if (codes[i].LoadsField(usingSpecialField))
                {
                    reads++;
                }
                else if (codes[i].StoresField(usingSpecialField))
                {
                    stores++;
                }
                else if (codes[i].LoadsField(turnAroundField))
                {
                    turnAroundReads++;
                }
            }
            if (reads != expected[0] || stores != expected[1] || copies != expected[2] || turnAroundReads != expected[3])
            {
                string mismatch =
                    $"{key}: expected {expected[0]} reads, {expected[1]} stores and {expected[2]} copies of usingSpecial and {expected[3]} reads of turnAroundWhhileUsingSpecials, found {reads}, {stores}, {copies} and {turnAroundReads}";
                SpecialAbility.specialStateFailures.Add(mismatch);
                if (SpecialAbility.SpecialStateActive)
                {
                    SpecialAbility.SpecialStateActive = false;
                    BMLogger.Log("Special state patch left out on a later patch pass: " + mismatch);
                    BMLogger.Error(
                        "Another mod changed how the game handles specials in a way BroMaker couldn't follow, so a custom bro's special can now switch on effects of the bro it is built on, and that bro's own moves can cut it short.");
                }
                return codes;
            }

            MethodInfo readMethod = AccessTools.Method(typeof(SpecialAbility), nameof(SpecialAbility.ReadUsingSpecial));
            MethodInfo storeMethod = AccessTools.Method(typeof(SpecialAbility), nameof(SpecialAbility.StoreUsingSpecial));
            MethodInfo turnAroundMethod = AccessTools.Method(typeof(SpecialAbility), nameof(SpecialAbility.ReadTurnAroundWhileUsingSpecials));
            List<CodeInstruction> result = new List<CodeInstruction>(codes.Count + ((reads + turnAroundReads) * 2));
            for (int i = 0; i < codes.Count; i++)
            {
                CodeInstruction code = codes[i];
                bool turnAroundRead = code.LoadsField(turnAroundField);
                if (turnAroundRead || (!isCopy(i) && code.LoadsField(usingSpecialField)))
                {
                    // The unit stays on the stack for the read helper.
                    CodeInstruction dup = new CodeInstruction(OpCodes.Dup);
                    dup.MoveLabelsFrom(code);
                    dup.MoveBlocksFrom(code);
                    result.Add(dup);
                    result.Add(code);
                    result.Add(new CodeInstruction(OpCodes.Call, turnAroundRead ? turnAroundMethod : readMethod));
                }
                else if (code.StoresField(usingSpecialField))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = storeMethod;
                    result.Add(code);
                }
                else
                {
                    result.Add(code);
                }
            }
            return result;
        }

        // A directional attack ends Broc Snipes' and The Brode's own special, so their own presets end there too.
        private static void StopBrocAttackPostfix(BrocSnipes __instance)
        {
            IAbilityOwner owner = __instance as IAbilityOwner;
            if (owner == null || !owner.UsingSpecial)
            {
                return;
            }
            SpecialAbility special = owner.SpecialAbility;
            bool ownPreset = __instance is TheBrode ? special is TheBrodeSpecial : !(__instance is BroLee) && special is BrocSnipesSpecial;
            if (ownPreset)
            {
                owner.UsingSpecial = false;
            }
        }

        // No bro grabs a zipline during the `Bronan` special.
        private static bool ShouldUnitAttachPrefix(Unit unit, ref bool __result)
        {
            IAbilityOwner owner = unit as IAbilityOwner;
            if (owner != null && owner.SpecialAbility is BronanSpecial && owner.UsingSpecial)
            {
                __result = false;
                return false;
            }
            return true;
        }

        // The Brode's own attacks make after-images during his own preset's special, as during his own special.
        private static bool TheBrodeTrailPrefix(TheBrode __instance)
        {
            IAbilityOwner owner = __instance as IAbilityOwner;
            if (owner == null || owner.HostUsingSpecial || !owner.UsingSpecial || !(owner.SpecialAbility is TheBrodeSpecial))
            {
                return true;
            }
            owner.CreateFaderTrailInstance();
            return false;
        }
    }
}
