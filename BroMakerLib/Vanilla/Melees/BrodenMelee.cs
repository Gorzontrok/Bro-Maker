using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Broden's uppercut melee. `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, a wall the uppercut strikes takes
    /// `uppercutTerrainDamage`, so `terrainDamage` has none either, `hitFrameCounterDelay` is the pause on `hitEndFrame`, and `knockbackX` and `knockbackY` are added to the
    /// bro's own speed.
    /// </summary>
    [MeleePreset("Broden")]
    public class BrodenMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Broden;

        /// <summary>The `SoundHolder`'s `alternateMeleeMissSound`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeMissSounds;

        /// <summary>Exclusive end of the hit-detection window that starts at `hitFrame`.</summary>
        public int hitEndFrame = 7;

        /// <summary>Terrain damage dealt when the uppercut connects with a wall instead of a unit.</summary>
        public int uppercutTerrainDamage = 10;

        [JsonIgnore] private bool hasPlayedUppercutSound;

        public BrodenMelee()
        {
            meleeType = BroBase.MeleeType.Custom;
            customStart = true;
            punchMovement = false;
            animationRow = 8;
            animationColumn = 22;
            animationFrameCount = 10;
            frameRate = 0.033f;
            damage = 8;
            damageType = "Melee";
            hitRangeX = 9f;
            hitRangeY = 9f;
            hitOffsetX = 8f;
            hitOffsetY = 16f;
            knockbackX = 80f;
            knockbackY = 700f;
            hitFrame = 5;
            hitFrameCounterDelay = 0.066f;
            restartFrame = 4;
            endFrame = 9;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();

            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (alternateMeleeMissSounds == null)
            {
                alternateMeleeMissSounds = sourceBro.soundHolder.alternateMeleeMissSound.CloneArray();
            }
        }

        public override bool HandleCanStartNewMelee(ref bool result)
        {
            result = !hero.DoingMelee || owner.frame > restartFrame;
            return false;
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                owner.frame = 1;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            if (!hero.JumpingMelee)
            {
                hero.DashingMelee = true;
                owner.xI = Direction * owner.speed;
            }
            hero.StartMeleeCommon();
        }

        public override void AnimateMelee()
        {
            hero.AnimateMeleeCommon();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            hero.FrameRate = frameRate;
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitEndFrame)
            {
                owner.counter = -hitFrameCounterDelay;
            }
            if (owner.frame >= hitFrame && owner.frame < hitEndFrame && !hero.MeleeHasHit)
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, owner.X + (float)(owner.Direction * 4), owner.Y, 0f, 0f, 6f, owner.playerNum, out flag, null);
                hero.KickDoors(24f);
                List<Unit> list = new List<Unit>();
                if (Map.HitUnits(owner, owner.playerNum, damage, damage, parsedDamageType, hitRangeX, hitRangeY, owner.X + ((float)owner.Direction * hitOffsetX),
                        owner.Y + hitOffsetY, owner.xI + ((float)owner.Direction * knockbackX), owner.yI + knockbackY, false, true, false, list, false, true))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    SortOfFollow.Shake(0.3f);
                }
                else if (hitTerrain && TryMeleeTerrain(0, uppercutTerrainDamage))
                {
                    hero.MeleeHasHit = true;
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
            if (owner.frame > 1 && !hero.MeleeHasHit && !hasPlayedUppercutSound)
            {
                sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                hero.HasPlayedMissSound = true;
                hasPlayedUppercutSound = true;
            }
        }

        public override void HandleAfterResetMeleeValues()
        {
            if (owner.frame <= 1)
            {
                hasPlayedUppercutSound = false;
            }
        }
    }
}
