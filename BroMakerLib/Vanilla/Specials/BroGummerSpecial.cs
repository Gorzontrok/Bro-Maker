using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Burt Brommer's targeting-system sniper shot. `animationRow` and `animationColumn` set the frame held while targeting, and `animationFrameCount`, `frameRate`,
    /// `triggerFrame`, `instantUse`, `blockMovement` and `deactivateGun` have no effect.
    /// </summary>
    [SpecialPreset("BurtBrommer")]
    public class BroGummerSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroGummer;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BroGummer sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroGummer;
            if (sourceBro == null)
            {
                return;
            }
            if (special2Sounds == null)
            {
                special2Sounds = sourceBro.soundHolder.special2Sounds.CloneArray();
            }
            if (special3Sounds == null)
            {
                special3Sounds = sourceBro.soundHolder.special3Sounds.CloneArray();
            }
            if (special4Sounds == null)
            {
                special4Sounds = sourceBro.soundHolder.special4Sounds.CloneArray();
            }
            if (targetSystemPrefab == null)
            {
                targetSystemPrefab = sourceBro.broGummerSniperTargetPrefab;
            }
            if (sniperBulletPrefab == null)
            {
                sniperBulletPrefab = sourceBro.specialSniperBulletPrefab;
            }
        }

        /// <summary>How long the targeting cursor stays active before auto-firing.</summary>
        public float targetingDuration = 5f;

        public float scanningRange = 10f;
        public float specialCooldownDelay = 0.13f;

        /// <summary>
        /// Guided sniper round fired at the locked targets, one per use since the round paths itself to each locked target in turn, so `count` and `spread` have no effect. `speed`
        /// and `speedY` set the round's straight flight until it finds a path to a target, which is its whole flight when no target is locked, and along a path it takes its own
        /// prefab's speed.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 800f,
            speedY = 0f,
            offsetX = 6f,
            offsetY = 11f
        };

        /// <summary>Horizontal impulse applied backward on the bro when the shot fires.</summary>
        public float recoilForce = 110f;

        public float extraFireDelay = 0.3f;

        /// <summary>Gun sprite frame shown while the targeting system is active, from which the gun lowers one frame at a time after the shot.</summary>
        public int targetingGunFrame = 12;

        /// <summary>Gun sprite row shown while the targeting system is active. After the shot the gun lowers on the first gun row whatever this row is.</summary>
        public int targetingGunRow = 0;

        public AudioClip[] special2Sounds;
        public AudioClip[] special3Sounds;
        public AudioClip[] special4Sounds;

        [JsonIgnore] private bool usingTargetingSystem;
        [JsonIgnore] private float targetingTime;
        [JsonIgnore] private float specialCooldownTimer;
        [JsonIgnore] private RobrocopTargetingSystem targetSystem;
        [JsonIgnore] private RobrocopTargetingSystem targetSystemPrefab;
        [JsonIgnore] private Projectile sniperBulletPrefab;
        [JsonIgnore] private Projectile remB;
        [JsonIgnore] private AudioSource heartbeatSound;
        [JsonIgnore] private List<BroforceObject> targettedUnits = new List<BroforceObject>();
        [JsonIgnore] private List<AnimatedIcon> targettedTargets = new List<AnimatedIcon>();
        [JsonIgnore] private List<Unit> currentTargetingUnitStreak = new List<Unit>();
        [JsonIgnore] private List<TargetableObject> currentTargetingObjectStreak = new List<TargetableObject>();

        public BroGummerSpecial()
        {
            animationRow = 10;
            animationColumn = 0;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner, sniperBulletPrefab);
        }

        public override void PressSpecial()
        {
            if (owner.IsAlive() && !owner.hasBeenCoverInAcid && !hero.DoingMelee)
            {
                UseSpecial();
            }
        }

        public override void UseSpecial()
        {
            if (specialCooldownTimer < specialCooldownDelay)
            {
                return;
            }
            specialCooldownTimer = 0f;
            if (remB != null)
            {
                return;
            }
            if (owner.IsMine)
            {
                if (owner.SpecialAmmo > 0 && !usingTargetingSystem)
                {
                    owner.SpecialAmmo--;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                    if (owner is BroGummer)
                    {
                        hero.GunFrame = targetingGunFrame;
                    }
                    else
                    {
                        // A countdown left from the previous shot would draw over the targeting cell.
                        EndGunCountdown();
                    }
                    hero.SetGunSprite(targetingGunFrame, targetingGunRow);
                    owner.fire = false;
                    hero.ControllingProjectile = true;
                    if (owner.player != null)
                    {
                        owner.player.SetAvatarSpecialFrame(5f);
                    }
                    owner.frame = 0;
                    Sound.GetInstance().PlaySoundEffectAt(special2Sounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                    heartbeatSound = Sound.GetInstance().PlaySoundEffectAt(special3Sounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                    usingTargetingSystem = true;
                    targetingTime = targetingDuration;
                    DirectionEnum direction = owner.transform.localScale.x <= 0f ? DirectionEnum.Left : DirectionEnum.Right;
                    if (targetSystemPrefab != null)
                    {
                        targetSystem = Networking.Networking.Instantiate(targetSystemPrefab, owner.transform.position + (Vector3.up * 6.5f), Quaternion.identity, null, false);
                        targetSystem.SetupTargetting(owner, direction);
                    }
                    targettedUnits = new List<BroforceObject>();
                    currentTargetingObjectStreak = new List<TargetableObject>();
                    currentTargetingUnitStreak = new List<Unit>();
                    targettedTargets = new List<AnimatedIcon>();
                }
                else if (usingTargetingSystem)
                {
                    FireSpecial();
                }
                else
                {
                    HeroController.FlashSpecialAmmo(PlayerNum);
                    hero.ActivateGun();
                }
            }
        }

        private void FireSpecial()
        {
            if (targetSystem != null)
            {
                targetSystem.DestroyNetworked();
            }
            usingTargetingSystem = false;
            if (!(owner is BroGummer))
            {
                StartGunCountdown(targetingGunFrame, 0);
            }
            Sound.GetInstance().PlaySoundEffectAt(attackSounds, 1f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            Sound.GetInstance().PlaySoundEffectAt(special4Sounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            if (heartbeatSound != null)
            {
                heartbeatSound.Stop();
            }
            EffectsController.CreateMuzzleFlashBigEffect(X + (owner.Direction * 14f), Y + 8f, -25f, owner.Direction * 80f, 0f);
            if (owner.player != null)
            {
                owner.player.hud.specialFrameTime = 0f;
            }
            owner.xIBlast -= owner.Direction * recoilForce;
            if (projectile.basePrefab != null)
            {
                remB = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (projectile.offsetX * owner.transform.localScale.x),
                    Y + projectile.offsetY, owner.transform.localScale.x * projectile.speed, projectile.speedY, true, PlayerNum, true, false, 0f);
                BulletGuidedRobrocop guided = remB.GetComponent<BulletGuidedRobrocop>();
                if (guided != null)
                {
                    guided.targetUnits = new List<BroforceObject>(targettedUnits);
                    guided.targetIcons = new List<AnimatedIcon>(targettedTargets);
                }
            }
        }

        public override void HandleAfterCheckInput()
        {
            if (!usingTargetingSystem || targetSystem == null)
            {
                return;
            }
            if (owner.up)
            {
                targetSystem.TravelDirection = DirectionEnum.Up;
            }
            else if (owner.down)
            {
                targetSystem.TravelDirection = DirectionEnum.Down;
            }
            else if (owner.left)
            {
                targetSystem.TravelDirection = DirectionEnum.Left;
            }
            else if (owner.right)
            {
                targetSystem.TravelDirection = DirectionEnum.Right;
            }
            else
            {
                targetSystem.TravelDirection = DirectionEnum.None;
            }

            owner.up = false;
            owner.left = false;
            owner.right = false;
            owner.down = false;
            owner.buttonJump = false;
            targetingTime -= hero.DeltaTime;
            if (targetingTime < 0f)
            {
                FireSpecial();
            }
        }

        public override bool HandleUseFire()
        {
            if (usingTargetingSystem)
            {
                FireSpecial();
                owner.fireDelay = extraFireDelay;
                return false;
            }
            return base.HandleUseFire();
        }

        public override bool HandleRunGun()
        {
            // Burt Brommer's own gun code skips itself on his own targeting flag, which this special doesn't set.
            if (usingTargetingSystem && owner is BroGummer)
            {
                hero.SetGunSprite(hero.GunFrame, targetingGunRow);
                return false;
            }
            return base.HandleRunGun();
        }

        public override void HandleAfterRunGun()
        {
            if (usingTargetingSystem && !(owner is BroGummer))
            {
                hero.SetGunSprite(targetingGunFrame, targetingGunRow);
            }
            base.HandleAfterRunGun();
        }

        public override bool HandleUpdate()
        {
            if (specialCooldownTimer < specialCooldownDelay)
            {
                specialCooldownTimer += Time.deltaTime;
            }
            return true;
        }

        public override void Update()
        {
            if (usingTargetingSystem && targetSystem != null)
            {
                Unit nextUnit = Map.GetNextClosestUnit(PlayerNum, targetSystem.TravelDirection, scanningRange, scanningRange, targetSystem.transform.position.x,
                    targetSystem.transform.position.y, currentTargetingUnitStreak);
                if (nextUnit != null)
                {
                    targettedUnits.Add(nextUnit);
                    currentTargetingUnitStreak.Add(nextUnit);
                    FollowingObject marker = Object.Instantiate(ProjectileController.instance.targetPrefab);
                    marker.Follow(nextUnit.transform, Vector3.up * 8f, 0);
                    targettedTargets.Add(marker.GetComponent<AnimatedIcon>());
                    targetSystem.PlayHitSound();
                    Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                }
                else
                {
                    TargetableObject nextTarget = Map.GetNextClosestTargetableObject(PlayerNum, targetSystem.TravelDirection, scanningRange, scanningRange,
                        targetSystem.transform.position.x, targetSystem.transform.position.y, currentTargetingObjectStreak);
                    if (nextTarget != null)
                    {
                        targettedUnits.Add(nextTarget);
                        currentTargetingObjectStreak.Add(nextTarget);
                        Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                        FollowingObject marker = Object.Instantiate(ProjectileController.instance.targetPrefab);
                        marker.Follow(nextTarget.transform, Vector3.zero, 0);
                        targettedTargets.Add(marker.GetComponent<AnimatedIcon>());
                        targetSystem.PlayHitSound();
                    }
                }
            }
        }

        public override void HandleLateUpdate()
        {
            if (usingTargetingSystem)
            {
                hero.Sprite.SetLowerLeftPixel(animationColumn * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (usingTargetingSystem)
            {
                FireSpecial();
                owner.fireDelay = extraFireDelay;
            }
            return base.HandleDeath(xI, yI, damage);
        }
    }
}
