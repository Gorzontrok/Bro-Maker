using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Desperabro's guitar melee. `frameRate` times only frames 2 and 3, the other frames running at 0.025 seconds.</summary>
    [MeleePreset("Desperabro")]
    public class DesperabroMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Desperabro;

        /// <summary>Door kick range for the swing.</summary>
        public float kickDoorRange = 24f;

        /// <summary>Volume for the melee hit sound.</summary>
        public float hitSoundVolume = 0.7f;

        /// <summary>Volume of `missSounds`, which play on every melee press, hit or miss.</summary>
        public float missSoundVolume = 0.7f;

        public DesperabroMelee()
        {
            meleeType = BroBase.MeleeType.Knife;
            customStart = false;
            punchMovement = false;
            animationRow = 1;
            animationColumn = 25;
            animationFrameCount = 7;
            frameRate = 0.0125f;
            jumpingAnimationRow = 6;
            jumpingAnimationColumn = 17;
            hitFrame = 3;
            restartFrame = 3;
            endFrame = 7;
            hitFrameCounterDelay = 0.066f;
            attackOnFollowUpFrames = true;
            damage = 4;
            damageType = "Knifed";
            hitRangeX = 14f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 200f;
            knockbackY = 500f;
        }

        public override void StartMelee()
        {
            sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            base.StartMelee();
        }

        public override void AnimateMelee()
        {
            hero.AnimateMeleeCommon();
            if (owner.frame >= 2 && owner.frame <= 3)
            {
                hero.FrameRate = frameRate;
            }
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            if (!hero.StandingMelee)
            {
                if (hero.JumpingMelee)
                {
                    num = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    num2 = jumpingAnimationRow;
                }
                else if (hero.DashingMelee)
                {
                    num = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    num2 = jumpingAnimationRow;
                    if (owner.frame == 4)
                    {
                        owner.counter -= 0.0334f;
                    }
                    else if (owner.frame == 5)
                    {
                        owner.counter -= 0.0334f;
                    }
                }
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame)
            {
                owner.counter -= hitFrameCounterDelay;
                PerformMeleeAttack(true, false);
            }
            else if (attackOnFollowUpFrames && owner.frame > hitFrame && !hero.MeleeHasHit)
            {
                PerformMeleeAttack(false, false);
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        protected override void PerformMeleeAttack(bool shouldTryHitTerrain, bool playMissSound)
        {
            bool flag;
            Map.DamageDoodads(3, DamageType.Knifed, X + (float)(Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
            hero.KickDoors(kickDoorRange);
            if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX), Y + hitOffsetY,
                    owner.transform.localScale.x * knockbackX, knockbackY, true, false, owner.IsMine, false, true))
            {
                sound.PlaySoundEffectAt(meleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                hero.MeleeHasHit = true;
            }
            else if (playMissSound)
            {
                sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            hero.MeleeChosenUnit = null;
            if (hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
        }
    }
}
