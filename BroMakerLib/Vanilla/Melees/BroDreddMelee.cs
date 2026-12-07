using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Bro Dredd's taser melee. `animationFrameCount`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, the taser shocks on every odd frame from
    /// `hitFrame`, and on reaching `endFrame` the animation loops back to `shockLoopFrame`.
    /// </summary>
    [MeleePreset("BroDredd")]
    public class BroDreddMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.BroDredd;

        /// <summary>Exclusive end of the `hitFrameCounterDelay` pause window that starts at `hitFrame`.</summary>
        public int counterDelayEndFrame = 5;

        /// <summary>Frame the taser animation loops back to on reaching `endFrame`.</summary>
        public int shockLoopFrame = 5;

        /// <summary>Number of taser loops past which the melee ends.</summary>
        public int shockLoopCount = 5;

        /// <summary>Frame after which a dashing taser melee switches from `jumpingAnimationRow` back to `animationRow`.</summary>
        public int dashRowSwitchFrame = 5;

        [JsonIgnore] private int shockFrameCounter;
        [JsonIgnore] private Unit previouslyTasedUnit;
        [JsonIgnore] private int tasedCount;

        public BroDreddMelee()
        {
            meleeType = BroBase.MeleeType.Tazer;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 25;
            animationFrameCount = 7;
            frameRate = 0.025f;
            jumpingAnimationRow = 10;
            damage = 1;
            damageType = "Shock";
            hitRangeX = 13f;
            hitRangeY = 24f;
            hitOffsetX = 4f;
            hitOffsetY = 8f;
            knockbackX = 0f;
            knockbackY = 0f;
            hitFrame = 3;
            restartFrame = 2;
            endFrame = 7;
            hitFrameCounterDelay = 0.033f;
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                shockFrameCounter = 0;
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
            int num = animationRow;
            if (hero.StandingMelee)
            {
                num = animationRow;
            }
            else if (hero.JumpingMelee)
            {
                num = jumpingAnimationRow;
            }
            else if (hero.DashingMelee)
            {
                if (owner.frame > dashRowSwitchFrame)
                {
                    num = animationRow;
                }
                else
                {
                    num = jumpingAnimationRow;
                }
            }
            if (owner.frame >= hitFrame && owner.frame < counterDelayEndFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            if (owner.frame >= endFrame)
            {
                shockFrameCounter++;
                owner.frame = shockLoopFrame;
            }
            if (owner.frame >= hitFrame)
            {
                EffectsController.CreateSparkParticle(X + (owner.transform.localScale.x * 10f), Y + 11f, 0f, 1.5f, 0f, 0f, 0f, Color.Lerp(Color.cyan, Color.white, Random.value),
                    Random.Range(0.1f, 0.4f));
            }
            int num2 = animationColumn + owner.frame;
            hero.Sprite.SetLowerLeftPixel((float)(num2 * hero.SpritePixelWidth), (float)(num * hero.SpritePixelHeight));
            if (owner.frame >= hitFrame && owner.frame % 2 == 1)
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Shock, X + (float)(owner.Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                Unit unit = Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX), Y + hitOffsetY,
                    owner.transform.localScale.x * knockbackX, knockbackY, false, true, owner.IsMine, false, true);
                if (unit != null)
                {
                    hero.MeleeHasHit = true;
                    if (unit == previouslyTasedUnit)
                    {
                        tasedCount++;
                        if (tasedCount > 12)
                        {
                            unit.Damage(tasedCount / 12, DamageType.Plasma, 0f, 0f, owner.Direction, owner, unit.X, unit.Y + 5f);
                        }
                    }
                    else
                    {
                        tasedCount = 0;
                        previouslyTasedUnit = unit;
                    }
                }
                if (hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                hero.PerformedMeleeAttack = true;
                sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.35f, owner.transform.position, Random.Range(0.9f, 1.1f), true, false, false, 0f);
            }
            if (shockFrameCounter > shockLoopCount)
            {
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
            if (hero.JumpingMelee)
            {
                if (owner.IsOnGround())
                {
                    hero.JumpingMelee = false;
                }
            }
            else if (hero.DashingMelee)
            {
                if (hero.MeleeChosenUnit != null)
                {
                    if (owner.frame < 2)
                    {
                        owner.xI = 0f;
                        owner.yI = 0f;
                    }
                    else if (owner.frame < 5)
                    {
                        float num = hero.MeleeChosenUnit.X - ((float)owner.Direction * 8f) - owner.X;
                        owner.xI = num / 0.1f;
                        owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
                    }
                    else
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
                    else if (owner.frame < 5)
                    {
                        owner.xI = owner.speed * (float)owner.Direction;
                        owner.yI = 0f;
                    }
                    else
                    {
                        owner.xI = 0f;
                    }
                }
            }
            else
            {
                owner.xI = 0f;
                if (owner.Y > owner.groundHeight + 1f)
                {
                    hero.CancelMelee();
                }
            }
        }

        public override void HandleAfterCheckInput()
        {
            if (owner.left || owner.right)
            {
                tasedCount = 0;
            }
        }
    }
}
