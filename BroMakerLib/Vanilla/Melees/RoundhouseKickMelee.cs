using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for roundhouse-kick melee, on which `animationFrameCount`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, `hitFrame` starts the hit
    /// window of a grounded kick only, `hitFrameCounterDelay` pauses only frame 6 of a jumping kick in the air, `frameRate` times every frame but 3, 4 and 5, which
    /// `pauseFrameRate`, `kickFrameRate` and `recoveryFrameRate` time, and the kick force is `knockbackX` plus the bro's rightward velocity, so a kick while moving left is
    /// weaker. Used by: BrodellWalker, ColJamesBrodock.
    /// </summary>
    [MeleePreset("RoundhouseKickMelee")]
    public class RoundhouseKickMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.BrodellWalker;

        [JsonIgnore] private float prePauseXI;

        [JsonIgnore] private float prePauseYI;

        /// <summary>The `SoundHolder`'s `alternateMeleeMissSound`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeMissSounds;

        /// <summary>Exclusive end of the grounded hit-detection window that starts at `hitFrame`.</summary>
        public int hitEndFrame;

        /// <summary>First hit-detection frame of a jumping melee.</summary>
        public int jumpingHitFrame;

        /// <summary>Exclusive end of the jumping hit-detection window.</summary>
        public int jumpingHitEndFrame;

        /// <summary>Seconds per frame during the wind-up pause.</summary>
        public float pauseFrameRate;

        /// <summary>Seconds per frame while the kick extends.</summary>
        public float kickFrameRate;

        /// <summary>Seconds per frame of the first frame after the kick.</summary>
        public float recoveryFrameRate;

        public RoundhouseKickMelee()
        {
            meleeType = BroBase.MeleeType.ChuckKick;
            customStart = true;
            punchMovement = true;
            animationRow = 10;
            jumpingAnimationRow = 9;
            animationColumn = 24;
            animationFrameCount = 8;
            frameRate = 0.025f;
            pauseFrameRate = 0.125f;
            kickFrameRate = 0.05f;
            recoveryFrameRate = 0.075f;
            damage = 5;
            damageType = "Melee";
            hitRangeX = 3f;
            hitRangeY = 9f;
            hitOffsetX = 6f;
            hitOffsetY = 0f;
            knockbackX = 350f;
            knockbackY = 460f;
            hitFrame = 2;
            hitEndFrame = 4;
            jumpingHitFrame = 4;
            jumpingHitEndFrame = 6;
            hitFrameCounterDelay = 0.066f;
            restartFrame = 6;
            endFrame = 8;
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
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
            }
            if (hero.DoingMelee && owner.frame <= 4)
            {
                hero.MeleeFollowUp = true;
            }
            hero.StartMeleeCommon();
            if (hero.DashingMelee)
            {
                hero.HasJumpedForKick = !owner.IsOnGround();
            }
            else
            {
                hero.HasJumpedForKick = true;
            }
        }

        public override void AnimateMelee()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.RollingFrames = 0;
            if (owner.frame == 1)
            {
                owner.counter -= 0.0334f;
            }
            hero.FrameRate = frameRate;
            if (owner.frame == 2 && hero.NearbyMook != null && hero.NearbyMook.CanBeThrown() && hero.HighFive)
            {
                hero.CancelMelee();
                hero.ThrowBackMook(hero.NearbyMook);
                hero.NearbyMook = null;
            }
            if (owner.frame == 3)
            {
                hero.FrameRate = pauseFrameRate;
                prePauseXI = owner.xI;
                prePauseYI = owner.yI;
                owner.xI = 0f;
            }
            if (owner.frame == 4)
            {
                owner.xI = prePauseXI * 1.5f;
                owner.yI = prePauseYI;
                hero.FrameRate = kickFrameRate;
            }
            if (owner.frame == 5)
            {
                hero.FrameRate = recoveryFrameRate;
            }
            if (hero.JumpingMelee && owner.frame == 6 && !owner.IsOnGround())
            {
                owner.counter -= hitFrameCounterDelay;
            }
            if (hero.JumpingMelee
                    ? owner.frame >= jumpingHitFrame && owner.frame < jumpingHitEndFrame && !hero.MeleeHasHit
                    : owner.frame >= hitFrame && owner.frame < hitEndFrame && !hero.MeleeHasHit)
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, X + (float)((int)Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                hero.KickDoors(25f);
                hero.MeleeChosenUnit = null;
                int direction = (int)Direction;
                if (Map.HitUnits(owner, owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + ((float)direction * hitOffsetX), Y + hitOffsetY,
                        (float)direction * (knockbackX + owner.xI), knockbackY, false, true, false, true))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.7f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                if (!hero.MeleeHasHit && hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                if (!hero.MeleeHasHit && !hero.HasPlayedMissSound)
                {
                    sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.HasPlayedMissSound = true;
                }
            }
            if (hero.JumpingMelee && owner.frame > 6 && !owner.IsOnGround() && hero.HighFive)
            {
                owner.frame = 6;
            }
            if (owner.frame == 2 && hero.DoingMelee && !hero.HasJumpedForKick)
            {
                if (owner.IsOnGround())
                {
                    owner.yI = 150f;
                }
                hero.HasJumpedForKick = true;
            }
            int num = animationColumn + owner.frame;
            if ((hero.DashingMelee && !hero.MeleeFollowUp) || hero.JumpingMelee)
            {
                hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * jumpingAnimationRow));
            }
            else
            {
                hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * animationRow));
            }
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
