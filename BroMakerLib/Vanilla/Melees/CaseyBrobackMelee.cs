using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Casey Broback's knife melee. The `knockbackX` push flips direction after every hit check, hit or miss.</summary>
    [MeleePreset("CaseyBroback")]
    public class CaseyBrobackMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.CaseyBroback;

        /// <summary>Frame the swing jumps to on each melee press, after a new swing has drawn frame 0, so the swing skips frames 1 to `startFrame`.</summary>
        public int startFrame = 1;

        /// <summary>Volume of the fall sound played on a mook that the swing connects with.</summary>
        public float fallSoundVolume = 0.3f;

        /// <summary>Pitch of the melee hit sound.</summary>
        public float hitSoundPitch = 1.5f;

        [JsonIgnore] private int meleeDirection = 1;

        public CaseyBrobackMelee()
        {
            meleeType = BroBase.MeleeType.Knife;
            customStart = false;
            punchMovement = false;
            animationRow = 1;
            animationColumn = 25;
            animationFrameCount = 7;
            frameRate = 0.025f;
            jumpingAnimationRow = 6;
            jumpingAnimationColumn = 17;
            damage = 0;
            damageType = "Melee";
            hitRangeX = 14f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 150f;
            knockbackY = 750f;
            hitFrame = 3;
            restartFrame = 3;
            endFrame = 6;
            hitFrameCounterDelay = 0.066f;
            terrainDamage = 2;
        }

        public override void StartMelee()
        {
            base.StartMelee();
            owner.frame = startFrame;
        }

        protected override void PerformMeleeAttack(bool shouldTryHitTerrain, bool playMissSound)
        {
            Unit unit = Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX), Y + hitOffsetY,
                owner.transform.localScale.x * knockbackX * meleeDirection, knockbackY, true, false, owner.IsMine, false, true);
            if (unit != null)
            {
                Mook mook = unit as Mook;
                if (mook != null)
                {
                    mook.PlayFallSound(fallSoundVolume);
                }
                sound.PlaySoundEffectAt(meleeHitSounds, 1f, owner.transform.position, hitSoundPitch, true, false, false, 0f);
                hero.MeleeHasHit = true;
            }
            else if (playMissSound)
            {
                sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
            }
            hero.MeleeChosenUnit = null;
            if (hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
            meleeDirection *= -1;
        }
    }
}
