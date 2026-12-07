using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Brodator's stealth-and-shoulder-cannon special. Stealth hides the gun from the frame it starts until the animation ends, so `deactivateGun` only matters before that.
    /// </summary>
    [SpecialPreset("Brodator")]
    public class PredabroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Predabro;

        /// <summary>Radius of the pulse scan that detects enemies, in world units.</summary>
        public float scanRange = 250f;

        /// <summary>Longest the scan runs before the stealth ends, counted at 0.9 times game time.</summary>
        public float maxPulseTime = 3.3f;

        /// <summary>Scan time, counted like `maxPulseTime`, after which the stealth ends once no target that hasn't been fired at is in sight.</summary>
        public float emptyPulseTime = 1.3f;

        /// <summary>
        /// Longest the shoulder cannon stays on one target, leaving sooner once its bullet is gone, and a lock-on that doesn't finish within it fires nothing.
        /// </summary>
        public float fireCoolDownDuration = 0.5f;

        /// <summary>Lock-ons per second the shoulder cannon completes, so below one over `fireCoolDownDuration` it never fires.</summary>
        public float lockOnSpeed = 6f;

        /// <summary>
        /// Bullet fired by the shoulder cannon, which spawns at the cannon itself and flies at the locked target at `speed`, so `offsetX`, `offsetY` and `speedY` have no effect.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 700f
        };

        /// <summary>Playback volume for the cloaking sound.</summary>
        public float cloakingSoundVolume = 0.3f;

        /// <summary>Playback volume for the shoulder cannon firing sound.</summary>
        public float cannonSoundVolume = 1f;

        /// <summary>Sound of each self-destruct countdown beep, on a bro that isn't Brodator.</summary>
        public AudioClip selfDestructSound;

        [JsonIgnore] private Material[] hudSpecialCountDownMaterials;

        [JsonIgnore] private bool scanning;
        [JsonIgnore] private int pulsesSent;
        [JsonIgnore] private float pulseTimer;
        [JsonIgnore] private float fireCoolDown;
        [JsonIgnore] private float lockOn;
        [JsonIgnore] private Predabro.SpecialState state = Predabro.SpecialState.WaitForTarget;
        [JsonIgnore] private bool atLeastOneUnitTargetedBySpecial;
        [JsonIgnore] private List<BroforceObject> targetedEntities = new List<BroforceObject>();
        [JsonIgnore] private List<BroforceObject> entitiesFiredAt = new List<BroforceObject>();
        [JsonIgnore] private BroforceObject lockingOntoUnit;
        [JsonIgnore] private Projectile lastShoulderBullet;
        [JsonIgnore] private float targettingDistance;
        [JsonIgnore] private float targettingDistancePrev;
        [JsonIgnore] private float cannonAimAngle;
        [JsonIgnore] private float prevAngle;
        [JsonIgnore] private float distanceTarget;
        [JsonIgnore] private float angleOfTarget;
        [JsonIgnore] private float glitchTimer;
        [JsonIgnore] private int glitchFrame;
        public float glitchFrameRate = 0.025f;
        [JsonIgnore] private int warningBeepCount;
        [JsonIgnore] private float selfDestructTimer;
        [JsonIgnore] private float selfDestructTimerInterval = 1f;
        [JsonIgnore] private float pitchShift;
        [JsonIgnore] private bool notConsideredDead = true;
        [JsonIgnore] private bool selfDestructed;
        [JsonIgnore] private bool fireSample;
        [JsonIgnore] private bool previousFireSample;

        public Material stealthMaterial;
        public Material stealthGunMaterial;

        /// <summary>
        /// Image for the outline drawn around the bro during stealth, laid out like the bro's body sheet with each frame at the same pixel position. Left out, Brodator's own
        /// outline frames show.
        /// </summary>
        public Material stealthOutlineMaterial;

        private static readonly Dictionary<KeyValuePair<Material, Material>, Material> stealthMaterialCache = new Dictionary<KeyValuePair<Material, Material>, Material>();
        [JsonIgnore] private Material normalMaterial;
        [JsonIgnore] private Material normalGunMaterial;
        [JsonIgnore] private Material replacedOutlineMaterial;
        [JsonIgnore] private PredabroTarget targetPrefab;
        public AudioClip cloakingSound;
        public AudioClip lazerCannonSound;
        [JsonIgnore] private Projectile shoulderCannonBullet;
        [JsonIgnore] private SpriteSM sourceCannonBaseSprite;
        [JsonIgnore] private ReplicateSprite sourceOutlineSprite;
        [JsonIgnore] private SpriteSM sourceSearchRing;
        [JsonIgnore] private SpriteSM cannonBaseSprite;
        [JsonIgnore] private Transform shoulderCannonSprite;
        [JsonIgnore] private ReplicateSprite outlineSprite;
        [JsonIgnore] private SpriteSM searchRing;
        [JsonIgnore] private SpriteSM[] laserSightLazers;

        public PredabroSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Predabro predabro = HeroController.GetHeroPrefab(SourceBroType) as Predabro;
            if (predabro == null)
            {
                return;
            }
            if (cloakingSound == null)
            {
                cloakingSound = predabro.cloakingSound;
            }
            if (lazerCannonSound == null)
            {
                lazerCannonSound = predabro.lazerCannonSound;
            }
            if (selfDestructSound == null)
            {
                selfDestructSound = predabro.selfDestructSoundSound;
            }
            if (hudSpecialCountDownMaterials == null && predabro.hudSpecialCountDownMaterials != null)
            {
                hudSpecialCountDownMaterials = (Material[])predabro.hudSpecialCountDownMaterials.Clone();
            }
            stealthMaterial = OnVanillaStealthShader(stealthMaterial, predabro.stealthMaterial);
            stealthGunMaterial = OnVanillaStealthShader(stealthGunMaterial, predabro.stealthGunMaterial);
            if (stealthOutlineMaterial != null)
            {
                stealthOutlineMaterial = OnVanillaStealthShader(stealthOutlineMaterial, GetOutlineMaterial(predabro.outlineSprite));
            }
            targetPrefab = predabro.targetPrefab;
            shoulderCannonBullet = predabro.shoulderCannonBullet;
            sourceCannonBaseSprite = predabro.shoulderCannonBaseSprite;
            sourceOutlineSprite = predabro.outlineSprite;
            sourceSearchRing = predabro.searchRing;
        }

        private static Material OnVanillaStealthShader(Material image, Material vanilla)
        {
            if (image == null || vanilla == null)
            {
                return image != null ? image : vanilla;
            }
            KeyValuePair<Material, Material> key = new KeyValuePair<Material, Material>(vanilla, image);
            if (!stealthMaterialCache.TryGetValue(key, out Material built) || built == null)
            {
                built = new Material(vanilla) { mainTexture = image.mainTexture };
                stealthMaterialCache[key] = built;
            }
            return built;
        }

        private static Material GetOutlineMaterial(ReplicateSprite outline)
        {
            if (outline == null || outline.clone == null)
            {
                return null;
            }
            Renderer renderer = outline.clone.GetComponent<Renderer>();
            return renderer != null ? renderer.sharedMaterial : null;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            projectile.Initialize(owner, shoulderCannonBullet);

            Predabro predabro = owner as Predabro;
            if (predabro != null)
            {
                shoulderCannonSprite = predabro.shoulderCannonSprite;
                outlineSprite = predabro.outlineSprite;
                searchRing = predabro.searchRing;
                laserSightLazers = predabro.laserSightLazers;
                // Keeps the game's own refund from firing beside the preset's.
                predabro.SetFieldValue("atLeastOneUnitTargetedBySpecial", true);
            }
            else
            {
                if (sourceCannonBaseSprite != null)
                {
                    cannonBaseSprite = Object.Instantiate(sourceCannonBaseSprite, owner.transform);
                    cannonBaseSprite.transform.localPosition = sourceCannonBaseSprite.transform.localPosition;
                    Transform cannon = cannonBaseSprite.transform.Find("ShoulderCannon");
                    if (cannon != null)
                    {
                        shoulderCannonSprite = cannon;
                    }
                }
                if (sourceOutlineSprite != null)
                {
                    outlineSprite = Object.Instantiate(sourceOutlineSprite, owner.transform);
                    outlineSprite.transform.localPosition = sourceOutlineSprite.transform.localPosition;
                    outlineSprite.original = owner.GetComponent<SpriteSM>();
                    outlineSprite.hide = true;
                }
                if (sourceSearchRing != null)
                {
                    searchRing = Object.Instantiate(sourceSearchRing, owner.transform);
                    searchRing.transform.localPosition = sourceSearchRing.transform.localPosition;
                    searchRing.gameObject.SetActive(false);
                }
                if (shoulderCannonSprite != null)
                {
                    List<SpriteSM> lazers = new List<SpriteSM>();
                    for (int i = 0; i < shoulderCannonSprite.childCount; i++)
                    {
                        SpriteSM lazer = shoulderCannonSprite.GetChild(i).GetComponent<SpriteSM>();
                        if (lazer != null && lazer.name == "Lazer")
                        {
                            lazers.Add(lazer);
                        }
                    }
                    laserSightLazers = lazers.ToArray();
                }
            }
            if ((predabro != null || sourceOutlineSprite != null) && stealthOutlineMaterial != null && outlineSprite != null && outlineSprite.clone != null)
            {
                replacedOutlineMaterial = GetOutlineMaterial(outlineSprite);
                outlineSprite.clone.SetMaterialAndRefresh(stealthOutlineMaterial);
            }
        }

        public override void UseSpecial()
        {
            if (owner.health <= 0 || owner.SpecialAmmo <= 0)
            {
                return;
            }
            if (owner.IsMine)
            {
                if (scanning)
                {
                    return;
                }
                if (normalMaterial == null)
                {
                    normalMaterial = owner.GetFieldValue<Material>("defaultMaterial");
                    normalGunMaterial = owner.GetFieldValue<Material>("gunMaterial");
                }
                owner.SpecialAmmo--;
                Map.ForgetPlayer(PlayerNum, true, false);
                PlayCloakingSound();
                if (stealthMaterial != null)
                {
                    hero.Sprite.SetMaterialAndRefresh(stealthMaterial);
                }
                if (stealthGunMaterial != null)
                {
                    owner.gunSprite.SetMaterialAndRefresh(stealthGunMaterial);
                }
                owner.gameObject.layer = LayerMask.NameToLayer("Displacement");
                owner.gunSprite.gameObject.layer = LayerMask.NameToLayer("Displacement");
                if (outlineSprite != null)
                {
                    outlineSprite.hide = false;
                }
                if (searchRing != null)
                {
                    searchRing.gameObject.SetActive(true);
                }
                hero.DeactivateGun();
                pulsesSent = 0;
                scanning = true;
                entitiesFiredAt.Clear();
                pulseTimer = 0f;
                state = Predabro.SpecialState.WaitForTarget;
                fireCoolDown = 0f;
                atLeastOneUnitTargetedBySpecial = false;
            }
        }

        private void StopUsingSpecial()
        {
            owner.frame = 0;
            hero.UsingSpecial = false;
            hero.ActivateGun();
            hero.ChangeFrame();
            if (normalMaterial != null)
            {
                hero.Sprite.SetMaterialAndRefresh(normalMaterial);
            }
            if (normalGunMaterial != null)
            {
                owner.gunSprite.SetMaterialAndRefresh(normalGunMaterial);
            }
            owner.gameObject.layer = LayerMask.NameToLayer("Units");
            owner.gunSprite.gameObject.layer = LayerMask.NameToLayer("Units");
            if (outlineSprite != null)
            {
                outlineSprite.hide = true;
            }
            if (searchRing != null)
            {
                searchRing.gameObject.SetActive(false);
            }
            scanning = false;
            hero.Sprite.meshRender.material.SetColor("_TintColor", Color.gray);
            owner.gunSprite.meshRender.material.SetColor("_TintColor", Color.gray);
            if (!atLeastOneUnitTargetedBySpecial)
            {
                owner.SpecialAmmo++;
            }
        }

        public override void Update()
        {
            if (pulsesSent >= 1 && scanning)
            {
                StopUsingSpecial();
            }
            BroforceObject closestTarget = null;
            if (scanning)
            {
                pulseTimer += Time.deltaTime * 0.9f;
                bool continuePulse = true;
                if (pulseTimer > maxPulseTime)
                {
                    continuePulse = false;
                }
                else if (pulseTimer > emptyPulseTime && targetedEntities.Count == 0)
                {
                    continuePulse = false;
                }
                if (!continuePulse)
                {
                    if (pulsesSent < 1)
                    {
                        PlayCloakingSound();
                    }
                    pulsesSent++;
                    pulseTimer = 0f;
                    entitiesFiredAt.Clear();
                    targetedEntities.Clear();
                }
                float pulseRange = scanRange * Mathf.Min(pulseTimer, 1f);
                if (searchRing != null)
                {
                    if (pulseTimer > 1f)
                    {
                        searchRing.transform.localScale = Vector3.zero;
                    }
                    else
                    {
                        searchRing.transform.localScale = Vector3.one * (pulseRange * 2f / searchRing.width);
                        searchRing.SetAlpha((1f - pulseTimer) * 4f);
                    }
                }

                targetedEntities = new List<BroforceObject>();
                List<Projectile> projectiles = Map.GetProjectilesInRange(PlayerNum, (int)pulseRange, X, Y);
                for (int i = 0; i < projectiles.Count; i++)
                {
                    if (projectiles[i] is Rocket && projectiles[i].playerNum < 0)
                    {
                        targetedEntities.Add(projectiles[i]);
                    }
                }
                List<Unit> units = Map.GetUnitsInRange((int)pulseRange, X, Y, false);
                for (int j = units.Count - 1; j >= 0; j--)
                {
                    if (!units[j].gameObject.activeInHierarchy || units[j] is RescueBro || units[j] is Villager || units[j] is MookCaptainCutscene)
                    {
                        units.RemoveAt(j);
                    }
                    else if (!units[j].IsEnemy)
                    {
                        units.RemoveAt(j);
                    }
                }
                for (int k = 0; k < units.Count; k++)
                {
                    targetedEntities.Add(units[k]);
                }
                List<TargetableObject> targetables = Map.GeTargetableObjectsInRange(PlayerNum, pulseRange, X, Y);
                for (int l = 0; l < targetables.Count; l++)
                {
                    targetedEntities.Add(targetables[l]);
                }
                List<Grenade> grenades = Map.GetGrenadesInRange(PlayerNum, pulseRange, X, Y);
                for (int m = 0; m < grenades.Count; m++)
                {
                    targetedEntities.Add(grenades[m]);
                }
                if (targetedEntities.Count > 0)
                {
                    atLeastOneUnitTargetedBySpecial = true;
                }

                Vector3 cannonPos = shoulderCannonSprite != null ? shoulderCannonSprite.position : owner.transform.position;
                float closestDist = 50000f;
                Camera mainCam = CameraController.MainCam;
                for (int n = targetedEntities.Count - 1; n >= 0; n--)
                {
                    bool remove = false;
                    BroforceObject entity = targetedEntities[n];
                    if (entity == null)
                    {
                        remove = true;
                    }
                    else
                    {
                        if (entitiesFiredAt.Contains(entity))
                        {
                            remove = true;
                        }
                        Vector3 entityPos = targetedEntities[n].transform.position;
                        if (targetedEntities[n] is Unit)
                        {
                            entityPos.y += 10f;
                        }
                        Vector3 viewport = mainCam.WorldToViewportPoint(entityPos);
                        if (viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
                        {
                            remove = true;
                        }
                        float dx = X - entity.X;
                        int side = (int)Mathf.Sign(dx);
                        if (side == (int)Direction && !hero.WallClimbing && !hero.WallDrag)
                        {
                            remove = true;
                        }
                        if (!remove && shoulderCannonSprite != null)
                        {
                            Vector3 entityWorldPos = entity.transform.position;
                            if (entity is Unit)
                            {
                                entityWorldPos += Vector3.up * 10f;
                            }
                            Vector3 toEntity = entityWorldPos - cannonPos;
                            float dist = toEntity.magnitude;
                            RaycastHit hit;
                            Physics.SphereCast(shoulderCannonSprite.position, 3f, toEntity.normalized, out hit, dist, Map.groundLayer);
                            float threshold = entity is TargetableObject ? 32f : 5f;
                            if (hit.collider != null && hit.distance < dist - threshold)
                            {
                                remove = true;
                            }
                            else if (closestDist > dist)
                            {
                                closestTarget = entity;
                                closestDist = dist;
                            }
                        }
                    }
                    if (remove)
                    {
                        targetedEntities.RemoveAt(n);
                    }
                }
                foreach (BroforceObject entity in targetedEntities)
                {
                    if (entity.predabroTarget == null)
                    {
                        if (targetPrefab != null)
                        {
                            PredabroTarget target = EffectsController.InstantiateEffect(targetPrefab) as PredabroTarget;
                            if (target != null)
                            {
                                target.Setup(entity, null);
                            }
                        }
                    }
                    entity.predabroTarget.RefillCoolDown();
                }
                glitchTimer += Time.deltaTime;
                if (glitchTimer > glitchFrameRate)
                {
                    glitchTimer = 0f - (Random.value * glitchFrameRate);
                    glitchFrame += Random.Range(1, 3);
                    glitchFrame %= 8;
                    float num = 0.25f + ((float)glitchFrame / 8f * 0.5f);
                    Color color = new Color(num, num, num, 1f);
                    hero.Sprite.meshRender.material.SetColor("_TintColor", color);
                    owner.gunSprite.meshRender.material.SetColor("_TintColor", color);
                }
            }
            fireCoolDown -= Time.deltaTime;
            switch (state)
            {
                case Predabro.SpecialState.AquireTarget:
                    if (closestTarget != null)
                    {
                        lockingOntoUnit = closestTarget;
                        targettingDistancePrev = targettingDistance;
                        prevAngle = cannonAimAngle;
                        lockOn = 0f;
                        state = Predabro.SpecialState.LockOn;
                        fireCoolDown = fireCoolDownDuration;
                    }
                    else
                    {
                        state = Predabro.SpecialState.ClearLockOn;
                    }
                    break;
                case Predabro.SpecialState.LockOn:
                    if (lockingOntoUnit && lockingOntoUnit.predabroTarget == null)
                    {
                        lockingOntoUnit = null;
                    }
                    if (lockingOntoUnit && shoulderCannonSprite != null)
                    {
                        Vector3 targetPos = lockingOntoUnit.predabroTarget.transform.position;
                        if (!entitiesFiredAt.Contains(lockingOntoUnit))
                        {
                            Vector3 toTarget = targetPos - (shoulderCannonSprite.position + (shoulderCannonSprite.right * 4f));
                            toTarget.z = 0f;
                            distanceTarget = toTarget.magnitude - 4f;
                            toTarget.Normalize();
                            angleOfTarget = Vector3.Angle(Vector3.up, toTarget) - 90f;
                            if (lockOn >= 1f)
                            {
                                Projectile spawned = null;
                                if (projectile.basePrefab != null)
                                {
                                    Vector3 origin = shoulderCannonSprite.position + (shoulderCannonSprite.right * 4f);
                                    Vector3 direction = lockingOntoUnit.predabroTarget.transform.position - origin;
                                    direction.Normalize();
                                    direction *= projectile.speed;
                                    SortOfFollow.Shake(0.15f);
                                    EffectsController.CreateMuzzleFlashRoundEffectBlue(origin.x, origin.y, -25f, direction.x * 0.15f, direction.y * 0.15f, owner.transform);
                                    for (int bulletIndex = 0; bulletIndex < projectile.count; bulletIndex++)
                                    {
                                        Vector2 velocity = projectile.GetSpawnVector(direction.x, direction.y, bulletIndex);
                                        spawned = ProjectileController.SpawnProjectileLocally(projectile.basePrefab, owner, origin.x, origin.y, velocity.x, velocity.y, PlayerNum,
                                            false, -8f);
                                    }
                                    Sound.GetInstance().PlaySoundEffectAt(lazerCannonSound, cannonSoundVolume, owner.transform.position, Random.Range(0.9f, 0.1f), true, false,
                                        false, 0f);
                                }
                                lastShoulderBullet = spawned;
                                entitiesFiredAt.Add(lockingOntoUnit);
                            }
                        }
                    }
                    if (fireCoolDown <= 0f || (lockOn >= 1f && (lastShoulderBullet == null || lockingOntoUnit == null)))
                    {
                        state = Predabro.SpecialState.ClearLockOn;
                    }
                    break;
                case Predabro.SpecialState.ClearLockOn:
                    distanceTarget = 0f;
                    lockOn = 0f;
                    targettingDistancePrev = targettingDistance;
                    prevAngle = cannonAimAngle;
                    state = scanning ? Predabro.SpecialState.WaitForTarget : Predabro.SpecialState.finish;
                    break;
                case Predabro.SpecialState.finish:
                    angleOfTarget = 0f;
                    distanceTarget = 0f;
                    break;
                case Predabro.SpecialState.WaitForTarget:
                    if (closestTarget != null)
                    {
                        if (targettingDistance <= 0.02f)
                        {
                            angleOfTarget = 0f;
                        }
                        state = Predabro.SpecialState.AquireTarget;
                    }
                    distanceTarget = 0f;
                    break;
            }
            lockOn += Time.deltaTime * lockOnSpeed;
            lockOn = Mathf.Clamp01(lockOn);
            targettingDistance = Mathf.Lerp(targettingDistancePrev, distanceTarget, lockOn);
            cannonAimAngle = Mathf.Lerp(prevAngle, angleOfTarget, lockOn);
            if (shoulderCannonSprite != null)
            {
                shoulderCannonSprite.eulerAngles = new Vector3(0f, 0f, -cannonAimAngle);
            }
            if (laserSightLazers != null)
            {
                foreach (SpriteSM laser in laserSightLazers)
                {
                    laser.width = targettingDistance;
                    laser.SetPixelDimensions((int)targettingDistance, (int)laser.pixelDimensions.y);
                    laser.RefreshVertices();
                }
            }
        }

        private void PlayCloakingSound()
        {
            if (cloakingSound != null)
            {
                Sound.GetInstance().PlaySoundEffectAt(cloakingSound, cloakingSoundVolume, owner.transform.position, Random.Range(0.8f, 1.2f), true, false, false, 0f);
            }
        }

        public override void HandleLateUpdate()
        {
            if (owner is Predabro)
            {
                return;
            }
            if (owner.actionState == ActionState.Dead && !selfDestructed)
            {
                if (!previousFireSample && fireSample && warningBeepCount > 1)
                {
                    SelfDestruct();
                }
                selfDestructTimer += Time.deltaTime;
                if (selfDestructTimer > selfDestructTimerInterval)
                {
                    warningBeepCount++;
                    Sound.GetInstance().PlaySoundEffectAt(selfDestructSound, 0.5f, owner.transform.position, 1f + pitchShift, true, false, false, 0f);
                    pitchShift += 0.1f;
                    selfDestructTimer = 0f;
                    selfDestructTimerInterval -= 0.2f;
                    selfDestructTimerInterval = Mathf.Max(selfDestructTimerInterval, 0.3f);
                    Map.AttractMooks(owner.X, owner.Y, 200f, 100f);
                    EffectsController.CreateRedWarningDiamondHuge(owner.X, owner.Y + 4f, owner.transform);
                    if (warningBeepCount < 2)
                    {
                        owner.SpecialAmmo = 3;
                    }
                    else if (warningBeepCount < 4)
                    {
                        owner.SpecialAmmo = 2;
                    }
                    else
                    {
                        owner.SpecialAmmo = 1;
                    }
                    if (hudSpecialCountDownMaterials != null)
                    {
                        foreach (SpriteSM spriteSM in owner.player.hud.grenadeIcons)
                        {
                            spriteSM.meshRender.material = hudSpecialCountDownMaterials.RandomElement<Material>();
                        }
                    }
                    if (warningBeepCount > 5)
                    {
                        notConsideredDead = false;
                    }
                    if (warningBeepCount > 6 && !selfDestructed)
                    {
                        SelfDestruct();
                    }
                }
            }
            else
            {
                warningBeepCount = 0;
            }
            previousFireSample = fireSample;
        }

        private void SelfDestruct()
        {
            if (!selfDestructed)
            {
                selfDestructed = true;
                int num = 100;
                MapController.DamageGround(owner, 25, DamageType.Explosion, (float)num, owner.X, owner.Y, null, false);
                Map.ExplodeUnits(owner, 25, DamageType.Explosion, (float)num * 1.5f, (float)num * 1.33f, owner.X, owner.Y, (float)num, 400f, owner.playerNum, false, true, true);
                owner.CallMethod("Gib", DamageType.Explosion, 0f, 0f);
                // A bro that can't gib survives the blast as a body, and the countdown that would end its alive hold no longer runs.
                notConsideredDead = false;
                EffectsController.CreateExplosionRangePop(owner.X, owner.Y, -1f, (float)(num * 2));
                EffectsController.CreateHugeExplosion(owner.X, owner.Y, (float)num * 0.25f, (float)num * 0.25f, 120f, 1f, 24f, 1f, 0.5f, 2, 140, 250f, (float)num * 1.5f, 0.3f,
                    0.2f);
            }
        }

        public override bool HandleIsAlive(ref bool result)
        {
            if (notConsideredDead && !(owner is Predabro))
            {
                result = true;
                return false;
            }
            return base.HandleIsAlive(ref result);
        }

        /// <summary>
        /// Clears the fire input of a dead bro that isn't Brodator once the input check has run, as the game does for a bro that no longer counts as alive, keeping its own record
        /// of fire for the detonation press.
        /// </summary>
        public override void HandleAfterCheckInput()
        {
            if (owner is Predabro)
            {
                return;
            }
            fireSample = owner.fire;
            if (owner.health <= 0)
            {
                // The game clears a dead bro's fire only once it stops counting as alive, which the special's alive hold delays.
                owner.fire = false;
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            StopUsingSpecial();
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            StopUsingSpecial();
            return base.HandleGib(damageType, xI, yI);
        }

        public override bool HandleIsInStealthMode(ref bool result)
        {
            if (scanning)
            {
                result = true;
                return false;
            }
            return base.HandleIsInStealthMode(ref result);
        }

        public override bool HandleAlertNearbyMooks()
        {
            return !scanning;
        }

        public override void HandleAfterRecallBro()
        {
            StopUsingSpecial();
        }

        public override void HandleAfterAttachToHeli()
        {
            if (searchRing != null)
            {
                searchRing.gameObject.SetActive(false);
            }
        }

        public override void Cleanup()
        {
            if (scanning && owner != null)
            {
                StopUsingSpecial();
            }
            if (!(owner is Predabro))
            {
                if (cannonBaseSprite != null)
                {
                    Object.Destroy(cannonBaseSprite.gameObject);
                }
                if (shoulderCannonSprite != null)
                {
                    Object.Destroy(shoulderCannonSprite.gameObject);
                }
                if (outlineSprite != null)
                {
                    Object.Destroy(outlineSprite.gameObject);
                }
                if (searchRing != null)
                {
                    Object.Destroy(searchRing.gameObject);
                }
            }
            else if (replacedOutlineMaterial != null && outlineSprite != null && outlineSprite.clone != null)
            {
                outlineSprite.clone.SetMaterialAndRefresh(replacedOutlineMaterial);
                replacedOutlineMaterial = null;
            }
        }
    }
}
