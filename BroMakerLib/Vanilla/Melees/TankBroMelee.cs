using System.Collections.Generic;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Tank Bro's smash melee. `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `animationRow`, `hitFrame`, `attackOnFollowUpFrames`, `hitRangeX`,
    /// `hitRangeY`, `hitOffsetX` and `hitOffsetY` drive only the uppercut, whose damage and hit speed the `upperCut…` fields set, `hitFrameCounterDelay` is the uppercut's
    /// pause on `counterFrame`, and `damage`, `damageType`, `knockbackX` and `knockbackY` apply only to the aerial smash's hit. `missSounds` play on every melee press, hit or
    /// miss.
    /// </summary>
    [MeleePreset("TankBro")]
    public class TankBroMelee : SmashMelee
    {
        protected override HeroType SourceBroType => HeroType.TankBro;

        /// <summary>The `SoundHolder`'s `alternateMeleeHitSound2`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeHitSounds2;

        public TankBroMelee()
        {
            animationRow = 9;
            upperCutXI = 50f;
            upperCutYI = 550f;
            smashExplodeRange = 48f;
            smashExplodeKillRange = 12f;
            smashGroundWaveSize = 128f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro != null)
            {
                if (alternateMeleeHitSounds2 == null)
                {
                    alternateMeleeHitSounds2 = sourceBro.soundHolder.alternateMeleeHitSound2.CloneArray();
                }
            }
        }

        protected override void OnAfterSmashSetup()
        {
            if (hero.MeleeChosenUnit == null)
            {
                owner.xI = owner.transform.localScale.x * 20f;
            }
        }

        protected override void PerformUpperCut(bool shouldTryHitTerrain, bool playMissSound)
        {
            bool flag;
            Map.DamageDoodads(3, DamageType.Knifed, X + (Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
            hero.KickDoors(24f);
            List<Unit> list = new List<Unit>();
            if (Map.HitUnits(owner, PlayerNum, upperCutDamage, upperCutDamage, DamageType.Melee, hitRangeX, hitRangeY, X + (Direction * hitOffsetX), Y + hitOffsetY,
                    owner.xI + (Direction * upperCutXI), owner.yI + upperCutYI, false, false, false, list, false, true))
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds2, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                hero.MeleeHasHit = true;
            }
            hero.MeleeChosenUnit = null;
            if (hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
            else
            {
                owner.Y += 6f;
                if (hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                owner.Y -= 6f;
            }
        }

        protected override void MakeSmashBlast(float xPoint, float yPoint, bool groundWave)
        {
            Map.ExplodeUnits(owner, 10, DamageType.Crush, smashExplodeRange, smashExplodeKillRange, xPoint, yPoint, smashExplodeForce, smashExplodeYI, PlayerNum, false, false,
                true);
            MapController.DamageGround(owner, 15, DamageType.Explosion, smashGroundDamageRange, xPoint, yPoint, null, false);
            EffectsController.CreateWhiteFlashPop(xPoint, yPoint);
            sound.PlaySoundEffectAt(special3Sounds, 0.25f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            if (groundWave)
            {
                float headHeight = owner.headHeight;
                EffectsController.CreateGroundWave(xPoint, yPoint + headHeight, smashGroundWaveSize);
                Map.ShakeTrees(X, Y, 64f, 32f, 64f);
            }
            Map.DisturbWildLife(X, Y, 48f, PlayerNum);
        }
    }
}
