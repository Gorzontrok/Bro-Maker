using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for pistol-whip melee, on which `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have no effect. Used
    /// by: BroHard. Extended by: BoondockBroMelee.
    /// </summary>
    [MeleePreset("PistolWhipMelee")]
    public class PistolWhipMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.BroHard;

        public PistolWhipMelee()
        {
            meleeType = BroBase.MeleeType.PistolWhip;
            customStart = true;
            punchMovement = false;
            animationRow = 9;
            animationColumn = 27;
            animationFrameCount = 7;
            frameRate = 0.025f;
            damage = 4;
            damageType = "Melee";
            hitRangeX = 8f;
            hitRangeY = 16f;
            hitOffsetX = 11f;
            hitOffsetY = 8f;
            knockbackX = 150f;
            knockbackY = 0f;
            hitFrame = 3;
            restartFrame = 4;
            endFrame = 4;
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
            else
            {
                hero.MeleeFollowUp = true;
            }
            hero.StartMeleeCommon();
        }

        public override void AnimateMelee()
        {
            hero.AnimateMeleeCommon();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            hero.FrameRate = frameRate;
            if (owner.frame >= 2 && owner.frame <= 4)
            {
                owner.counter -= 0.0334f;
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !hero.MeleeHasHit)
            {
                Vector3 vector = new Vector3(X + (Direction * hitOffsetX), Y + hitOffsetY, 0f);
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, PlayerNum, out flag, null);
                hero.KickDoors(26f);
                if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, vector.x, vector.y, owner.transform.localScale.x * knockbackX, knockbackY,
                        true, false, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.8f, owner.transform.position, Random.Range(0.9f, 1.1f), true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                hero.MeleeChosenUnit = null;
                if (!hero.MeleeHasHit && hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                if (!hero.MeleeHasHit)
                {
                    if (!hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, 0.15f, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.HasPlayedMissSound = true;
                }
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }
    }
}
