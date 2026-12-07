using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Broffy's stake-stab and kick melee. `knockbackX` and `knockbackY` have no effect, the running kick launching with `dashLaunchX` and `dashLaunchY` and the stab not at
    /// all, `hitFrame`, `endFrame` and `damageType` don't apply to the running kick, which uses `dashHitFrame`, `dashEndFrame` and the `Melee` damage type, and
    /// `animationFrameCount` applies only to the standing stab.
    /// </summary>
    [MeleePreset("Broffy")]
    public class BroffyMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Broffy;

        /// <summary>
        /// Number of sprite sheet columns the jumping and dashing melee step through from `jumpingAnimationColumn`, holding the last until `endFrame` or `dashEndFrame` ends the
        /// melee.
        /// </summary>
        public int jumpingAnimationFrameCount = 10;

        /// <summary>Which animation frame triggers the hit detection during a dashing melee.</summary>
        public int dashHitFrame = 5;

        /// <summary>Frame at which the dashing melee animation ends and `CancelMelee` is called.</summary>
        public int dashEndFrame = 9;

        /// <summary>Horizontal launch force applied to units hit by the dashing melee.</summary>
        public float dashLaunchX = 300f;

        /// <summary>Vertical launch force applied to units hit by the dashing melee.</summary>
        public float dashLaunchY = 240f;

        public BroffyMelee()
        {
            meleeType = BroBase.MeleeType.Knife;
            customStart = false;
            punchMovement = false;
            damageType = "SilencedBullet";
            animationRow = 1;
            animationColumn = 25;
            animationFrameCount = 7;
            jumpingAnimationRow = 6;
            jumpingAnimationColumn = 17;
            hitFrame = 3;
            endFrame = 6;
            hitFrameCounterDelay = 0.066f;
            damage = 4;
            hitRangeX = 14f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
        }

        public override void AnimateMelee()
        {
            AnimateMeleeCommonWithFrameRate();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            if (!hero.StandingMelee)
            {
                if (hero.JumpingMelee)
                {
                    num = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, jumpingAnimationFrameCount - 1);
                    num2 = jumpingAnimationRow;
                }
                else if (hero.DashingMelee)
                {
                    num = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, jumpingAnimationFrameCount - 1);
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
            int currentHitFrame = !hero.DashingMelee ? hitFrame : dashHitFrame;
            bool onHitFrame = owner.frame == currentHitFrame;
            if (onHitFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            if (onHitFrame || (attackOnFollowUpFrames && owner.frame > currentHitFrame && !hero.MeleeHasHit))
            {
                DamageType hitDamageType = !hero.DashingMelee ? parsedDamageType : DamageType.Melee;
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, X + (float)(Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                hero.KickDoors(24f);
                bool applyLaunch = false;
                float launchX = 0f;
                float launchY = 0f;
                if (hero.DashingMelee)
                {
                    applyLaunch = true;
                    launchX = Direction * dashLaunchX;
                    launchY = dashLaunchY;
                }
                if (Map.HitClosestUnit(owner, PlayerNum, damage, hitDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX), Y + hitOffsetY, launchX,
                        launchY, applyLaunch, true, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(meleeHitSounds, 1f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                else if (onHitFrame)
                {
                    sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.MeleeChosenUnit = null;
                if (hitTerrain && onHitFrame && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
            }
            int currentEndFrame = !hero.DashingMelee ? endFrame : dashEndFrame;
            if (owner.frame >= currentEndFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            if (!owner.useNewKnifingFrames)
            {
                if (owner.Y > owner.groundHeight + 1f)
                {
                    hero.ApplyFallingGravity();
                }
            }
            else if (hero.JumpingMelee)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
            }
            else if (hero.DashingMelee)
            {
                if (owner.frame <= 3)
                {
                    if (hero.MeleeChosenUnit == null)
                    {
                        if (!hero.IsInQuicksand)
                        {
                            owner.xI = owner.speed * 1f * owner.transform.localScale.x;
                        }
                        owner.yI = 0f;
                    }
                    else if (!hero.IsInQuicksand)
                    {
                        owner.xI = (owner.speed * 0.5f * owner.transform.localScale.x) + ((hero.MeleeChosenUnit.X - owner.X) * 6f);
                    }
                }
                else if (owner.frame <= 5)
                {
                    if (!hero.IsInQuicksand)
                    {
                        owner.xI = owner.speed * 0.3f * owner.transform.localScale.x;
                    }
                    hero.ApplyFallingGravity();
                }
                else
                {
                    hero.ApplyFallingGravity();
                }
            }
            else if (owner.Y > owner.groundHeight + 1f)
            {
                hero.CancelMelee();
            }
        }
    }
}
