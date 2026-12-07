using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// The Brocketeer's jetpack-punch melee. `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, the punch retrying its hit on frames
    /// 4 and 5 whatever `hitFrame` is.
    /// </summary>
    [MeleePreset("Brocketeer")]
    public class TheBrocketeerMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.TheBrocketeer;

        /// <summary>Horizontal blast force applied each frame while the jetpack punch is in flight.</summary>
        public float jetpackThrustForce = 200f;

        /// <summary>Door kick range for the jetpack punch.</summary>
        public float kickDoorRange = 50f;

        /// <summary>Y velocity added to the bro on jetpack punch hit or terrain hit.</summary>
        public float jetpackHitYBoost = 80f;

        /// <summary>Horizontal blast speed set on the bro on a jetpack punch hit or terrain hit, positive pushing it forward and negative back.</summary>
        public float jetpackHitXBlast = -90f;

        /// <summary>Frame the punch animation hangs on for extra time.</summary>
        public int hangFrame = 5;

        /// <summary>Extra time subtracted from the frame counter on `hangFrame`.</summary>
        public float hangFrameCounterDelay = 0.1002f;

        public TheBrocketeerMelee()
        {
            meleeType = BroBase.MeleeType.JetpackPunch;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 25;
            animationFrameCount = 9;
            hitFrame = 3;
            hitFrameCounterDelay = 0.0334f;
            restartFrame = 4;
            endFrame = 7;
            damageType = "Melee";
            damage = 10;
            knockbackX = 600f;
            knockbackY = 250f;
            hitRangeX = 6f;
            hitRangeY = 12f;
            hitOffsetX = 13f;
            hitOffsetY = 8f;
            terrainDamage = 10;
        }

        public override void StartMelee()
        {
            bool canStart = !hero.DoingMelee || owner.frame > restartFrame;
            if (canStart)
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
            int col = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int row = animationRow;
            if (owner.frame == hangFrame)
            {
                owner.counter -= hangFrameCounterDelay;
            }
            if (owner.frame == hitFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            hero.Sprite.SetLowerLeftPixel((float)(col * hero.SpritePixelWidth), (float)(row * hero.SpritePixelHeight));
            if ((owner.frame == hitFrame && !hero.MeleeHasHit) || (owner.frame >= 4 && owner.frame <= 5 && !hero.MeleeHasHit))
            {
                Vector3 vector = new Vector3(X + ((float)Direction * hitOffsetX), Y + hitOffsetY, 0f);
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, PlayerNum, out flag, null);
                hero.KickDoors(kickDoorRange);
                if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, vector.x, vector.y, owner.transform.localScale.x * knockbackX, knockbackY,
                        true, false, owner.IsMine, false, true))
                {
                    SortOfFollow.Shake(0.3f, 1.5f);
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    EffectsController.CreateProjectilePopWhiteEffect(X + ((owner.width + 4f) * owner.transform.localScale.x), Y + owner.height + 4f);
                    owner.yI += jetpackHitYBoost;
                    owner.xIBlast = jetpackHitXBlast * owner.transform.localScale.x;
                }
                else
                {
                    if (!hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, 0.15f, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.HasPlayedMissSound = true;
                }
                hero.MeleeChosenUnit = null;
                if (!hero.MeleeHasHit && hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                    owner.yI += jetpackHitYBoost;
                    owner.xIBlast = jetpackHitXBlast * owner.transform.localScale.x;
                }
                hero.TriggerBroMeleeEvent();
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            hero.ApplyFallingGravity();
            if (owner.frame > 1)
            {
                if (owner.frame < 5 && !hero.MeleeHasHit)
                {
                    float jetPackFlameCounter = hero.JetPackFlameCounter;
                    jetPackFlameCounter += hero.DeltaTime;
                    if (jetPackFlameCounter > 0.0225f)
                    {
                        jetPackFlameCounter -= 0.025f;
                        hero.CreateJetpackFlamesHorizontal(new Vector3(-owner.transform.localScale.x * 150f, 0f, 0f));
                    }
                    hero.JetPackFlameCounter = jetPackFlameCounter;
                    if (owner.transform.localScale.x > 0f)
                    {
                        owner.xIBlast = jetpackThrustForce;
                    }
                    else
                    {
                        owner.xIBlast = -jetpackThrustForce;
                    }
                }
                else if (owner.frame < 7)
                {
                    owner.xIBlast *= 1f - (hero.DeltaTime * 14f);
                }
            }
            if (hero.JumpingMelee)
            {
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
            }
            else if (hero.DashingMelee)
            {
                if (owner.frame < 2)
                {
                    owner.xI = 0f;
                    owner.yI = 0f;
                }
                else if (owner.frame <= 4)
                {
                    Unit meleeChosenUnit = hero.MeleeChosenUnit;
                    if (meleeChosenUnit != null)
                    {
                        float offset = 8f;
                        float num = meleeChosenUnit.X - ((float)Direction * offset) - X;
                        if (!hero.IsInQuicksand)
                        {
                            owner.xI = num / 0.1f;
                            owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
                        }
                    }
                    else
                    {
                        if (!hero.IsInQuicksand)
                        {
                            owner.xI = owner.speed * (float)Direction;
                        }
                        owner.yI = 0f;
                    }
                }
                else if (owner.frame <= 7)
                {
                    owner.xI = 0f;
                }
            }
            else if (Y > owner.groundHeight + 1f)
            {
                hero.CancelMelee();
            }
        }
    }
}
