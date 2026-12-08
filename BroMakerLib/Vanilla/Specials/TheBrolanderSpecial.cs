using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using Newtonsoft.Json;
using UnityEngine;
using World.Generation.MapGenV4;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// The Brolander's Quickening lightning burst. `animationRow` sets the row of both stages, and `animationColumn` and `frameRate` drive only the wind-up stage.
    /// `animationFrameCount` only stops the wind-up's column from advancing past `animationColumn + animationFrameCount - 1`, and `triggerFrame`, `instantUse` and
    /// `deactivateGun` have no effect. The zaps play `specialAttackSounds`, as do the level-up burst and the leveled-up and near-full trail bursts on a bro that isn't The
    /// Brolander.
    /// </summary>
    [SpecialPreset("TheBrolander")]
    public class TheBrolanderSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.TheBrolander;

        /// <summary>Sprite column the looping stage of the animation starts at.</summary>
        public int loopColumn = 7;

        /// <summary>Animation frame at which the wind-up stage ends and the loop begins.</summary>
        public int loopStartFrame = 7;

        /// <summary>Number of frames in the looping stage, a value below 1 counting as 1.</summary>
        public int loopFrameCount = 3;

        /// <summary>Seconds per frame during the looping stage.</summary>
        public float loopFrameRate = 0.025f;

        public TheBrolanderSpecial()
        {
            animationRow = 11;
            animationColumn = 0;
            animationFrameCount = 9;
            frameRate = 0.045f;
        }

        public int zapRange = 100;

        /// <summary>
        /// Special ammo cap and the ammo level the leveled-up trail runs at, one short of which the near-full trail runs, with no effect when the owner is The Brolander.
        /// </summary>
        public int maxSpecialAmmo = 5;

        /// <summary>
        /// Kills, weighted as The Brolander's sword weighs them, that one point of special ammo stands for, both in earning ammo from kills and in the speed and jump boost on a
        /// bro that isn't The Brolander. When the owner is The Brolander, whose own value drives both, it is only the kills taken off its kill count for each point the Quickening
        /// spends.
        /// </summary>
        public int enemiesSlainPerPowerValue = 5;

        /// <summary>
        /// Seconds, less 0.1, the bro lies dead before coming back to life, counted again from each hit it takes while dead and never past five seconds after death, with only a
        /// value below The Brolander's own changing anything when the owner is The Brolander.
        /// </summary>
        public float immortalDeathDuration = 2.6f;

        /// <summary>Number of zaps that consume one point of special ammo, a value below 1 counting as 1.</summary>
        public int zapsPerSpecialAmmo = 15;

        /// <summary>Invulnerability granted on each zap of the Quickening.</summary>
        public float zapInvulnerabilityDuration = 0.45f;

        /// <summary>
        /// First animation frame on which the Quickening can zap, its zaps landing on the frames from this one on that are multiples of `zapFrameInterval`.
        /// </summary>
        public int zapStartFrame = 4;

        /// <summary>
        /// Animation frames between successive zaps of the Quickening, which land on the frames from `zapStartFrame` on that are multiples of it, counting from frame 0, a value
        /// below 1 counting as 1.
        /// </summary>
        public int zapFrameInterval = 3;

        /// <summary>Damage dealt by a single lightning bolt; when the owner is The Brolander, only the Quickening's bolts.</summary>
        public int zapDamage = 5;

        /// <summary>Playback volume of the zap sound.</summary>
        public float zapSoundVolume = 0.5f;

        /// <summary>Damage dealt by the area hit on every third zap.</summary>
        public int zapHitDamage = 2;

        /// <summary>Horizontal range of the area hit on every third zap.</summary>
        public float zapHitRangeX = 20f;

        /// <summary>Vertical range of the area hit on every third zap.</summary>
        public float zapHitRangeY = 16f;

        /// <summary>Invulnerability granted on each pulse of the level-up burst; no effect when the owner is The Brolander.</summary>
        public float levelUpInvulnerabilityDuration = 0.25f;

        /// <summary>Playback volume of the level-up burst sound; no effect when the owner is The Brolander.</summary>
        public float levelUpZapSoundVolume = 0.23f;

        /// <summary>Damage dealt by the area hit of the level-up burst and the leveled-up and near-full trails; no effect when the owner is The Brolander.</summary>
        public int levelUpHitDamage = 3;

        /// <summary>Horizontal range of the area hit of the level-up burst and the leveled-up and near-full trails; no effect when the owner is The Brolander.</summary>
        public float levelUpHitRangeX = 14f;

        /// <summary>Vertical range of the area hit of the level-up burst and the leveled-up and near-full trails; no effect when the owner is The Brolander.</summary>
        public float levelUpHitRangeY = 10f;

        /// <summary>
        /// Invulnerability granted when resurrecting from the immortal death; no effect when the owner is The Brolander unless `immortalDeathDuration` is below The Brolander's
        /// own.
        /// </summary>
        public float resurrectInvulnerabilityDuration = 0.5f;

        /// <summary>Seconds between trail after-images at full special ammo; no effect when the owner is The Brolander.</summary>
        public float leveledUpTrailInterval = 0.045f;

        /// <summary>
        /// Number of full-ammo trail after-images between accompanying bursts, a value below 1 counting as 1, with no effect when the owner is The Brolander.
        /// </summary>
        public int leveledUpTrailSoundInterval = 15;

        /// <summary>Seconds between trail after-images one point below full special ammo; no effect when the owner is The Brolander.</summary>
        public float nearLeveledUpTrailInterval = 0.1f;

        /// <summary>
        /// Number of near-full trail after-images between accompanying bursts, a value below 1 counting as 1, with no effect when the owner is The Brolander.
        /// </summary>
        public int nearLeveledUpTrailSoundInterval = 25;

        /// <summary>Playback volume of the burst accompanying the leveled-up and near-full trails; no effect when the owner is The Brolander.</summary>
        public float leveledUpTrailSoundVolume = 0.13f;

        /// <summary>Looping hum played while the Quickening is active and, on a bro that isn't The Brolander, while it waits to come back to life.</summary>
        public AudioClip quickeningSound;

        [JsonIgnore] private ElectricZap zapper;
        [JsonIgnore] private AudioSource prefabQuickeningAudio;
        [JsonIgnore] private SpriteSM prefabFaderSpritePrefab;
        [JsonIgnore] private AudioSource quickeningAudio;
        [JsonIgnore] private float zapAngle;
        [JsonIgnore] private int zapCount;
        [JsonIgnore] private bool releasedSpecial;
        [JsonIgnore] private Unit lastZappedUnit;
        [JsonIgnore] private float levelUpZapTime;
        [JsonIgnore] private float levelUpZapCounter;
        [JsonIgnore] private float immortalDeathCounter;
        [JsonIgnore] private float leveledUpCounter;
        [JsonIgnore] private int leveledUpTrailCount;
        [JsonIgnore] private int levelUpZapCount;
        [JsonIgnore] private List<Unit> alreadyHit = new List<Unit>();
        [JsonIgnore] private float originalSpeed;
        [JsonIgnore] private bool ranFirstTickSetup;
        [JsonIgnore] private int speedScaledAmmo;
        [JsonIgnore] private float originalJumpForce;
        [JsonIgnore] private bool ownerIsBrolander;
        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private bool blockedWallClimb;
        [JsonIgnore] private bool originalCanWallClimb;
        [JsonIgnore] internal int enemiesSlain;
        [JsonIgnore] private bool dealingBurstHits;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();

            TheBrolander sourceBro = HeroController.GetHeroPrefab(SourceBroType) as TheBrolander;
            if (sourceBro == null)
            {
                return;
            }

            if (zapRange == 100)
            {
                zapRange = sourceBro.zapRange;
            }
            if (maxSpecialAmmo == 5)
            {
                maxSpecialAmmo = sourceBro.maxSpecialAmmo;
            }
            if (enemiesSlainPerPowerValue == 5)
            {
                enemiesSlainPerPowerValue = sourceBro.enemiesSlainPerPowerValue;
            }

            if (zapper == null)
            {
                zapper = sourceBro.zapper;
            }
            if (sourceBro.quickeningAudio != null)
            {
                prefabQuickeningAudio = sourceBro.quickeningAudio;
                if (quickeningSound == null)
                {
                    quickeningSound = sourceBro.quickeningAudio.clip;
                }
            }
            if (prefabFaderSpritePrefab == null)
            {
                prefabFaderSpritePrefab = sourceBro.faderSpritePrefab;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            ownerIsBrolander = owner is TheBrolander;
            // A native Brolander's own audio source fades whenever its own special isn't running, so the ability uses a source of its own.
            if (prefabQuickeningAudio != null)
            {
                quickeningAudio = owner.gameObject.AddComponent<AudioSource>();
                quickeningAudio.outputAudioMixerGroup = prefabQuickeningAudio.outputAudioMixerGroup;
                quickeningAudio.mute = prefabQuickeningAudio.mute;
                quickeningAudio.bypassEffects = prefabQuickeningAudio.bypassEffects;
                quickeningAudio.bypassListenerEffects = prefabQuickeningAudio.bypassListenerEffects;
                quickeningAudio.bypassReverbZones = prefabQuickeningAudio.bypassReverbZones;
                quickeningAudio.playOnAwake = prefabQuickeningAudio.playOnAwake;
                quickeningAudio.loop = prefabQuickeningAudio.loop;
                quickeningAudio.priority = prefabQuickeningAudio.priority;
                quickeningAudio.volume = prefabQuickeningAudio.volume;
                quickeningAudio.pitch = prefabQuickeningAudio.pitch;
                quickeningAudio.panStereo = prefabQuickeningAudio.panStereo;
                quickeningAudio.spatialBlend = prefabQuickeningAudio.spatialBlend;
                quickeningAudio.reverbZoneMix = prefabQuickeningAudio.reverbZoneMix;
                quickeningAudio.dopplerLevel = prefabQuickeningAudio.dopplerLevel;
                quickeningAudio.spread = prefabQuickeningAudio.spread;
                quickeningAudio.rolloffMode = prefabQuickeningAudio.rolloffMode;
                quickeningAudio.minDistance = prefabQuickeningAudio.minDistance;
                quickeningAudio.maxDistance = prefabQuickeningAudio.maxDistance;
                quickeningAudio.ignoreListenerVolume = prefabQuickeningAudio.ignoreListenerVolume;
                quickeningAudio.ignoreListenerPause = prefabQuickeningAudio.ignoreListenerPause;
                quickeningAudio.velocityUpdateMode = prefabQuickeningAudio.velocityUpdateMode;
                quickeningAudio.clip = quickeningSound;
            }

            levelUpZapTime = 0.6f;

            if (owner.faderSpritePrefab == null)
            {
                owner.faderSpritePrefab = prefabFaderSpritePrefab;
                assignedFaderSpritePrefab = true;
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
                owner.frame = 0;
                hero.UsingSpecial = true;
                hero.ChangeFrame();
                releasedSpecial = false;
                zapCount = 0;
                return;
            }
            HeroController.FlashSpecialAmmo(PlayerNum);
            hero.ActivateGun();
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            if (owner.frame < loopStartFrame)
            {
                hero.FrameRate = frameRate;
                int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(num * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            }
            else
            {
                hero.FrameRate = loopFrameRate;
                int num2 = loopColumn + ((owner.frame - loopStartFrame) % Mathf.Max(1, loopFrameCount));
                hero.Sprite.SetLowerLeftPixel(num2 * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            }
            if (owner.frame >= zapStartFrame && owner.frame % Mathf.Max(1, zapFrameInterval) == 0 && owner.SpecialAmmo > 0 && !IsRepeatedStep)
            {
                hero.SetInvulnerable(zapInvulnerabilityDuration, false, false);
                float zapDirectionAngle = -zapAngle + (zapAngle * 2f * Random.value);
                Vector3 start = new Vector3(X, Y + 9f, 5f);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 direction = Math.Point3OnCircle(zapDirectionAngle + 1.5707964f, 1f);
                    LayerMask groundLayer = hero.GroundLayer;
                    Unit nearestEnemyUnit = Map.GetNearestEnemyUnit(PlayerNum, zapRange + 16, zapRange / 2, X - (Mathf.Sign(direction.x) * 10f), Y + ((float)zapRange * 0.35f),
                        true, (int)Mathf.Sign(direction.x), lastZappedUnit);
                    Vector3 toEnemy = !(nearestEnemyUnit != null) ? Vector3.up : nearestEnemyUnit.transform.position - start;
                    float magnitude = toEnemy.magnitude;
                    Map.DeflectProjectiles(owner, PlayerNum, 48f, X, Y + 24f, 0f, false);
                    RaycastHit raycastHit;
                    if (nearestEnemyUnit != null && nearestEnemyUnit.Y > Y - 16f && Physics.Raycast(start, toEnemy, out raycastHit, magnitude - 8f, groundLayer))
                    {
                        lastZappedUnit = null;
                        zapper.Create(start, raycastHit.point, new DamageObject(zapDamage, DamageType.Plasma, 0f, 0f, X, Y, owner), null, raycastHit.collider.gameObject, -1, -1,
                            0);
                    }
                    else if (nearestEnemyUnit != null && nearestEnemyUnit.Y > Y - 16f && nearestEnemyUnit != lastZappedUnit && magnitude < (float)(zapRange + 16))
                    {
                        lastZappedUnit = nearestEnemyUnit;
                        zapper.Create(start, lastZappedUnit.transform.position + (Vector3.up * 9f), new DamageObject(zapDamage, DamageType.Plasma, 0f, 0f, X, Y, owner),
                            lastZappedUnit, null, -1, -1, 0);
                    }
                    else if (Physics.Raycast(start, direction, out raycastHit, (float)zapRange, groundLayer))
                    {
                        lastZappedUnit = null;
                        zapper.Create(start, raycastHit.point, new DamageObject(zapDamage, DamageType.Plasma, 0f, 0f, X, Y, owner), null, raycastHit.collider.gameObject, -1, -1,
                            0);
                    }
                    else
                    {
                        lastZappedUnit = null;
                        zapper.Create(start, start + (direction * (float)zapRange * 0.8f), new DamageObject(zapDamage, DamageType.Plasma, 0f, 0f, X, Y, owner), null, null, -1, -1,
                            0);
                    }
                    lastZappedUnit = nearestEnemyUnit;
                    zapDirectionAngle = -zapDirectionAngle;
                }
                zapAngle += 0.14f;
                if (zapAngle > 1.5707964f)
                {
                    zapAngle = 1.5707964f;
                }
                zapCount++;
                if (zapCount % 4 == 0)
                {
                    owner.X += owner.transform.localScale.x * 3f;
                    hero.CreateElectricShockPuff(2f);
                    owner.X -= owner.transform.localScale.x * 3f;
                }
                Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, zapSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                SortOfFollow.Shake(0.2f);
                FullScreenFlashEffect.FlashLightning(0.3f);
                if (zapCount % 3 == 1)
                {
                    Map.HitUnits(owner, PlayerNum, zapHitDamage, 1, DamageType.Plasma, zapHitRangeX, zapHitRangeY, X, Y + 4f, 0f, 0f, true, false, true, alreadyHit, false, false);
                    alreadyHit.Clear();
                }
                if (zapCount % Mathf.Max(1, zapsPerSpecialAmmo) == 0)
                {
                    if (owner.SpecialAmmo > 0)
                    {
                        owner.SpecialAmmo--;
                        TheBrolander brolander = owner as TheBrolander;
                        if (brolander != null)
                        {
                            brolander.SetFieldValue("enemiesSlain", brolander.GetFieldValue<int>("enemiesSlain") - enemiesSlainPerPowerValue);
                        }
                        enemiesSlain -= enemiesSlainPerPowerValue;
                        CalculateImmortalValues();
                    }
                    if (releasedSpecial)
                    {
                        hero.UsingSpecial = false;
                    }
                }
                if (owner.SpecialAmmo <= 0)
                {
                    hero.UsingSpecial = false;
                }
            }
        }

        public override void UseSpecial()
        {
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (owner.health <= 0 && CanResurrect())
            {
                immortalDeathCounter = 0f;
            }
            if (hero.UsingSpecial)
            {
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleReleaseSpecial()
        {
            releasedSpecial = true;
            return base.HandleReleaseSpecial();
        }

        public override bool HandleRunGun()
        {
            // The Brolander's own gun code skips itself on the bro's own special flag, not on an attached special's state.
            return !hero.UsingSpecial || !ownerIsBrolander;
        }

        private void CalculateImmortalValues()
        {
            speedScaledAmmo = hero.SpecialAmmoField;
            int num = speedScaledAmmo * enemiesSlainPerPowerValue;
            float speedScale = 0.85f + Mathf.Clamp((0.035f * Mathf.Sqrt((float)num)) + (0.012f * (float)num), 0f, 0.66f);
            if (ownerIsBrolander)
            {
                owner.CallMethod("CalculateImmortalValues");
                return;
            }
            ChangeOwnerSpeed(speedScale);
            if (!ProcGenGameMode.UseProcGenRules)
            {
                owner._jumpForce = originalJumpForce * (0.95f + Mathf.Clamp((0.025f * Mathf.Sqrt((float)num)) + (0.002f * (float)num), 0f, 0.5f));
            }
            else
            {
                owner._jumpForce = originalJumpForce * (1f + Mathf.Clamp((0.02f * Mathf.Sqrt((float)num)) + (0.002f * (float)num), 0f, 0.5f));
            }
        }

        private bool CanResurrect()
        {
            return hero.SpecialAmmoField >= 2;
        }

        public override bool HandleUpdate()
        {
            // Vanilla captures originalSpeed and scales in Start, but abilities initialize during Awake, so the first scaling pass waits for the first tick after Start.
            if (!ranFirstTickSetup)
            {
                if (ownerIsBrolander)
                {
                    originalSpeed = owner.GetFieldValue<float>("originalSpeed");
                }
                originalJumpForce = owner._jumpForce;
                ranFirstTickSetup = true;
                if (!ownerIsBrolander && hero.SpecialAmmoField > AmmoCap)
                {
                    hero.SpecialAmmoField = AmmoCap;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                }
                enemiesSlain = hero.SpecialAmmoField * enemiesSlainPerPowerValue;
                CalculateImmortalValues();
            }
            else if (!ownerIsBrolander && hero.SpecialAmmoField != speedScaledAmmo)
            {
                CalculateImmortalValues();
            }
            return true;
        }

        public override bool HandleResetSpecialAmmo()
        {
            if (ownerIsBrolander)
            {
                return base.HandleResetSpecialAmmo();
            }
            if (hero.SpecialAmmoField < maxSpecialAmmo)
            {
                hero.SpecialAmmoField++;
                enemiesSlain += enemiesSlainPerPowerValue;
                levelUpZapTime = 1f;
            }
            CalculateImmortalValues();
            HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
            return false;
        }

        public override bool HandleIsAmmoFull(ref bool result)
        {
            if (ownerIsBrolander)
            {
                return base.HandleIsAmmoFull(ref result);
            }
            result = owner.SpecialAmmo >= AmmoCap;
            return false;
        }

        private int AmmoCap => ProcGenGameMode.UseProcGenRules ? 6 : maxSpecialAmmo;

        public override void Update()
        {
            bool alive = owner.health > 0;
            bool usingSpecial = alive && hero.UsingSpecial;
            bool canResurrect = !alive && CanResurrect();
            if ((usingSpecial || (canResurrect && !ownerIsBrolander)) && quickeningAudio != null)
            {
                if (!quickeningAudio.isPlaying)
                {
                    quickeningAudio.volume = 0f;
                    quickeningAudio.Play();
                }
                else
                {
                    quickeningAudio.volume += hero.DeltaTime * 2f;
                    if (quickeningAudio.volume > 0.5f)
                    {
                        quickeningAudio.volume = 0.5f;
                    }
                }
            }
            if (alive)
            {
                if (!usingSpecial && quickeningAudio != null && quickeningAudio.isPlaying)
                {
                    quickeningAudio.volume -= hero.DeltaTime * 2f;
                    if (quickeningAudio.volume <= 0f)
                    {
                        quickeningAudio.Stop();
                    }
                }
            }
            else if (canResurrect)
            {
                immortalDeathCounter += hero.DeltaTime;
                levelUpZapTime = 1f;
                if (immortalDeathCounter > immortalDeathDuration - 0.1f || Time.time - hero.DeathTime > 5f)
                {
                    owner.health = 1;
                    owner.yI = 260f;
                    owner.actionState = ActionState.Jumping;
                    hero.SetInvulnerable(resurrectInvulnerabilityDuration, true, false);
                    hero.CreateElectricShockPuff(2f);
                    owner.SetFieldValue("deadTimeCounter", 0f);
                    hero.SpecialAmmoField = 0;
                    TheBrolander brolander = owner as TheBrolander;
                    if (brolander != null)
                    {
                        brolander.SetFieldValue("enemiesSlain", 0);
                    }
                    enemiesSlain = 0;
                    CalculateImmortalValues();
                    hero.CurrentDeathType = DeathType.Unassigned;
                }
            }
            else if (quickeningAudio != null && quickeningAudio.isPlaying)
            {
                quickeningAudio.Stop();
            }
            // A native Brolander's own Update runs the level-up zaps and the leveled-up trails.
            if (ownerIsBrolander)
            {
                return;
            }
            dealingBurstHits = true;
            if (levelUpZapTime > 0f)
            {
                levelUpZapTime -= hero.DeltaTime;
                levelUpZapCounter += (hero.DeltaTime * 0.5f) + (owner.health <= 0 ? 0f : hero.DeltaTime * 0.5f);
                if (levelUpZapCounter > 0.2f)
                {
                    if (!owner.invulnerable && owner.health > 0)
                    {
                        hero.SetInvulnerable(levelUpInvulnerabilityDuration, true, false);
                    }
                    if (owner.health <= 0 && immortalDeathCounter > 0.5f)
                    {
                        float num = -1.2566371f + (2.5132742f * Random.value);
                        Vector3 vector = Math.Point3OnCircle(num + 1.5707964f, 1f);
                        Vector3 vector2 = new Vector3(X, Y + 9f, 5f);
                        zapper.Create(vector2 + (vector * 100f), vector2, new DamageObject(zapDamage, DamageType.Plasma, 0f, 0f, X, Y, owner), null, null, -1, -1, 0);
                    }
                    levelUpZapCounter -= 0.2f;
                    Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, levelUpZapSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false,
                        0f);
                    hero.CreateElectricShockPuff(3f);
                    levelUpZapCount++;
                    if (levelUpZapCount % 2 == 0)
                    {
                        Map.HitUnits(owner, PlayerNum, levelUpHitDamage, 1, DamageType.Plasma, levelUpHitRangeX, levelUpHitRangeY, X, Y + 4f, 0f, 0f, true, false, true, alreadyHit,
                            false, false);
                        alreadyHit.Clear();
                    }
                }
            }
            if (owner.health > 0 && hero.SpecialAmmoField >= maxSpecialAmmo)
            {
                leveledUpCounter += hero.DeltaTime;
                if (leveledUpCounter > leveledUpTrailInterval)
                {
                    leveledUpCounter -= leveledUpTrailInterval;
                    hero.CreateFaderTrailInstance();
                    leveledUpTrailCount++;
                    if (leveledUpTrailCount % Mathf.Max(1, leveledUpTrailSoundInterval) == 0)
                    {
                        Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, leveledUpTrailSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false,
                            false, 0f);
                        hero.CreateElectricShockPuff(3f);
                        Map.HitUnits(owner, PlayerNum, levelUpHitDamage, 1, DamageType.Plasma, levelUpHitRangeX, levelUpHitRangeY, X, Y + 4f, 0f, 0f, true, false, true, alreadyHit,
                            false, false);
                        alreadyHit.Clear();
                    }
                }
            }
            else if (owner.health > 0 && hero.SpecialAmmoField >= maxSpecialAmmo - 1)
            {
                leveledUpCounter += hero.DeltaTime;
                if (leveledUpCounter > nearLeveledUpTrailInterval)
                {
                    leveledUpCounter -= nearLeveledUpTrailInterval;
                    hero.CreateFaderTrailInstance();
                    leveledUpTrailCount++;
                    if (leveledUpTrailCount % Mathf.Max(1, nearLeveledUpTrailSoundInterval) == 0)
                    {
                        Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, leveledUpTrailSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false,
                            false, 0f);
                        hero.CreateElectricShockPuff(3f);
                        Map.HitUnits(owner, PlayerNum, levelUpHitDamage, 1, DamageType.Plasma, levelUpHitRangeX, levelUpHitRangeY, X, Y + 4f, 0f, 0f, true, false, true, alreadyHit,
                            false, false);
                        alreadyHit.Clear();
                    }
                }
            }
            dealingBurstHits = false;
        }

        /// <summary>Charges special ammo from the kills credited to a bro that isn't The Brolander, weighted as The Brolander's sword weighs them.</summary>
        public override void HandleAfterReceiveHeroKillReport(KillData killData)
        {
            if (ownerIsBrolander || !ranFirstTickSetup || dealingBurstHits)
            {
                return;
            }
            int weight = KillReportWeight(killData, owner, hero);
            if (weight == 0)
            {
                return;
            }
            enemiesSlain += weight;
            int num = enemiesSlain / Mathf.Max(1, enemiesSlainPerPowerValue);
            if (num > owner.SpecialAmmo)
            {
                levelUpZapTime = 1f;
                levelUpZapCounter = 0f;
                hero.CreateElectricShockPuff(3f);
                owner.SpecialAmmo = num;
            }
            if (owner.SpecialAmmo > maxSpecialAmmo)
            {
                owner.SpecialAmmo = maxSpecialAmmo;
            }
            CalculateImmortalValues();
        }

        /// <summary>
        /// Weight The Brolander's sword gives the unit killed in `killData`, or 0 when that unit is a hero or `owner` is dead, using a special or in a melee.
        /// </summary>
        internal static int KillReportWeight(KillData killData, BroBase owner, IAbilityOwner hero)
        {
            Unit unit = killData.killedUnit;
            if (owner.health <= 0 || hero.UsingSpecial || hero.DoingMelee || unit.IsHero)
            {
                return 0;
            }
            int weight = 0;
            if (unit is Alien)
            {
                weight += 2;
            }
            if (unit.maxHealth >= 10)
            {
                weight += 3;
            }
            else if (unit.playerNum >= 0)
            {
                weight += 20;
            }
            else
            {
                weight += 1;
            }
            return weight;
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

        private void RestoreWallClimb()
        {
            if (blockedWallClimb)
            {
                owner.canWallClimb = originalCanWallClimb;
                blockedWallClimb = false;
            }
        }

        public override bool HandleIsOverLadder()
        {
            if (hero.UsingSpecial)
            {
                return false;
            }
            return base.HandleIsOverLadder();
        }

        public override bool HandleCheckForTraps()
        {
            if (hero.UsingSpecial)
            {
                return false;
            }
            return base.HandleCheckForTraps();
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (quickeningAudio != null)
            {
                quickeningAudio.Stop();
            }
            hero.UsingSpecial = false;
            RestoreWallClimb();
            if (CanResurrect())
            {
                immortalDeathCounter = 0f;
                levelUpZapTime = immortalDeathDuration + 0.5f;
                levelUpZapCounter = 0f;
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            Map.ForgetPlayer(PlayerNum, false, true);
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            if (hero.CurrentDeathType == DeathType.Unassigned || Time.time - hero.DeathTime < 0.33f)
            {
                hero.SetDeathType(damageType, -100);
                hero.NotifyDeathType();
            }
            return base.HandleGib(damageType, xI, yI);
        }

        public override bool HandleIsAlive(ref bool result)
        {
            if (CanResurrect())
            {
                result = true;
                return false;
            }
            return base.HandleIsAlive(ref result);
        }

        /// <summary>
        /// Clears the fire input of a dead bro that isn't The Brolander once the input check has run, as the game does for a bro that no longer counts as alive.
        /// </summary>
        public override void HandleAfterCheckInput()
        {
            if (owner.health <= 0 && !ownerIsBrolander)
            {
                // The game clears a dead bro's fire only once it stops counting as alive, which the special's alive hold delays.
                owner.fire = false;
            }
        }

        public override bool HandleCanReduceLives(ref bool result)
        {
            if (CanResurrect())
            {
                result = false;
                return false;
            }
            return base.HandleCanReduceLives(ref result);
        }

        public override bool HandleCheckNotifyDeathType()
        {
            if (Time.time - hero.DeathTime > immortalDeathDuration || !CanResurrect())
            {
                hero.NotifyDeathType();
            }
            return false;
        }

        public override bool HandleIsInStealthMode(ref bool result)
        {
            if (owner.health <= 0 && CanResurrect())
            {
                result = true;
                return false;
            }
            return base.HandleIsInStealthMode(ref result);
        }

        public override void Cleanup()
        {
            if (owner == null)
            {
                return;
            }

            if (assignedFaderSpritePrefab)
            {
                owner.faderSpritePrefab = null;
                assignedFaderSpritePrefab = false;
            }
            if (ranFirstTickSetup)
            {
                if (ownerIsBrolander)
                {
                    owner.speed = originalSpeed;
                }
                else
                {
                    owner._jumpForce = originalJumpForce;
                }
                ranFirstTickSetup = false;
            }
            if (quickeningAudio != null)
            {
                Object.Destroy(quickeningAudio);
                quickeningAudio = null;
            }
            RestoreWallClimb();
        }
    }
}
