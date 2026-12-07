using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Shared base for the disembowel and baseball-bat melees. Extended by: BrocheteMelee, SnakeBroskinMelee.</summary>
    public abstract class DisembowelMelee : MeleeAbility
    {
        public DisembowelMelee()
        {
            restartFrame = 4;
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
    }

    /// <summary>
    /// Brochete's disembowel melee. It strikes the unit the melee press picks on every frame from `hitFrame` through `endFrame` while that unit stays picked, a unit that can
    /// be disemboweled being let go on frame 4 or on `hitFrame` if later, so `knockbackX`, `knockbackY`, `hitRangeX`, `hitRangeY`, `hitOffsetX` and `hitOffsetY` have no
    /// effect, `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have none either, and `damage` and `damageType` apply only
    /// to a unit that can be disemboweled, any other taking 4 melee damage per strike.
    /// </summary>
    [MeleePreset("Brochete")]
    public class BrocheteMelee : DisembowelMelee
    {
        protected override HeroType SourceBroType => HeroType.Brochete;

        /// <summary>The `SoundHolder`'s `alternateMeleeHitSound2`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeHitSounds2;

        [JsonIgnore] private SpriteSM disembowelmentViscera;

        public BrocheteMelee()
        {
            hitFrame = 4;
            meleeType = BroBase.MeleeType.Disembowel;
            customStart = false;
            punchMovement = false;
            animationColumn = 25;
            animationRow = 9;
            animationFrameCount = 8;
            endFrame = 7;
            damage = 25;
            damageType = "Disembowel";
            terrainDamage = 2;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Brochete sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Brochete;
            if (sourceBro != null)
            {
                if (alternateMeleeHitSounds2 == null)
                {
                    alternateMeleeHitSounds2 = sourceBro.soundHolder.alternateMeleeHitSound2.CloneArray();
                }
                disembowelmentViscera = sourceBro.disembowelmentViscera;
            }
        }

        public override void AnimateMelee()
        {
            AnimateMeleeCommonWithFrameRate();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame >= hitFrame)
            {
                if (hero.MeleeChosenUnit != null)
                {
                    if (hero.MeleeChosenUnit.CanDisembowel)
                    {
                        hero.MeleeChosenUnit.ForceFaceDirection(-owner.Direction);
                        hero.MeleeChosenUnit.Damage(damage, parsedDamageType, 0f, 0f, owner.Direction, owner, owner.X, owner.Y);
                    }
                    else
                    {
                        hero.MeleeChosenUnit.Damage(4, DamageType.Melee, 0f, 0f, owner.Direction, owner, owner.X, owner.Y);
                    }
                    if (!hero.MeleeHasHit)
                    {
                        EffectsController.CreateProjectilePopWhiteEffect(hero.MeleeChosenUnit.X - (8f * owner.transform.localScale.x), owner.Y + owner.height);
                    }
                    Map.PanicUnits(owner.X, owner.Y, 84f, 24f, 2f, true, false);
                    if (!hero.MeleeHasHit)
                    {
                        sound.PlaySoundEffectAt(alternateMeleeHitSounds, 1f, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.MeleeHasHit = true;
                }
                else
                {
                    if (!hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.HasPlayedMissSound = true;
                }
                if (hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                if (hero.HighFive && !hero.JumpingMelee && hero.MeleeChosenUnit != null)
                {
                    owner.frame = 3;
                }
            }
            if (owner.frame == 3)
            {
                if (hero.MeleeChosenUnit != null)
                {
                    owner.counter -= 0.1f;
                }
                else
                {
                    owner.counter -= 0.066f;
                }
            }
            if (owner.frame == 4)
            {
                owner.counter -= 0.066f;
            }
            if (owner.frame == Mathf.Max(hitFrame, 4) && hero.MeleeChosenUnit != null && hero.MeleeChosenUnit.canDisembowel)
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds2, 1f, owner.transform.position, 1f, true, false, false, 0f);
                SpriteSM spriteSM = Object.Instantiate<SpriteSM>(disembowelmentViscera);
                spriteSM.transform.localPosition = hero.MeleeChosenUnit.transform.position;
                spriteSM.transform.localScale = hero.MeleeChosenUnit.transform.localScale;
                hero.MeleeChosenUnit = null;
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
                    else if (owner.frame <= 4)
                    {
                        float num = (hero.MeleeChosenUnit.transform.position - (Vector3.right * (float)owner.Direction * 12f)).x - owner.X;
                        owner.xI = num / 0.1f;
                        owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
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
                    else if (owner.frame <= 3)
                    {
                        owner.xI = owner.speed * 2f * owner.transform.localScale.x;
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
