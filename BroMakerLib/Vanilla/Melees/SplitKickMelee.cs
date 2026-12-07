using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for split-kick melee, on which `animationFrameCount`, `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `hitFrameCounterDelay` pauses only
    /// a jumping kick in the air, and the kick force is `knockbackX` plus the bro's horizontal speed, which the game works out instead on a Time Bro, Broniversal Soldier or
    /// Van Damme bro. On a jumping kick made while falling that isn't a split kick, `knockbackY` pushes down instead of up. Used by: TimeBroVanDamme. Extended by:
    /// BroniversalSoldierMelee.
    /// </summary>
    [MeleePreset("SplitKickMelee")]
    public class SplitKickMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.TimeBroVanDamme;

        /// <summary>The `SoundHolder`'s `alternateMeleeMissSound`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeMissSounds;

        /// <summary>Sprite sheet row used while the split kick is active.</summary>
        public int splitKickRow;

        /// <summary>Sprite sheet row used while falling during a jumping kick that isn't a split kick.</summary>
        public int jumpingFallingRow;

        /// <summary>X offset from owner position for the backward hit detection of the split kick.</summary>
        public float splitKickHitOffsetX;

        [JsonIgnore] private System.Func<float> ownerCalculateKickForce;

        public SplitKickMelee()
        {
            meleeType = BroBase.MeleeType.VanDammeKick;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 24;
            splitKickRow = 10;
            jumpingFallingRow = 11;
            frameRate = 0.025f;
            damage = 5;
            damageType = "Melee";
            hitRangeX = 3f;
            hitRangeY = 9f;
            hitOffsetX = 7f;
            hitOffsetY = 0f;
            splitKickHitOffsetX = 11f;
            knockbackX = 350f;
            knockbackY = 250f;
            hitFrame = 5;
            hitFrameCounterDelay = 0.066f;
            attackOnFollowUpFrames = true;
            restartFrame = 5;
            endFrame = 8;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            if (owner is VanDammeBro)
            {
                ownerCalculateKickForce = AccessTools.MethodDelegate<System.Func<float>>(AccessTools.Method(owner.GetType(), "CalculateKickForce"), owner, false, null);
            }
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (alternateMeleeMissSounds == null)
            {
                alternateMeleeMissSounds = sourceBro.soundHolder.alternateMeleeMissSound.CloneArray();
            }
        }

        public override void StartMelee()
        {
            if (owner.frame > restartFrame)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else if (hero.DoingMelee)
            {
                hero.MeleeFollowUp = true;
            }
            hero.StartMeleeCommon();
            hero.SplitKick = Mathf.Abs(owner.xI) < 30f;
            hero.HasJumpedForKick = !owner.IsOnGround();
        }

        public override void AnimateMelee()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.RollingFrames = 0;
            if (owner.frame == 7 && hero.MeleeFollowUp)
            {
                owner.counter -= 0.08f;
                owner.frame = 1;
                hero.MeleeFollowUp = false;
                hero.ResetMeleeValues();
            }
            hero.FrameRate = frameRate;
            if (owner.frame == 2 && hero.NearbyMook != null && hero.NearbyMook.CanBeThrown() && hero.HighFive)
            {
                hero.CancelMelee();
                hero.ThrowBackMook(hero.NearbyMook);
                hero.NearbyMook = null;
            }
            if (hero.JumpingMelee)
            {
                if (owner.frame == hitFrame && !owner.IsOnGround())
                {
                    owner.counter -= hitFrameCounterDelay;
                }
                if (hero.HighFive && !owner.IsOnGround() && owner.frame > 6)
                {
                    owner.frame = 6;
                }
            }
            else if (owner.frame == 6)
            {
                owner.counter -= 0.0334f;
            }
            if (!hero.MeleeHasHit && (owner.frame == hitFrame || (attackOnFollowUpFrames && owner.frame > hitFrame)))
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, X + (float)(owner.Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                List<Unit> list = new List<Unit>();
                hero.KickDoors(24f);
                hero.MeleeChosenUnit = null;
                if (hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                int kickDirection = owner.Direction;
                float num4;
                if (ownerCalculateKickForce != null)
                {
                    num4 = ownerCalculateKickForce();
                }
                else
                {
                    float kickForce = knockbackX + Mathf.Abs(owner.xI);
                    BroniversalSoldierSpecial serum = hero.SpecialAbility as BroniversalSoldierSpecial;
                    if (serum != null && serum.SerumFrenzy)
                    {
                        kickForce *= serum.frenzyKickForceMultiplier;
                    }
                    num4 = kickForce;
                }
                float num5 = knockbackY;
                bool splitkick = hero.SplitKick;
                if (owner.yI < 0f && hero.JumpingMelee && !splitkick)
                {
                    num5 = -knockbackY;
                }
                BloodColor bloodColor = BloodColor.None;
                if (Map.HitUnits(owner, owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + ((float)kickDirection * hitOffsetX), Y + hitOffsetY,
                        (float)kickDirection * num4, num5, false, true, false, false, ref bloodColor, list, false))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 1f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                if (splitkick)
                {
                    kickDirection = -kickDirection;
                    if (Map.HitUnits(owner, owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + ((float)kickDirection * splitKickHitOffsetX), Y + hitOffsetY,
                            (float)kickDirection * num4, knockbackY, false, true, false, false, ref bloodColor, list, false))
                    {
                        sound.PlaySoundEffectAt(alternateMeleeHitSounds, 1f, owner.transform.position, 1f, true, false, false, 0f);
                        hero.MeleeHasHit = true;
                    }
                }
                if (hero.MeleeHasHit)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        bool flag2 = false;
                        for (int j = i + 1; j < list.Count; j++)
                        {
                            if (list[i] == list[j])
                            {
                                flag2 = true;
                            }
                        }
                        if (!flag2)
                        {
                            list[i].timesKickedByVanDammeSinceLanding++;
                            if (list[i].timesKickedByVanDammeSinceLanding > 2)
                            {
                                Utility.AchievementManager.AwardAchievement(Utility.Achievement.broadway, PlayerNum);
                            }
                        }
                    }
                }
                if (!hero.MeleeHasHit && !hero.HasPlayedMissSound)
                {
                    sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.HasPlayedMissSound = true;
                }
            }
            if (owner.frame == 2 && !hero.HasJumpedForKick)
            {
                if (owner.IsOnGround())
                {
                    owner.yI = 150f;
                }
                hero.HasJumpedForKick = true;
            }
            int num = animationRow;
            if (hero.JumpingMelee)
            {
                if (owner.yI <= 0f)
                {
                    num = jumpingFallingRow;
                }
                else
                {
                    num = animationRow;
                }
            }
            if (hero.SplitKick)
            {
                num = splitKickRow;
            }
            int num2 = animationColumn + owner.frame;
            hero.Sprite.SetLowerLeftPixel((float)(num2 * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * num));
            if (owner.frame >= endFrame)
            {
                owner.frame = endFrame - 1;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            hero.ApplyFallingGravity();
            if (owner.yI < owner.maxFallSpeed)
            {
                owner.yI = owner.maxFallSpeed;
            }
            if (!hero.JumpingMelee)
            {
                if (hero.DashingMelee)
                {
                    if (owner.frame <= 0)
                    {
                        owner.xI = 0f;
                        owner.yI = 0f;
                    }
                    else if (owner.frame <= 3)
                    {
                        if (hero.MeleeChosenUnit == null)
                        {
                            owner.xI = owner.speed * 1f * owner.transform.localScale.x;
                        }
                        else
                        {
                            owner.xI = (owner.speed * 0.5f * owner.transform.localScale.x) + ((hero.MeleeChosenUnit.X - owner.X) * 6f);
                        }
                    }
                }
            }
        }
    }
}
