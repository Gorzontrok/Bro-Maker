using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Snake Broskin's baseball-bat melee. `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have no effect.
    /// </summary>
    [MeleePreset("SnakeBroskin")]
    public class SnakeBroskinMelee : DisembowelMelee
    {
        protected override HeroType SourceBroType => HeroType.SnakeBroSkin;

        public SnakeBroskinMelee()
        {
            meleeType = BroBase.MeleeType.Custom;
            customStart = true;
            punchMovement = true;
            animationColumn = 24;
            animationRow = 10;
            animationFrameCount = 9;
            frameRate = 0.025f;
            hitFrame = 3;
            endFrame = 8;
            damage = 5;
            damageType = "Melee";
            hitRangeX = 12f;
            hitRangeY = 16f;
            hitOffsetX = 15f;
            hitOffsetY = 10f;
            knockbackX = 450f;
            knockbackY = 220f;
            terrainDamage = 2;
        }

        public override void AnimateMelee()
        {
            hero.AnimateMeleeCommon();
            hero.FrameRate = frameRate;
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            if (owner.frame == 2)
            {
                owner.counter -= 0.0334f;
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !hero.MeleeHasHit)
            {
                Vector3 vector = new Vector3(owner.X + ((float)owner.Direction * hitOffsetX), owner.Y + hitOffsetY, 0f);
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, owner.playerNum, out flag, null);
                hero.KickDoors(25f);
                if (Map.HitClosestUnit(owner, owner.playerNum, damage, parsedDamageType, hitRangeX, hitRangeY, vector.x, vector.y, owner.transform.localScale.x * knockbackX,
                        knockbackY, true, false, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.9f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    EffectsController.CreateProjectilePopWhiteEffect(owner.X + ((owner.width + 10f) * owner.transform.localScale.x), owner.Y + owner.height + 4f);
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
                if (hitTerrain && !hero.MeleeHasHit && TryMeleeTerrain(0, terrainDamage))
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
            hero.ApplyFallingGravity();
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
                    if (hero.MeleeChosenUnit != null)
                    {
                        float num2 = hero.MeleeChosenUnit.X - ((float)owner.Direction * 8f) - owner.X;
                        owner.xI = num2 / 0.1f;
                        owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
                    }
                    else
                    {
                        owner.xI = owner.speed * (float)owner.Direction;
                        owner.yI = 0f;
                    }
                }
                else if (owner.frame <= 7)
                {
                    owner.xI = 0f;
                }
            }
            else if (owner.Y > owner.groundHeight + 1f)
            {
                hero.CancelMelee();
            }
        }
    }
}
