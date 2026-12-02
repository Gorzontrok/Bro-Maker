using BroMakerLib.Abilities;
using Newtonsoft.Json;
using Rogueforce;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Shared base for shockwave specials. Extended by: BroCeasarSpecial, BronanSpecial.</summary>
    public abstract class ShockwaveSpecial : SpecialAbility
    {
        /// <summary>Passed to the game's shockwave as `createWavesInAir`. If true, the wave keeps going where there is no ground under it, as Bronan's does.</summary>
        public bool createWavesInAir = true;

        public AudioClip[] special3Sounds;

        /// <summary>Distance, in world units, the shockwave travels along the ground in the bro's facing direction.</summary>
        public float shockwaveRange = 144f;

        /// <summary>Diameter, in world units, of the area of ground and damageable objects damaged on takeoff.</summary>
        public float groundDamageRange = 16f;

        /// <summary>
        /// Damage dealt to the ground and damageable objects on takeoff, which the `Bronan` special scales by the game's bro damage modifier and the `BroCeasar` special doesn't.
        /// </summary>
        public int groundDamage = 20;

        /// <summary>Upward launch force applied when activating without a dash.</summary>
        public float jumpForceNormal = 210f;

        /// <summary>Upward launch force applied when activating while dashing.</summary>
        public float jumpForceDashing = 280f;

        /// <summary>
        /// Horizontal blast force added to the bro's velocity when activating without a dash, or set as its whole blast velocity by the `BroCeasar` special.
        /// </summary>
        public float blastForceNormal = 90f;

        /// <summary>Horizontal blast force added to the bro's velocity when activating while dashing.</summary>
        public float blastForceDashing = 200f;

        /// <summary>Playback volume for the sound played when the special is pressed.</summary>
        public float pressSpecialSoundVolume = 0.5f;

        /// <summary>Playback volume for the shockwave impact sound.</summary>
        public float useSpecialSoundVolume = 0.4f;

        /// <summary>
        /// Seconds after landing during which fire, special, down, left, right and high-five input is suppressed, ending at the latest when the animation reaches `endFrame`. On
        /// the `BroCeasar` special left and right are forced toward the facing direction instead.
        /// </summary>
        public float stampDelay = 0.4f;

        /// <summary>
        /// Multiplier on gravity from the press until the animation first reaches `triggerFrame`, and again after the landing, so lower values make the leap rise higher.
        /// </summary>
        public float slamGravityMultiplier = 0.5f;

        /// <summary>Seconds the first animation frame is held, while the bro starts rising from the press.</summary>
        public float windUpFrameRate = 0.18f;

        /// <summary>Seconds each animation frame after the first is held, except `slowFrame`.</summary>
        public float slamFrameRate = 0.034f;

        /// <summary>Animation frame that plays at `slowFrameRate` instead of `slamFrameRate`, or none when zero or below.</summary>
        public int slowFrame = -1;

        /// <summary>Seconds `slowFrame` is held.</summary>
        public float slowFrameRate = 0.1f;

        /// <summary>
        /// Number of frames the animation steps back each time it reaches `triggerFrame` before the bro lands, so the leap loops over that many frames ending at `triggerFrame`.
        /// </summary>
        public int loopFrameCount = 2;

        /// <summary>Extra time on `triggerFrame` when the animation doesn't loop back from it.</summary>
        public float triggerFrameCounterDelay = 0.06f;

        /// <summary>Animation frame held `hangFrameCounterDelay` longer at the end of the slam.</summary>
        public int hangFrame = 8;

        /// <summary>Extra time subtracted from the frame counter on `hangFrame`.</summary>
        public float hangFrameCounterDelay = 0.15f;

        /// <summary>Animation frame at which the special ends and the gun comes back out.</summary>
        public int endFrame = 10;

        [JsonIgnore] protected bool readyForBlast;
        [JsonIgnore] protected bool setupBlastReadiness;
        [JsonIgnore] protected float currentStampDelay;
        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private bool blockedWallClimb;
        [JsonIgnore] private bool originalCanWallClimb;

        public ShockwaveSpecial()
        {
            animationRow = 8;
            animationColumn = 0;
            animationFrameCount = 9;
            triggerFrame = 2;
        }

        /// <summary>Vanilla bro to source sounds and `faderSpritePrefab` from.</summary>
        protected override HeroType SourceBroType => HeroType.BronanTheBrobarian;

        /// <summary>
        /// Returns true when the owner is of the preset's source bro's class, the only owner whose gun frame the special's end resets, and one on which a `triggerFrame` the
        /// special never sees arms no blast, as on the game's own bro.
        /// </summary>
        protected virtual bool OwnerIsSourceBro => false;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (special3Sounds == null)
            {
                special3Sounds = sourceBro.soundHolder.special3Sounds.CloneArray();
            }
            if (owner.faderSpritePrefab == null)
            {
                owner.faderSpritePrefab = sourceBro.faderSpritePrefab;
                assignedFaderSpritePrefab = true;
            }
        }

        public override void Cleanup()
        {
            if (owner != null && assignedFaderSpritePrefab)
            {
                owner.faderSpritePrefab = null;
                assignedFaderSpritePrefab = false;
            }
            if (owner != null)
            {
                RestoreWallClimb();
            }
        }

        private void RestoreWallClimb()
        {
            if (blockedWallClimb)
            {
                owner.canWallClimb = originalCanWallClimb;
                blockedWallClimb = false;
            }
        }

        public override void PressSpecial()
        {
            if (owner.hasBeenCoverInAcid || hero.UsingSpecial || owner.health <= 0 || hero.DoingMelee)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                MapController.DamageGround(owner, ValueOrchestrator.GetModifiedDamage(groundDamage, PlayerNum), DamageType.Normal, groundDamageRange, X, Y, null, false);
                EffectsController.CreateGroundWave(X, Y, 2f);
                if (!hero.UsingSpecial)
                {
                    Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, pressSpecialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount);
                }
                hero.UsingSpecial = true;
                owner.frame = 0;
                hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                if (owner.actionState == ActionState.ClimbingLadder)
                {
                    owner.actionState = ActionState.Idle;
                }
                if (owner.dashing)
                {
                    owner.yI = jumpForceDashing;
                    owner.xIBlast += owner.transform.localScale.x * blastForceDashing;
                }
                else
                {
                    owner.yI = jumpForceNormal;
                    owner.xIBlast += owner.transform.localScale.x * blastForceNormal;
                }
                readyForBlast = false;
                setupBlastReadiness = false;
                hero.ChangeFrame();
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            // Code outside the special can advance `frame` past `triggerFrame` without a step here, and on a bro of another class the blast must still follow the press.
            bool skippedTrigger = !OwnerIsSourceBro && !setupBlastReadiness && owner.frame > triggerFrame;
            if (skippedTrigger)
            {
                owner.frame = triggerFrame;
            }
            hero.FrameRate = frameRate;
            int column = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            if (owner.frame == 0)
            {
                hero.FrameRate = windUpFrameRate;
            }
            else
            {
                hero.FrameRate = slamFrameRate;
                if (owner.frame == slowFrame)
                {
                    hero.FrameRate = slowFrameRate;
                }
                hero.CreateFaderTrailInstance();
            }
            if (owner.frame == triggerFrame)
            {
                if (!setupBlastReadiness)
                {
                    readyForBlast = true;
                    setupBlastReadiness = true;
                }
                if (readyForBlast)
                {
                    owner.frame -= loopFrameCount;
                }
                else
                {
                    owner.counter = -triggerFrameCounterDelay;
                }
                // A bro already standing gets no landing to fire the blast.
                if (skippedTrigger && owner.actionState != ActionState.Jumping && owner.IsOnGround())
                {
                    HandleAfterLand();
                    return;
                }
            }
            if (owner.frame == hangFrame)
            {
                owner.counter -= hangFrameCounterDelay;
            }
            if (owner.frame >= endFrame)
            {
                if (OwnerIsSourceBro)
                {
                    hero.GunFrame = 0;
                }
                owner.frame = 0;
                hero.ActivateGun();
                hero.UsingSpecial = false;
                RestoreWallClimb();
                hero.ChangeFrame();
                currentStampDelay = 0f;
            }
        }

        public override void HandleAfterLand()
        {
            if (readyForBlast)
            {
                readyForBlast = false;
                owner.frame = triggerFrame + 1;
                hero.ChangeFrame();
                UseSpecial();
                currentStampDelay = stampDelay;
            }
        }

        public override void UseSpecial()
        {
            ExplosionGroundWave wave = EffectsController.CreateHugeShockWave(X + (owner.transform.localScale.x * -12f), Y + owner.headHeight, shockwaveRange, createWavesInAir);
            FullScreenFlashEffect.FlashHot(1f, owner.transform.position);
            wave.playerNum = PlayerNum;
            wave.avoidObject = owner;
            wave.origins = owner;
            owner.SpecialAmmo--;
            HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
            Sound.GetInstance().PlaySoundEffectAt(special3Sounds, useSpecialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount);
            if (owner.transform.localScale.x > 0f)
            {
                wave.leftWave = false;
            }
            else
            {
                wave.rightWave = false;
            }
            owner.xI = 0f;
            owner.xIBlast = 0f;
            owner.yI = 50f;
        }

        public override bool HandleApplyFallingGravity()
        {
            if (hero.IsInQuicksand)
            {
                return base.HandleApplyFallingGravity();
            }
            if (hero.UsingSpecial && !readyForBlast)
            {
                owner.yI -= 1100f * hero.DeltaTime * slamGravityMultiplier;
                return false;
            }
            return base.HandleApplyFallingGravity();
        }

        public override void HandleAfterCheckInput()
        {
            if (currentStampDelay > 0f)
            {
                owner.fire = false;
                owner.special = false;
                owner.down = false;
                owner.left = false;
                owner.right = false;
                hero.HighFive = false;
            }
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleIsOverLadder()
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            readyForBlast = false;
            hero.UsingSpecial = false;
            RestoreWallClimb();
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleCalculateMovement(ref float xI, ref float yI)
        {
            return true;
        }

        public override void HandleAfterCalculateMovement()
        {
            if (hero.UsingSpecial)
            {
                if (!blockedWallClimb)
                {
                    originalCanWallClimb = owner.canWallClimb;
                    blockedWallClimb = true;
                }
                owner.canWallClimb = false;
                owner.xI *= 1f - (hero.DeltaTime * 12f);
            }
            else
            {
                RestoreWallClimb();
            }
        }

        public override void Update()
        {
            if (currentStampDelay > 0f)
            {
                currentStampDelay -= hero.DeltaTime;
            }
        }
    }
}
