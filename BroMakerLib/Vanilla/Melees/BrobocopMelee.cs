using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Brobocop's data-stab melee. The stab hits the first unit within `hitRangeX`, horizontally and vertically, of a point `hitRangeX` plus `hitOffsetX` ahead of the bro and
    /// pushes it with the bro's own speed, so `knockbackX`, `knockbackY` and `hitRangeY` have no effect, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have none
    /// either, `jumpingAnimationRow` draws only a jumping melee, and `hitFrameCounterDelay` pauses `counterDelayFrame` rather than `hitFrame`.
    /// </summary>
    [MeleePreset("Brobocop")]
    public class BrobocopMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Brobocop;

        /// <summary>Damage dealt to doodads by the punch.</summary>
        public int doodadDamage = 3;

        /// <summary>Reach of the punch's doodad damage from its center, horizontally and vertically.</summary>
        public float doodadRange = 6f;

        /// <summary>Door kick range for the punch.</summary>
        public float kickDoorRange = 24f;

        /// <summary>Frame on which the frame counter is delayed by `hitFrameCounterDelay`.</summary>
        public int counterDelayFrame = 3;

        /// <summary>Volume for alternate melee hit sound.</summary>
        public float hitSoundVolume = 0.5f;

        /// <summary>Volume for miss sound.</summary>
        public float missSoundVolume = 0.3f;

        public BrobocopMelee()
        {
            meleeType = BroBase.MeleeType.BrobocopPunch;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 25;
            animationFrameCount = 9;
            jumpingAnimationRow = 10;
            hitFrame = 4;
            restartFrame = 4;
            endFrame = 7;
            hitFrameCounterDelay = 0.0334f;
            damage = 4;
            damageType = "SilencedBullet";
            hitRangeX = 6f;
            hitOffsetX = 7f;
            hitOffsetY = 8f;
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else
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
            if (hero.JumpingMelee)
            {
                num2 = jumpingAnimationRow;
            }
            if (owner.frame == counterDelayFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !hero.MeleeHasHit)
            {
                Vector3 vector = new Vector3(X + ((float)owner.Direction * (hitRangeX + hitOffsetX)), Y + hitOffsetY, 0f);
                bool flag;
                Map.DamageDoodads(doodadDamage, DamageType.Melee, vector.x, vector.y, 0f, 0f, doodadRange, PlayerNum, out flag, null);
                hero.KickDoors(kickDoorRange);
                List<Unit> list = new List<Unit>();
                Unit firstUnit = Map.GetFirstUnit(owner, PlayerNum, hitRangeX, vector.x, vector.y, true, true, list);
                if (firstUnit)
                {
                    firstUnit.Damage(damage, parsedDamageType, owner.xI, owner.yI, (int)Mathf.Sign(owner.xI), owner, X, Y);
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                else
                {
                    if (!hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.HasPlayedMissSound = true;
                }
                hero.MeleeChosenUnit = null;
                if (!hero.MeleeHasHit && hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            if (hero.JumpingMelee)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
            }
            if (!hero.JumpingMelee)
            {
                if (hero.MeleeChosenUnit != null)
                {
                    if (owner.frame < 2)
                    {
                        owner.xI = 0f;
                        owner.yI = 0f;
                    }
                    else if (owner.frame <= 5)
                    {
                        float num = (hero.MeleeChosenUnit.transform.position - (Vector3.right * (float)owner.Direction * 12f)).x - owner.X;
                        owner.xI = num / 0.08f;
                        owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.8f, owner.speed * 1.8f);
                    }
                    else if (owner.frame <= 7)
                    {
                        owner.xI = 0f;
                    }
                }
                else if (hero.MeleeChosenUnit == null)
                {
                    if (owner.frame < 2)
                    {
                        owner.xI = 0f;
                        owner.yI = 0f;
                    }
                    else if (owner.frame <= 5)
                    {
                        owner.xI = owner.speed * 1.7f * owner.transform.localScale.x;
                    }
                    else if (owner.frame <= 7)
                    {
                        owner.xI = 0f;
                    }
                }
                hero.ApplyFallingGravity();
            }
            if (!hero.JumpingMelee && !hero.DashingMelee && hero.MeleeChosenUnit == null)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
                owner.xI = 0f;
                if (owner.Y > owner.groundHeight + 1f)
                {
                    hero.CancelMelee();
                }
            }
        }
    }
}
