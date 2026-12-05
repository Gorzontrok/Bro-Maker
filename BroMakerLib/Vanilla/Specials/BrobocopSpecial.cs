using System.Collections;
using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Brobocop's tracking Auto 9 barrage special. The shots play `attackSounds`.</summary>
    [SpecialPreset("Brobocop")]
    public class BrobocopSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Brobocop;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Brobocop sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Brobocop;
            if (sourceBro == null)
            {
                return;
            }
            if (remoteProjectilePrefab == null)
            {
                remoteProjectilePrefab = sourceBro.remoteProjectile;
            }
            if (targetSystemPrefab == null)
            {
                targetSystemPrefab = sourceBro.targetSystemPrefab;
            }
        }

        public BrobocopSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        /// <summary>How long the targeting cursor stays active before auto-firing.</summary>
        public float targetingDuration = 5f;

        public float scanningRange = 10f;
        public float specialCooldownDelay = 0.13f;

        /// <summary>
        /// Guided Auto 9 shot fired at each locked target. `speed`, `speedY` and `spread` set the shot's straight flight until it finds a path to its target, and along the path it
        /// takes its own prefab's speed.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 400f,
            speedY = 0f,
            offsetX = 0f,
            offsetY = 6.5f
        };

        /// <summary>Delay in seconds between shots at successive locked targets.</summary>
        public float missileFireInterval = 0.12f;

        /// <summary>Gun sprite column shown as each guided shot is fired at a locked target, from which the gun lowers one frame at a time after the shot.</summary>
        public int targetingGunColumn = 3;

        /// <summary>Gun sprite row shown as each guided shot is fired at a locked target. After the shot the gun lowers on the first gun row whatever this row is.</summary>
        public int targetingGunRow = 0;

        [JsonIgnore] private bool usingTargetingSystem;
        [JsonIgnore] private bool firingSpecial;
        [JsonIgnore] private float targetingTime;
        [JsonIgnore] private float specialCooldownTimer;
        [JsonIgnore] private float currentTargetingStreakTime;
        [JsonIgnore] private RobrocopTargetingSystem targetSystem;
        [JsonIgnore] private RobrocopTargetingSystem targetSystemPrefab;
        [JsonIgnore] private Projectile remoteProjectilePrefab;
        [JsonIgnore] private List<BroforceObject> targettedUnits = new List<BroforceObject>();
        [JsonIgnore] private List<AnimatedIcon> targettedTargets = new List<AnimatedIcon>();
        [JsonIgnore] private List<Unit> currentTargetingUnitStreak = new List<Unit>();
        [JsonIgnore] private List<TargetableObject> currentTargetingObjectStreak = new List<TargetableObject>();

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner, remoteProjectilePrefab);
        }

        public override void UseSpecial()
        {
            if (specialCooldownTimer < specialCooldownDelay)
            {
                return;
            }
            specialCooldownTimer = 0f;
            if (owner.IsMine)
            {
                if (owner.SpecialAmmo > 0 && !usingTargetingSystem && !firingSpecial)
                {
                    owner.SpecialAmmo--;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                    usingTargetingSystem = true;
                    targetingTime = targetingDuration;
                    DirectionEnum direction = owner.transform.localScale.x <= 0f ? DirectionEnum.Left : DirectionEnum.Right;
                    if (targetSystemPrefab != null)
                    {
                        targetSystem = Networking.Networking.Instantiate(targetSystemPrefab, owner.transform.position + (Vector3.up * 6.5f), Quaternion.identity, false);
                        targetSystem.SetupTargetting(owner, direction);
                    }
                    targettedUnits = new List<BroforceObject>();
                    currentTargetingObjectStreak = new List<TargetableObject>();
                    currentTargetingUnitStreak = new List<Unit>();
                    targettedTargets = new List<AnimatedIcon>();
                }
                else if (usingTargetingSystem && !firingSpecial)
                {
                    FireSpecial();
                }
                else
                {
                    if (owner.SpecialAmmo <= 0)
                    {
                        HeroController.FlashSpecialAmmo(PlayerNum);
                    }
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
            firingSpecial = true;
            owner.StartCoroutine(ShootSpecialEnumerator());
        }

        private IEnumerator ShootSpecialEnumerator()
        {
            while (targettedUnits.Count > 0)
            {
                if (owner.health <= 0)
                {
                    yield break;
                }
                if (targettedUnits[0] != null && targettedUnits[0].health > 0)
                {
                    if (projectile.basePrefab != null)
                    {
                        for (int i = 0; i < projectile.count; i++)
                        {
                            Vector2 velocity = projectile.GetSpawnVector(Direction * projectile.speed, projectile.speedY, i);
                            Projectile missile = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX),
                                Y + projectile.offsetY, velocity.x, velocity.y, false, PlayerNum, false, false, 0f);
                            BulletGuidedRobrocop guided = missile.GetComponent<BulletGuidedRobrocop>();
                            if (guided != null)
                            {
                                guided.targetUnits = new List<BroforceObject> { targettedUnits[0] };
                                guided.targetIcons = new List<AnimatedIcon> { targettedTargets[0] };
                            }
                        }
                    }
                    targettedUnits.RemoveAt(0);
                    targettedTargets.RemoveAt(0);
                    Sound.GetInstance().PlaySoundEffectAt(attackSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount);
                    owner.gunSprite.SetLowerLeftPixel(hero.GunSpritePixelWidth * targetingGunColumn, hero.GunSpritePixelHeight * (1 + targetingGunRow));
                    if (owner is Brobocop)
                    {
                        hero.GunFrame = targetingGunColumn;
                    }
                    else
                    {
                        StartGunCountdown(targetingGunColumn, 0);
                    }
                    yield return new WaitForSeconds(missileFireInterval);
                }
                else
                {
                    targettedUnits.RemoveAt(0);
                    if (targettedTargets.Count > 0 && targettedTargets[0] != null)
                    {
                        Object.Destroy(targettedTargets[0].gameObject);
                    }
                    if (targettedTargets.Count > 0)
                    {
                        targettedTargets.RemoveAt(0);
                    }
                }
            }
            targettedUnits = null;
            currentTargetingUnitStreak = null;
            currentTargetingObjectStreak = null;
            usingTargetingSystem = false;
            firingSpecial = false;
        }

        public override void HandleAfterCheckInput()
        {
            if (!usingTargetingSystem || targetSystem == null)
            {
                return;
            }
            currentTargetingStreakTime += hero.DeltaTime;
            DirectionEnum prevDirection = targetSystem.TravelDirection;
            if (owner.up)
            {
                targetSystem.TravelDirection = DirectionEnum.Up;
            }
            if (owner.down)
            {
                targetSystem.TravelDirection = DirectionEnum.Down;
            }
            if (owner.left)
            {
                targetSystem.TravelDirection = DirectionEnum.Left;
            }
            if (owner.right)
            {
                targetSystem.TravelDirection = DirectionEnum.Right;
            }
            if (prevDirection != targetSystem.TravelDirection && currentTargetingStreakTime > 0.3f)
            {
                currentTargetingStreakTime = 0f;
                currentTargetingUnitStreak = new List<Unit>();
                currentTargetingObjectStreak = new List<TargetableObject>();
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
                    currentTargetingStreakTime = 0f;
                    FollowingObject marker = Object.Instantiate(ProjectileController.instance.targetPrefab);
                    marker.Follow(nextUnit.transform, Vector3.up * 8f, 0);
                    targettedTargets.Add(marker.GetComponent<AnimatedIcon>());
                    targetSystem.PlayHitSound();
                }
                else
                {
                    TargetableObject nextTarget = Map.GetNextClosestTargetableObject(PlayerNum, targetSystem.TravelDirection, scanningRange, scanningRange,
                        targetSystem.transform.position.x, targetSystem.transform.position.y, currentTargetingObjectStreak);
                    if (nextTarget != null)
                    {
                        targettedUnits.Add(nextTarget);
                        currentTargetingObjectStreak.Add(nextTarget);
                        currentTargetingStreakTime = 0f;
                        FollowingObject marker = Object.Instantiate(ProjectileController.instance.targetPrefab);
                        marker.Follow(nextTarget.transform, Vector3.zero, 0);
                        targettedTargets.Add(marker.GetComponent<AnimatedIcon>());
                        targetSystem.PlayHitSound();
                    }
                }
            }
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            if (targettedTargets != null)
            {
                for (int i = 0; i < targettedTargets.Count; i++)
                {
                    if (targettedTargets[i] != null)
                    {
                        targettedTargets[i].GoAway();
                    }
                }
            }
        }
    }
}
