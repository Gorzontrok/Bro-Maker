using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for punch melee, on which `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect. Used by: McBrover, BroMax,
    /// DoubleBroSeven, Xebro. Extended by: BroGummerMelee, TheBrolanderMelee, BroveHeartMelee, DirtyHarryMelee.
    /// </summary>
    [MeleePreset("PunchMelee")]
    public class PunchMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.BroMax;

        /// <summary>Range of the door kick performed on each punch.</summary>
        public float kickRange = 25f;

        /// <summary>Frame the punch animation hangs on for extra time.</summary>
        public int hangFrame = 5;

        /// <summary>Extra time subtracted from the frame counter on `hangFrame`.</summary>
        public float hangFrameCounterDelay = 0.1002f;

        /// <summary>Volume for alternate melee hit sound.</summary>
        public float hitSoundVolume = 0.5f;

        /// <summary>Volume for miss sound.</summary>
        public float missSoundVolume = 0.15f;

        public PunchMelee()
        {
            meleeType = BroBase.MeleeType.Punch;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 25;
            animationFrameCount = 9;
            hitFrame = 3;
            hitFrameCounterDelay = 0.0334f;
            restartFrame = 4;
            endFrame = 7;
            attackOnFollowUpFrames = false;
            damage = 4;
            damageType = "Melee";
            knockbackX = 250f;
            knockbackY = 250f;
            hitRangeX = 6f;
            hitRangeY = 12f;
            hitOffsetX = 13f;
            hitOffsetY = 8f;
            terrainDamage = 2;
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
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
        }

        public override void AnimateMelee()
        {
            AnimateMeleeCommonWithFrameRate();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            if (owner.frame == hangFrame)
            {
                owner.counter -= hangFrameCounterDelay;
            }
            if (owner.frame == hitFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !hero.MeleeHasHit)
            {
                PerformPunchAttack(true, true);
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        protected virtual void PerformPunchAttack(bool shouldTryHitTerrain, bool playMissSound)
        {
            Vector3 vector = new Vector3(owner.X + ((float)owner.Direction * hitOffsetX), owner.Y + hitOffsetY, 0f);
            bool flag;
            Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, owner.playerNum, out flag, null);
            hero.KickDoors(kickRange);
            if (Map.HitClosestUnit(owner, owner.playerNum, damage, parsedDamageType, hitRangeX, hitRangeY, vector.x, vector.y, owner.transform.localScale.x * knockbackX,
                    knockbackY, true, false, owner.IsMine, false, true))
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                hero.MeleeHasHit = true;
                EffectsController.CreateProjectilePopWhiteEffect(owner.X + ((owner.width + 4f) * owner.transform.localScale.x), owner.Y + owner.height + 4f);
            }
            else
            {
                if (playMissSound && !hero.HasPlayedMissSound)
                {
                    sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.HasPlayedMissSound = true;
            }
            hero.MeleeChosenUnit = null;
            if (!hero.MeleeHasHit && hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
            hero.TriggerBroMeleeEvent();
        }
    }
}
