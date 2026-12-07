using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Broniversal Soldier's serum-frenzy cheat-death special. A press in the grace period after the bro dies uses it at once, so `animationRow`, `animationColumn`,
    /// `animationFrameCount`, `frameRate`, `triggerFrame`, `instantUse`, `blockMovement` and `deactivateGun` apply only to presses while it is alive.
    /// </summary>
    [SpecialPreset("BroniversalSoldier")]
    public class BroniversalSoldierSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroniversalSoldier;

        public BroniversalSoldierSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (special4Sounds == null)
            {
                special4Sounds = sourceBro.soundHolder.special4Sounds.CloneArray();
            }

            BroniversalSoldier soldier = sourceBro as BroniversalSoldier;
            if (soldier == null)
            {
                return;
            }
            reviveBlastPrefab = soldier.reviveBlastPrefab;
            serumParticlesPrefab = soldier.serumParticles;
            if (reviveClips == null)
            {
                reviveClips = soldier.reviveClips.CloneArray();
            }
        }

        public float serumDuration = 6.5f;
        public float deathGracePeriod = 0.66f;

        /// <summary>Radius within which serum frenzy brings one dead unit that isn't a bro, enemies included, back on the bro's side each pulse.</summary>
        public float reviveRadius = 15f;

        /// <summary>Time in seconds between each revive pulse during serum frenzy.</summary>
        public float reviveInterval = 0.1f;

        /// <summary>Volume of the revive sound, played only on a pulse that revives a unit.</summary>
        public float reviveSoundVolume = 0.6f;

        /// <summary>Total damage taken after death that, once exceeded, ends the serum frenzy early.</summary>
        public int overkillThreshold = 35;

        /// <summary>
        /// Multiplier applied while serum frenzy is active to the time between the bro's shots, through its `fireRate` and the fire delay its shot sets. It has no effect when the
        /// owner is Broniversal Soldier, and on a bro whose own fire loop ignores `fireRate` it scales only the fire delay its shot sets. Apart from it, every landing and chimney
        /// flip during serum frenzy clears the fire delay on any owner, so a bro fires again on a hop even at 1.
        /// </summary>
        public float frenzyFireDelayMultiplier = 0.33f;

        /// <summary>Multiplier applied to a Van Damme kick's force while serum frenzy is active. It has no effect when the owner is Broniversal Soldier.</summary>
        public float frenzyKickForceMultiplier = 1.8f;

        public AudioClip[] special4Sounds;

        // BroniversalSoldier and ChevBrolios hide this field with `new`, so a by-name lookup on the instance misses BroBase's.
        private static readonly AccessTools.FieldRef<BroBase, float> broBaseCannotGibTimeRef = AccessTools.FieldRefAccess<BroBase, float>("cannotGibTime");

        private static readonly AccessTools.FieldRef<BroniversalSoldier, float> soldierSerumTimeRef = AccessTools.FieldRefAccess<BroniversalSoldier, float>("serumTime");
        private static readonly AccessTools.FieldRef<BroniversalSoldier, bool> soldierFullyDeadRef = AccessTools.FieldRefAccess<BroniversalSoldier, bool>("fullyDead");
        private static readonly AccessTools.FieldRef<BroniversalSoldier, int> soldierOverkillDamageRef = AccessTools.FieldRefAccess<BroniversalSoldier, int>("overkillDamage");
        private static readonly AccessTools.FieldRef<BroniversalSoldier, bool> soldierSerumFrenzyRef = AccessTools.FieldRefAccess<BroniversalSoldier, bool>("serumFrenzy");

        [JsonIgnore] private bool serumFrenzy;

        /// <summary>Whether the serum frenzy is active.</summary>
        public bool SerumFrenzy => serumFrenzy;

        [JsonIgnore] private float serumTime;
        [JsonIgnore] private float serumCounter;
        [JsonIgnore] private float cannotGibTime;
        [JsonIgnore] private bool disabledGib;
        [JsonIgnore] private bool originalCanGib;
        [JsonIgnore] private int overkillDamage;
        [JsonIgnore] private bool fullyDead;
        [JsonIgnore] private Material armedGunMaterial;
        [JsonIgnore] private ReviveBlast reviveBlastPrefab;
        [JsonIgnore] private BroniversalSoldier ownerAsSoldier;
        [JsonIgnore] private float ownerDeathGracePeriod;
        [JsonIgnore] private float unscaledFireRate;
        [JsonIgnore] private float scaledFireRate;

        [JsonIgnore]
#pragma warning disable 618
        private ParticleEmitter serumParticles;

        [JsonIgnore] private ParticleEmitter serumParticlesPrefab;
#pragma warning restore 618
        public AudioClip[] reviveClips;
        [JsonIgnore] private List<bool> firingInputs = new List<bool>(60);

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerAsSoldier = owner as BroniversalSoldier;

            if (ownerAsSoldier != null)
            {
                serumParticles = ownerAsSoldier.serumParticles;
                // The game's own `IsAlive` and `CheckNotifyDeathType` read its own grace period.
                ownerDeathGracePeriod = ownerAsSoldier.GetFieldValue<float>("deathGracePeriod");
                ownerAsSoldier.SetFieldValue("deathGracePeriod", deathGracePeriod);
            }
            else
            {
                if (serumParticlesPrefab != null)
                {
                    serumParticles = Object.Instantiate(serumParticlesPrefab, owner.transform);
                    serumParticles.transform.localPosition = serumParticlesPrefab.transform.localPosition;
                }
            }
            if (serumParticles != null)
            {
                serumParticles.emit = false;
            }
        }

        private void SetSerumFrenzy(bool value)
        {
            if (ownerAsSoldier == null && value != serumFrenzy)
            {
                if (value)
                {
                    unscaledFireRate = owner.fireRate;
                    owner.fireRate *= frenzyFireDelayMultiplier;
                    scaledFireRate = owner.fireRate;
                }
                // A `fireRate` written by anything else during the frenzy stays.
                else if (owner.fireRate == scaledFireRate)
                {
                    owner.fireRate = unscaledFireRate;
                }
            }
            serumFrenzy = value;
            if (ownerAsSoldier != null)
            {
                soldierSerumFrenzyRef(ownerAsSoldier) = value;
            }
        }

        // The game's own `Update` runs its serum timer and revive pulses off these fields, and its revive and full death past its grace period unless `fullyDead`.
        private void HoldOwnerSerumHandlingOff()
        {
            if (ownerAsSoldier != null)
            {
                soldierSerumTimeRef(ownerAsSoldier) = 0f;
                soldierFullyDeadRef(ownerAsSoldier) = owner.health <= 0 && Time.time - hero.DeathTime >= deathGracePeriod;
            }
        }

        private void CaptureArmedGunMaterial()
        {
            if (armedGunMaterial == null)
            {
                armedGunMaterial = owner.GetFieldValue<Material>("gunMaterial");
            }
        }

        public override void PressSpecial()
        {
            if (owner.health <= 0)
            {
                if (Time.time - hero.DeathTime < deathGracePeriod - 0.0333f && owner.SpecialAmmo > 0)
                {
                    UseSpecial();
                    if (owner.hasBeenCoverInAcid)
                    {
                        owner.RemoveAcid();
                    }
                }
            }
            else
            {
                base.PressSpecial();
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                Sound.GetInstance().PlaySoundEffectAt(special4Sounds, 0.33f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                owner.SpecialAmmo--;
                if (owner.IsMine && reviveBlastPrefab != null)
                {
                    ReviveBlast reviveBlast = Networking.Networking.Instantiate<ReviveBlast>(reviveBlastPrefab,
                        new Vector3(owner.transform.position.x, owner.transform.position.y + 8f, -9f), Quaternion.identity, false);
                    reviveBlast.Setup(PlayerNum, owner);
                }
                cannotGibTime = serumDuration;
                if (!disabledGib)
                {
                    // A delayed revive's `false` is the game's own, and the game writes `true` when that hold ends.
                    originalCanGib = owner.canGib || broBaseCannotGibTimeRef(owner) > 0f;
                    disabledGib = true;
                }
                owner.canGib = false;
                SaveOwnerSpeed();
                CaptureArmedGunMaterial();
                SetSerumFrenzy(true);
                if (serumParticles != null)
                {
                    serumParticles.emit = true;
                }
                serumTime = serumDuration;
                HeroController.OneBroUseSteroids(PlayerNum);
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (ownerAsSoldier != null)
            {
                // The game's own `Damage` ends its frenzy past a fixed 35 on its own counter.
                soldierOverkillDamageRef(ownerAsSoldier) = int.MinValue / 2;
            }
            if (owner.health <= 0 && damageType != DamageType.SelfEsteem)
            {
                overkillDamage += damage;
                if (overkillDamage > overkillThreshold)
                {
                    SetSerumFrenzy(false);
                    if (serumParticles != null)
                    {
                        serumParticles.emit = false;
                    }
                    owner.health = -9;
                }
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleCanReduceLives(ref bool result)
        {
            if (serumFrenzy)
            {
                result = false;
                return false;
            }
            return base.HandleCanReduceLives(ref result);
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            if (serumFrenzy)
            {
                hero.DeathTime = Time.time;
                // The game's own `Death` has already done this under the same frenzy flag.
                if (ownerAsSoldier == null)
                {
                    Map.ForgetPlayer(PlayerNum, false, true);
                }
                if (serumTime < 1f)
                {
                    serumTime = 1f;
                }
                hero.HasReportedKill = false;
            }
            HoldOwnerSerumHandlingOff();
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            if (hero.CurrentDeathType == DeathType.Unassigned || Time.time - hero.DeathTime < 0.33f)
            {
                hero.SetDeathType(damageType, -100);
                hero.NotifyDeathType();
            }
            if (serumFrenzy && damageType != DamageType.OutOfBounds)
            {
                return false;
            }
            return base.HandleGib(damageType, xI, yI);
        }

        public override void HandleAfterUseFire()
        {
            // A delay the shot copied from the frenzy-scaled `fireRate` is already scaled.
            if (serumFrenzy && ownerAsSoldier == null && owner.fireDelay != owner.fireRate)
            {
                owner.fireDelay *= frenzyFireDelayMultiplier;
            }
        }

        public override void HandleAfterLand()
        {
            if (serumFrenzy)
            {
                owner.fireDelay = 0f;
            }
        }

        public override bool HandleChangeFrame()
        {
            if (serumFrenzy && hero.ChimneyFlipFrames > 0)
            {
                owner.fireDelay = 0f;
            }
            return base.HandleChangeFrame();
        }

        public override bool HandleUpdate()
        {
            HoldOwnerSerumHandlingOff();
            return base.HandleUpdate();
        }

        public override void Update()
        {
            if (owner.health >= 0 && serumTime > 0f)
            {
                serumTime -= hero.DeltaTime;
                if (serumTime <= 0f)
                {
                    if (serumParticles != null)
                    {
                        serumParticles.emit = false;
                    }
                    RestoreOwnerSpeed();
                    SetSerumFrenzy(false);
                    serumTime = 0f;
                    CaptureArmedGunMaterial();
                    if (armedGunMaterial != null)
                    {
                        owner.gunSprite.SetMaterialAndRefresh(armedGunMaterial);
                    }
                }
                serumCounter += hero.DeltaTime;
                if (serumCounter >= reviveInterval)
                {
                    serumCounter -= reviveInterval;
                    if (Map.ReviveDeadUnits(X, Y, reviveRadius, PlayerNum, 1, PlayerNum >= 0, owner, false))
                    {
                        Sound.GetInstance().PlaySoundEffectAt(reviveClips, reviveSoundVolume, owner.transform.position, 0.9f + (Random.value * 0.2f), true, false, false, 0f);
                    }
                }
            }
            if (cannotGibTime > 0f)
            {
                cannotGibTime -= hero.DeltaTime;
                if (cannotGibTime <= 0f)
                {
                    RestoreGib();
                }
            }
            if (owner.health <= 0 && !serumFrenzy && !fullyDead && Time.time - hero.DeathTime > deathGracePeriod)
            {
                fullyDead = true;
                owner.actionState = ActionState.Idle;
                owner.Death(owner.xI * 3.3334f, owner.yI * 3.3334f, null);
            }
            if (owner.health <= 0 && serumFrenzy && !fullyDead && Time.time - hero.DeathTime >= deathGracePeriod)
            {
                hero.SetInvulnerable(0.2f, true, false);
                cannotGibTime = 0.2f;
                serumTime = 0.2f;
                owner.yI = 110f;
                owner.health = 1;
                owner.actionState = ActionState.Jumping;
                hero.ChangeFrame();
                hero.DeathTime = -10f;
                owner.SetFieldValue("performanceEnhancedTime", 0.02f);
                HeroController.SetAvatarCalm(PlayerNum, owner.usePrimaryAvatar);
                hero.IsZombie = false;
                owner.CallMethod("SetSyncingInternal", true);
                owner.deathNotificationSent = false;
                HoldOwnerSerumHandlingOff();
            }
        }

        public override bool HandleIsAlive(ref bool result)
        {
            if (Time.time - hero.DeathTime <= deathGracePeriod)
            {
                result = true;
                return false;
            }
            return base.HandleIsAlive(ref result);
        }

        /// <summary>
        /// Clears the fire input of a dead bro that isn't Broniversal Soldier once the input check has run, as the game does for a bro that no longer counts as alive.
        /// </summary>
        public override void HandleAfterCheckInput()
        {
            if (owner.health <= 0 && ownerAsSoldier == null)
            {
                // The game clears a dead bro's fire only once it stops counting as alive, which the special's alive hold delays.
                owner.fire = false;
            }
        }

        public override bool HandleRevive(int playerNum, bool isUnderPlayerControl, TestVanDammeAnim reviveSource)
        {
            hero.DeathTime = -10f;
            overkillDamage = 0;
            serumTime = 0.25f;
            return base.HandleRevive(playerNum, isUnderPlayerControl, reviveSource);
        }

        public override void HandleAfterRevive(int playerNum, bool isUnderPlayerControl, TestVanDammeAnim reviveSource, bool result)
        {
            if (result)
            {
                fullyDead = false;
            }
            if (reviveSource == owner)
            {
                HeroController.SetAvatarCalm(playerNum, owner.usePrimaryAvatar);
                hero.IsZombie = false;
            }
            HoldOwnerSerumHandlingOff();
        }

        public override void HandleAfterUseSteroids()
        {
            if (serumFrenzy)
            {
                owner.SetFieldValue("performanceEnhancedTime", serumTime);
            }
        }

        public override bool HandlePerformanceEnhancedGrunt()
        {
            if (serumFrenzy && ownerAsSoldier == null)
            {
                hero.PerformanceGrunCount++;
                return false;
            }
            return base.HandlePerformanceEnhancedGrunt();
        }

        public override bool HandleCheckNotifyDeathType()
        {
            if (Time.time - hero.DeathTime <= deathGracePeriod)
            {
                return false;
            }
            return base.HandleCheckNotifyDeathType();
        }

        public override void HandleAfterFixedUpdate()
        {
            if (firingInputs.Count > 55)
            {
                firingInputs.RemoveAt(firingInputs.Count - 1);
            }
            firingInputs.Insert(0, owner.health > 0 ? owner.fire : false);
        }

        public override void HandleAfterCopyInput(TestVanDammeAnim zombie, ref float zombieDelay, ref bool up, ref bool down, ref bool left, ref bool right, ref bool fire,
            ref bool buttonJump)
        {
            // The game's own `CopyInput` has already steered the zombie.
            if (ownerAsSoldier != null)
            {
                return;
            }
            if (owner.health > 0)
            {
                if (firingInputs.Count > zombie.zombieTimerOffset)
                {
                    fire = firingInputs[zombie.zombieTimerOffset];
                }
                else
                {
                    fire = false;
                }
            }

            if (fire)
            {
                if (owner.transform.localScale.x < 0f && zombie.transform.localScale.x > 0f)
                {
                    left = true;
                    zombieDelay = 0.25f;
                }
                if (owner.transform.localScale.x > 0f && zombie.transform.localScale.x < 0f)
                {
                    right = true;
                    zombieDelay = 0.25f;
                }
            }

            if (zombieDelay <= 0f)
            {
                if (!owner.left && !owner.right && !fire)
                {
                    if (up || down)
                    {
                        if (zombie.X < X - 5f)
                        {
                            right = true;
                        }
                        else if (zombie.X > X + 5f)
                        {
                            left = true;
                        }
                    }
                    else if (zombie.X < X - (zombie.speed * 0.2f) + (owner.transform.localScale.x * zombie.zombieOffset))
                    {
                        right = true;
                    }
                    else if (zombie.X > X + (zombie.speed * 0.2f) + (owner.transform.localScale.x * zombie.zombieOffset))
                    {
                        left = true;
                    }
                }

                if (!owner.up && !owner.down && !fire)
                {
                    if (zombie.Y > Y - 32f && zombie.Y < Y - 2f)
                    {
                        up = true;
                    }
                    else if (zombie.Y < Y + 32f && zombie.Y > Y + 2f)
                    {
                        down = true;
                    }
                }
            }
        }

        private void RestoreGib()
        {
            if (disabledGib)
            {
                owner.canGib = originalCanGib;
                disabledGib = false;
            }
        }

        public override void Cleanup()
        {
            if (serumParticles != null)
            {
                serumParticles.emit = false;
                if (ownerAsSoldier == null)
                {
                    Object.Destroy(serumParticles.gameObject);
                }
            }
            if (owner != null)
            {
                RestoreGib();
                RestoreOwnerSpeed();
                SetSerumFrenzy(false);
            }
            if (ownerAsSoldier != null)
            {
                ownerAsSoldier.SetFieldValue("deathGracePeriod", ownerDeathGracePeriod);
                soldierFullyDeadRef(ownerAsSoldier) = fullyDead;
                soldierOverkillDamageRef(ownerAsSoldier) = overkillDamage;
            }
        }
    }
}
