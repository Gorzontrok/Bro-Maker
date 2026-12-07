using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Brominator's smash melee. `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `animationRow`, `hitFrame`, `attackOnFollowUpFrames`, `hitRangeX`,
    /// `hitRangeY`, `hitOffsetX` and `hitOffsetY` drive only the uppercut, which is drawn from `animationRow` or `alternatePunchAnimationRow` at random and whose damage and
    /// hit speed the `upperCut…` fields set, `hitFrameCounterDelay` is the uppercut's pause on `counterFrame`, and `damage`, `damageType`, `knockbackX` and `knockbackY` apply
    /// only to the aerial smash's hit.
    /// </summary>
    [MeleePreset("Brominator")]
    public class BrominatorMelee : SmashMelee
    {
        protected override HeroType SourceBroType => HeroType.Brominator;

        /// <summary>Second sprite sheet row the uppercut is drawn from, picked at random against `animationRow`.</summary>
        public int alternatePunchAnimationRow;

        public BrominatorMelee()
        {
            animationRow = 9;
            alternatePunchAnimationRow = 10;
            attackOnFollowUpFrames = false;
        }

        protected override void SetPunchAnimationRow()
        {
            if (Random.value > 0.5f)
            {
                currentPunchAnimationRow = animationRow;
            }
            else
            {
                currentPunchAnimationRow = alternatePunchAnimationRow;
            }
        }

        protected override void OnAfterStartMeleeCommon()
        {
        }

        protected override void SmashPerformAttackCheck()
        {
            if (owner.frame == smashHitFrame && !hero.MeleeHasHit && !owner.IsOnGround())
            {
                PerformSmashAttack();
            }
        }

        protected override void AnimatePunchMissSound()
        {
            if (owner.frame == hitFrame && !hero.MeleeHasHit && !hero.HasPlayedMissSound)
            {
                sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                hero.HasPlayedMissSound = true;
            }
        }

        protected override void OnUpperCutMissSound()
        {
            sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
        }

        protected override void OnUpperCutTerrainHit()
        {
            sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
        }
    }
}
