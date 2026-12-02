using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bro Caesar's shockwave charge. It leaps with `jumpForceNormal` and `blastForceNormal` whether the bro is dashing or not and plays no press sound, so `jumpForceDashing`,
    /// `blastForceDashing` and `pressSpecialSoundVolume` have no effect, and neither do `frameRate`, `blockMovement`, `deactivateGun` and `instantUse`. `triggerFrame` is the
    /// frame the leap's animation loops back from until the bro lands, where the shockwave fires, and `animationFrameCount` only caps the sprite column, as the special ends at
    /// `endFrame`.
    /// </summary>
    [SpecialPreset("BroCeasar")]
    public class BroCeasarSpecial : ShockwaveSpecial
    {
        /// <summary>Projectile fired backward during the shockwave dash, each shot's recoil thrusting the bro forward.</summary>
        public Projectile shockwaveProjectile;

        [JsonIgnore] private Shrapnel shockwaveBulletShell;

        /// <summary>Seconds between consecutive shockwave bullets. On a Bro Caesar bro the minigun's `fireRate` times them instead, as the game's does.</summary>
        public float shockwaveFireRate = 0.033f;

        /// <summary>Playback volume for the per-bullet attack sound.</summary>
        public float shockwaveAttackSoundVolume = 0.3f;

        /// <summary>Seconds the shockwave dash keeps firing after the special is pressed.</summary>
        public float shockwaveBoostDuration = 0.4f;

        /// <summary>Base speed of each shockwave bullet, which flies backward at three quarters of it and downward at three quarters of that.</summary>
        public float shockwaveProjectileSpeed = 400f;

        /// <summary>Horizontal spawn offset of each shockwave bullet, applied along the bro's facing direction.</summary>
        public float shockwaveProjectileOffsetX = -16f;

        /// <summary>Vertical spawn offset of each shockwave bullet.</summary>
        public float shockwaveProjectileOffsetY = 10f;

        /// <summary>
        /// First of the `spinGunFrameCount` gun sprite columns the minigun spin cycles through while the shockwave dash fires. The special hides the gun on each of its animation
        /// frames, as the game's Bro Caesar does, so a spin cell is seen only when other code brings the gun out during the dash, until the special's next animation frame, and the
        /// last one for a moment when the special ends before the recoil after the dash reaches its first cell. Has no effect on a Bro Caesar bro.
        /// </summary>
        public int spinGunColumn = 3;

        /// <summary>Number of gun sprite columns the minigun spin cycles through, seen as `spinGunColumn` describes. Has no effect on a Bro Caesar bro.</summary>
        public int spinGunFrameCount = 4;

        /// <summary>
        /// Seconds each minigun spin cell is held, which also decides which wind-down cell shows first and when, as the wind-down continues the spin's counters. Has no effect on a
        /// Bro Caesar bro.
        /// </summary>
        public float spinGunFrameRate = 0.0334f;

        /// <summary>
        /// First of the `windDownGunFrameCount` gun sprite columns the minigun wind-down cycles through from the end of the recoil after the shockwave dash, seen after the special
        /// ends, between the bro's own gun draws. Has no effect on a Bro Caesar bro.
        /// </summary>
        public int windDownGunColumn = 7;

        /// <summary>Number of gun sprite columns the minigun wind-down cycles through. Has no effect on a Bro Caesar bro.</summary>
        public int windDownGunFrameCount = 2;

        /// <summary>
        /// Hold time of each minigun wind-down cell, counted in seconds weighted by the wind-down time left, so the cells slow as it runs out. Has no effect on a Bro Caesar bro.
        /// </summary>
        public float windDownGunFrameRate = 0.0667f;

        /// <summary>
        /// Seconds the minigun winds down, counted from the end of the recoil after the shockwave dash, unless the bro fires after the special. Has no effect on a Bro Caesar bro.
        /// </summary>
        public float windDownDuration = 1.5f;

        /// <summary>Gun sprite row of the minigun spin, recoil and wind-down cells. Has no effect on a Bro Caesar bro.</summary>
        public int shockwaveGunRow = 0;

        protected override HeroType SourceBroType => HeroType.HaleTheBro;

        [JsonIgnore] private float specialShootBoostTime;
        [JsonIgnore] private float shockwaveFireCounter;
        [JsonIgnore] private float pushBackForceM = 1f;
        [JsonIgnore] private BroCeasar ownerAsCeasar;
        [JsonIgnore] private bool clearedFire;
        [JsonIgnore] private bool fireLoopPaused;
        [JsonIgnore] private bool fireHeldThroughPause;
        [JsonIgnore] private float windDownTime;
        [JsonIgnore] private float windCounter;
        [JsonIgnore] private int windFrame;
        [JsonIgnore] private float gunCounter;
        [JsonIgnore] private int gunFrame;
        [JsonIgnore] private int gunCell;
        [JsonIgnore] private bool boosting;

        private static readonly AccessTools.FieldRef<BroCeasar, float> ceasarPushBackForceM = AccessTools.FieldRefAccess<BroCeasar, float>("pushBackForceM");

        private bool SharesMinigun => ownerAsCeasar != null && SpecialStateActive;

        protected override bool OwnerIsSourceBro => ownerAsCeasar != null;

        public BroCeasarSpecial()
        {
            createWavesInAir = false;
            jumpForceNormal = 230f;
            blastForceNormal = 140f;
            slowFrame = 3;
            BroCeasar sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroCeasar;
            if (sourceBro != null)
            {
                shockwaveProjectile = sourceBro.projectile;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerAsCeasar = owner as BroCeasar;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BroCeasar sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroCeasar;
            if (sourceBro == null)
            {
                return;
            }
            if (shockwaveBulletShell == null)
            {
                shockwaveBulletShell = sourceBro.bulletShell;
            }
        }

        public override void PressSpecial()
        {
            if (owner.hasBeenCoverInAcid || hero.UsingSpecial || owner.health <= 0)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                MapController.DamageGround(owner, groundDamage, DamageType.Normal, groundDamageRange, X, Y, null, false);
                EffectsController.CreateGroundWave(X, Y, 2f);
                hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                if (!hero.DoingMelee)
                {
                    hero.UsingSpecial = true;
                    hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                }
                if (owner.actionState == ActionState.ClimbingLadder)
                {
                    owner.actionState = ActionState.Idle;
                }
                specialShootBoostTime = shockwaveBoostDuration;
                shockwaveFireCounter = 0f;
                gunCell = -1;
                pushBackForceM = ownerAsCeasar != null ? ceasarPushBackForceM(ownerAsCeasar) : 1f;
                owner.xI = owner.transform.localScale.x * owner.speed;
                owner.dashing = true;
                owner.yI = jumpForceNormal;
                owner.xIBlast = owner.transform.localScale.x * blastForceNormal;
                readyForBlast = false;
                setupBlastReadiness = false;
                owner.frame = 0;
                hero.ChangeFrame();
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override bool HandleRunGun()
        {
            boosting = hero.UsingSpecial && specialShootBoostTime > 0f;
            if (boosting)
            {
                specialShootBoostTime -= hero.DeltaTime;
                if (SharesMinigun)
                {
                    owner.fire = true;
                    owner.wasFire = true;
                }
                else
                {
                    shockwaveFireCounter += hero.DeltaTime;
                    if (shockwaveFireCounter >= shockwaveFireRate)
                    {
                        shockwaveFireCounter -= shockwaveFireRate;
                        FireShockwaveBullet(pushBackForceM);
                        gunFrame = 3;
                        hero.FireFlashAvatar();
                    }
                    pushBackForceM = Mathf.Clamp(pushBackForceM + (hero.DeltaTime * 6f), 1f, 12f);
                    if (ownerAsCeasar != null)
                    {
                        owner.fire = false;
                        owner.wasFire = false;
                    }
                }
                owner.fireDelay = 0f;
            }
            else if (hero.UsingSpecial && ownerAsCeasar != null)
            {
                owner.fire = false;
                owner.wasFire = false;
            }
            if (!hero.UsingSpecial && owner.fire)
            {
                windDownTime = 0f;
            }
            return true;
        }

        public override void HandleAfterRunGun()
        {
            if (SharesMinigun || hero.WallDrag)
            {
                return;
            }
            if (boosting)
            {
                windDownTime = windDownDuration;
                windCounter += hero.DeltaTime;
                if (windCounter >= spinGunFrameRate)
                {
                    windCounter -= spinGunFrameRate;
                    windFrame++;
                    gunCell = spinGunColumn + (windFrame % spinGunFrameCount);
                }
            }
            else if (gunFrame > 0)
            {
                gunCounter += hero.DeltaTime;
                if (gunCounter > 0.0334f)
                {
                    gunCounter -= 0.0334f;
                    gunFrame--;
                    gunCell = gunFrame;
                }
            }
            else
            {
                if (windDownTime > 0f)
                {
                    windDownTime -= hero.DeltaTime;
                    windCounter += hero.DeltaTime * windDownTime;
                    if (windCounter >= windDownGunFrameRate)
                    {
                        windCounter -= windDownGunFrameRate;
                        windFrame++;
                        hero.SetGunSprite(windDownGunColumn + (windFrame % windDownGunFrameCount), shockwaveGunRow);
                    }
                }
                return;
            }
            if (gunCell >= 0)
            {
                hero.SetGunSprite(gunCell, shockwaveGunRow);
            }
        }

        public override bool HandleRunFiring()
        {
            bool refuse = ownerAsCeasar == null && (hero.UsingSpecial || clearedFire);
            clearedFire = false;
            if (refuse)
            {
                fireLoopPaused = true;
                return false;
            }
            // A fire held through the whole special resumes as a hold, not as a press after no release.
            if (fireLoopPaused && fireHeldThroughPause && owner.fire)
            {
                owner.wasFire = true;
            }
            fireLoopPaused = false;
            return true;
        }

        public override bool HandleUseFire()
        {
            if (SharesMinigun && hero.UsingSpecial)
            {
                FireShockwaveBullet(ceasarPushBackForceM(ownerAsCeasar));
                hero.GunFrame = 3;
                return false;
            }
            return true;
        }

        private void FireShockwaveBullet(float pushBackForce)
        {
            if (shockwaveProjectile == null)
            {
                return;
            }
            float x = X + (owner.transform.localScale.x * shockwaveProjectileOffsetX);
            float y = Y + shockwaveProjectileOffsetY;
            float xSpeed = -(owner.transform.localScale.x * shockwaveProjectileSpeed) * 0.75f;
            float ySpeed = Mathf.Abs(xSpeed) * -0.75f;
            // The value is unused, but without this draw the shot's later random draws no longer match the game's.
            Random.Range(-20, 20);

            owner.xIBlast += owner.transform.localScale.x * 1f * pushBackForce;
            owner.yI += 3f * pushBackForce;

            if (shockwaveBulletShell != null)
            {
                EffectsController.CreateShrapnel(shockwaveBulletShell, x + (owner.transform.localScale.x * -5f), y, 1f, 30f, 1f, -owner.transform.localScale.x * 40f, 70f);
            }
            EffectsController.CreateMuzzleFlashEffect(x, y, -25f, xSpeed * 0.01f, ySpeed * 0.01f, owner.transform);
            ProjectileController.SpawnProjectileLocally(shockwaveProjectile, owner, x, y, xSpeed, ySpeed, PlayerNum);

            if (y > owner.groundHeight)
            {
                owner.yI += Mathf.Clamp(3f * pushBackForce, 3f, 16f);
            }

            if (attackSounds != null && attackSounds.Length > 0)
            {
                sound.PlaySoundEffectAt(attackSounds, shockwaveAttackSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            }
            Map.DisturbWildLife(X, Y, 60f, PlayerNum);
        }

        public override void HandleAfterCheckInput()
        {
            bool fireHeld = owner.fire;
            base.HandleAfterCheckInput();
            // Cleared before the movement step's press test, with the fire loop refused, so another bro starts no fire and its fire loop sees no edge during the special.
            clearedFire = hero.UsingSpecial && ownerAsCeasar == null;
            if (clearedFire)
            {
                fireHeldThroughPause = (!fireLoopPaused || fireHeldThroughPause) && fireHeld;
                owner.fire = false;
            }
            if (hero.UsingSpecial && owner.transform.localScale.x > 0f)
            {
                owner.left = false;
                owner.right = true;
            }
            else if (hero.UsingSpecial && owner.transform.localScale.x < 0f)
            {
                owner.right = false;
                owner.left = true;
            }
        }
    }
}
