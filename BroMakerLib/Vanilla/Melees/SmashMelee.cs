using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using Rogueforce;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Shared base for smash melee. Extended by: BrominatorMelee, TankBroMelee, BronanMelee.</summary>
    public abstract class SmashMelee : MeleeAbility
    {
        /// <summary>Damage dealt by the ground uppercut.</summary>
        public int upperCutDamage = 4;

        /// <summary>
        /// Horizontal speed, on top of the bro's own, of the uppercut's hit, given to the unit it strikes without a knockback, so it moves most units only when the uppercut kills
        /// them.
        /// </summary>
        public float upperCutXI = 10f;

        /// <summary>
        /// Vertical speed, on top of the bro's own, of the uppercut's hit, given to the unit it strikes without a knockback, so it moves most units only when the uppercut kills
        /// them, though a hit speed above 200 also throws a surviving mook into a back somersault or tumble.
        /// </summary>
        public float upperCutYI = 750f;

        /// <summary>Radius of the landing blast, inside which enemies beyond `smashExplodeKillRange` are only knocked back.</summary>
        public float smashExplodeRange = 64f;

        /// <summary>Radius within which the landing blast damages enemies, up to `smashExplodeRange`.</summary>
        public float smashExplodeKillRange = 20f;

        /// <summary>
        /// Speed pushing every unit but the bro away from the landing blast's center, except that an enemy inside `smashExplodeKillRange` gets it as the blast's hit speed instead,
        /// which moves most enemies only when the blast kills them.
        /// </summary>
        public float smashExplodeForce = 300f;

        /// <summary>Upward speed added to the landing blast's push.</summary>
        public float smashExplodeYI = 240f;

        /// <summary>Diameter of the ground the landing blast damages, in world units.</summary>
        public float smashGroundDamageRange = 25f;

        /// <summary>Distance the ground wave travels along the ground to each side of the landing point.</summary>
        public float smashGroundWaveSize = 80f;

        /// <summary>Horizontal range of the aerial smash hit detection box.</summary>
        public float smashHitRangeX = 8f;

        /// <summary>Vertical range of the aerial smash hit detection box.</summary>
        public float smashHitRangeY = 16f;

        /// <summary>Horizontal offset from the bro, in the facing direction, of the aerial smash hit detection box.</summary>
        public float smashHitOffsetX = 8f;

        /// <summary>Vertical offset from the bro of the aerial smash hit detection box.</summary>
        public float smashHitOffsetY = 8f;

        /// <summary>Frame at which the punch animation resets the frame counter.</summary>
        public int counterFrame = 4;

        /// <summary>End of the punch hit-detection window, exclusive.</summary>
        public int hitEndFrame = 6;

        /// <summary>Frame at which the aerial smash lands its hit and nudges the frame counter.</summary>
        public int smashHitFrame = 4;

        /// <summary>Time subtracted from the frame counter on `smashHitFrame` during the aerial smash.</summary>
        public float smashCounterDelay = 0.3f;

        /// <summary>Sprite sheet row used for the aerial smash animation.</summary>
        public int smashAnimationRow = 11;

        /// <summary>The `SoundHolder`'s `alternateMeleeMissSound`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeMissSounds;

        public AudioClip[] special3Sounds;

        [JsonIgnore] private bool smashing;

        [JsonIgnore] private float smashingTime;

        [JsonIgnore] private bool smashBlasted;

        [JsonIgnore] protected int currentPunchAnimationRow = 9;

        public SmashMelee()
        {
            meleeType = BroBase.MeleeType.Smash;
            customStart = true;
            punchMovement = true;
            animationColumn = 24;
            animationFrameCount = 9;
            hitFrame = 3;
            restartFrame = 4;
            endFrame = 7;
            hitFrameCounterDelay = 0.066f;
            attackOnFollowUpFrames = true;
            damage = 10;
            damageType = "Crush";
            terrainDamage = 2;
            hitRangeX = 6f;
            hitRangeY = 6f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 20f;
            knockbackY = 50f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro != null)
            {
                if (alternateMeleeMissSounds == null)
                {
                    alternateMeleeMissSounds = sourceBro.soundHolder.alternateMeleeMissSound.CloneArray();
                }
                if (special3Sounds == null)
                {
                    special3Sounds = sourceBro.soundHolder.special3Sounds.CloneArray();
                }
            }
        }

        public override void StartMelee()
        {
            SetPunchAnimationRow();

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
            OnAfterStartMeleeCommon();

            smashing = hero.JumpingMelee && ShouldSmash();
            if (smashing)
            {
                smashingTime = Time.time;
                smashBlasted = false;
                owner.actionState = ActionState.Jumping;
                float searchWidth = 24f;
                float searchHeight = 128f;
                float searchX = X + (searchWidth * Direction) - 6f;
                float searchY = Y - searchHeight;
                List<Unit> unitsInRange = Map.GetUnitsInRange(searchWidth, searchHeight, searchX, searchY, true);
                hero.MeleeChosenUnit = null;
                foreach (Unit unit in unitsInRange)
                {
                    float dx = Mathf.Abs(unit.X - X);
                    float dy = Mathf.Abs(unit.Y - Y);
                    RaycastHit raycastHit;
                    if (dx * 1.5f < dy && unit.Y < Y && Physics.Raycast(owner.transform.position, unit.transform.position, out raycastHit, dy + 16f, Map.groundLayer))
                    {
                        if (raycastHit.distance > Mathf.Abs(dy) - 20f)
                        {
                            hero.MeleeChosenUnit = unit;
                        }
                        break;
                    }
                }
                OnAfterSmashSetup();
            }
        }

        /// <summary>Called after the smash target search in `StartMelee`.</summary>
        protected virtual void OnAfterSmashSetup()
        {
        }

        /// <summary>
        /// Called at the start of `StartMelee` to choose the punch animation row for this melee. Sets `currentPunchAnimationRow`, by default to `animationRow`.
        /// </summary>
        protected virtual void SetPunchAnimationRow()
        {
            currentPunchAnimationRow = animationRow;
        }

        /// <summary>Called after `StartMeleeCommon` inside `StartMelee`. By default plays `missSounds` and marks the miss sound as played.</summary>
        protected virtual void OnAfterStartMeleeCommon()
        {
            sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
            hero.HasPlayedMissSound = true;
        }

        /// <summary>Returns whether aerial smash mode should activate. By default, unless the bro is climbing a ladder.</summary>
        protected virtual bool ShouldSmash()
        {
            return owner.actionState != ActionState.ClimbingLadder;
        }

        public override void AnimateMelee()
        {
            if (!smashing)
            {
                AnimateMeleeCommonWithFrameRate();
                int punchCol = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                int punchRow = currentPunchAnimationRow;
                hero.Sprite.SetLowerLeftPixel((float)(punchCol * hero.SpritePixelWidth), (float)(punchRow * hero.SpritePixelHeight));
                if (owner.frame == counterFrame)
                {
                    owner.counter = -hitFrameCounterDelay;
                }
                if (!hero.MeleeHasHit && (owner.frame == hitFrame || (attackOnFollowUpFrames && owner.frame > hitFrame && owner.frame < hitEndFrame)))
                {
                    PerformUpperCut(true, true);
                }
                if (owner.frame >= endFrame)
                {
                    owner.frame = 0;
                    hero.CancelMelee();
                }
                AnimatePunchMissSound();
                return;
            }
            AnimateMeleeCommonWithFrameRate();
            int col = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int row = smashAnimationRow;
            if (owner.frame == smashHitFrame)
            {
                owner.counter -= smashCounterDelay;
            }
            if (hero.HighFive && owner.frame > smashHitFrame && !owner.IsOnGround())
            {
                owner.frame = smashHitFrame;
                smashBlasted = false;
            }
            hero.Sprite.SetLowerLeftPixel((float)(col * hero.SpritePixelWidth), (float)(row * hero.SpritePixelHeight));
            if (owner.frame >= endFrame)
            {
                hero.CancelMelee();
            }
        }

        /// <summary>
        /// Called at the end of each punch frame in `AnimateMelee` for miss sound logic. By default marks the miss sound as played, without playing one, while the punch hasn't
        /// hit.
        /// </summary>
        protected virtual void AnimatePunchMissSound()
        {
            if (!hero.MeleeHasHit && !hero.HasPlayedMissSound)
            {
                hero.HasPlayedMissSound = true;
            }
        }

        public override void RunMeleeMovement()
        {
            if (!smashing)
            {
                RunPunchMeleeMovement();
                return;
            }
            if (!owner.IsOnGround())
            {
                hero.ApplyFallingGravity();
            }
            if (owner.frame > 2 && !owner.IsOnGround())
            {
                owner.maxFallSpeed = hero.OriginalMaxFallSpeed * 1.3f;
                owner.yI -= 1100f * hero.DeltaTime;
            }
            if (owner.yI < owner.maxFallSpeed)
            {
                owner.yI = owner.maxFallSpeed;
            }
            if (hero.MeleeChosenUnit == null)
            {
                owner.xI *= 1f - (hero.DeltaTime * 6f);
            }
            else
            {
                float dx = hero.MeleeChosenUnit.X - X;
                owner.xI = dx / 0.1f;
                owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
            }
            SmashPerformAttackCheck();
            if (owner.IsOnGround())
            {
                if (owner.frame < 5)
                {
                    owner.frame = 5;
                    AnimateMelee();
                    owner.counter = 0f;
                }
                if (!smashBlasted && Time.time - smashingTime > 0.36f)
                {
                    smashBlasted = true;
                    hero.SetInvulnerable(0.2f, true, false);
                    MakeSmashBlast(X, Y, true);
                    owner.counter = -0.2f;
                    owner.SetFieldValue("stunTime", 0.06f);
                    smashingTime = Time.time;
                }
            }
        }

        /// <summary>
        /// Called each frame while smashing to decide when to fire `PerformSmashAttack`. By default fires it on `smashHitFrame` while the melee hasn't hit.
        /// </summary>
        protected virtual void SmashPerformAttackCheck()
        {
            if (owner.frame == smashHitFrame && !hero.MeleeHasHit)
            {
                PerformSmashAttack();
            }
        }

        protected virtual void PerformUpperCut(bool shouldTryHitTerrain, bool playMissSound)
        {
            bool flag;
            Map.DamageDoodads(3, DamageType.Knifed, X + (Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
            hero.KickDoors(24f);
            List<Unit> list = new List<Unit>();
            if (Map.HitUnits(owner, PlayerNum, upperCutDamage, upperCutDamage, DamageType.Melee, hitRangeX, hitRangeY, X + (Direction * hitOffsetX), Y + hitOffsetY,
                    owner.xI + (Direction * upperCutXI), owner.yI + upperCutYI, false, false, false, list, false, true))
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                hero.MeleeHasHit = true;
            }
            else if (playMissSound)
            {
                OnUpperCutMissSound();
            }
            hero.MeleeChosenUnit = null;
            if (hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                OnUpperCutTerrainHit();
                hero.MeleeHasHit = true;
            }
        }

        /// <summary>Called when the uppercut misses all units and `playMissSound` is true.</summary>
        protected virtual void OnUpperCutMissSound()
        {
        }

        /// <summary>Called after `TryMeleeTerrain` succeeds in the uppercut.</summary>
        protected virtual void OnUpperCutTerrainHit()
        {
        }

        protected void PerformSmashAttack()
        {
            if (!hero.HasPlayedMissSound)
            {
                sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                hero.HasPlayedMissSound = true;
            }
            Vector3 center = new Vector3(X + (Direction * smashHitOffsetX), Y + smashHitOffsetY, 0f);
            bool flag;
            Map.DamageDoodads(3, DamageType.Melee, center.x, center.y, 0f, 0f, 6f, PlayerNum, out flag, null);
            if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, smashHitRangeX, smashHitRangeY, center.x, center.y, owner.transform.localScale.x * knockbackX,
                    knockbackY, true, false, owner.IsMine, true, true))
            {
                if (!hero.MeleeHasHit)
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.MeleeHasHit = true;
            }
            hero.MeleeChosenUnit = null;
            if (hitTerrain && !hero.MeleeHasHit && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
            hero.TriggerBroMeleeEvent();
        }

        protected virtual void MakeSmashBlast(float xPoint, float yPoint, bool groundWave)
        {
            Map.ExplodeUnits(owner, 10, DamageType.Crush, smashExplodeRange, smashExplodeKillRange, xPoint, yPoint, smashExplodeForce, smashExplodeYI, PlayerNum, false, false,
                true);
            MapController.DamageGround(owner, ValueOrchestrator.GetModifiedDamage(15, PlayerNum), DamageType.Explosion, smashGroundDamageRange, xPoint, yPoint, null, false);
            EffectsController.CreateWhiteFlashPop(xPoint, yPoint);
            sound.PlaySoundEffectAt(special3Sounds, 0.25f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            if (groundWave)
            {
                EffectsController.CreateGroundWave(xPoint, yPoint + 1f, smashGroundWaveSize);
                Map.ShakeTrees(X, Y, 64f, 32f, 64f);
            }
            Map.DisturbWildLife(X, Y, 48f, PlayerNum);
        }
    }

    /// <summary>
    /// Bronan the Brobarian's smash melee. `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `animationRow`, `hitFrame`, `attackOnFollowUpFrames`,
    /// `hitRangeX`, `hitRangeY`, `hitOffsetX` and `hitOffsetY` drive only the uppercut, whose damage and hit speed the `upperCut…` fields set, `hitFrameCounterDelay` is the
    /// uppercut's pause on `counterFrame`, and `damage`, `damageType`, `knockbackX` and `knockbackY` apply only to the aerial smash's hit. `missSounds` play on every melee
    /// press, hit or miss.
    /// </summary>
    [MeleePreset("Bronan")]
    public class BronanMelee : SmashMelee
    {
        protected override HeroType SourceBroType => HeroType.BronanTheBrobarian;

        public BronanMelee()
        {
            animationRow = 9;
        }

        protected override bool ShouldSmash()
        {
            return true;
        }
    }
}
