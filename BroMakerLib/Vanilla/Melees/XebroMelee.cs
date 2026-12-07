using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Xebro's flip-kick melee. Its only hit is the flip kick's, which the `flipKick…` fields set, so `damage`, `knockbackX`, `knockbackY`, `hitRangeX`, `hitRangeY`,
    /// `hitOffsetX`, `hitOffsetY`, `hitFrame`, `restartFrame`, `endFrame`, `hitFrameCounterDelay`, `attackOnFollowUpFrames`, `hitTerrain`, `terrainDamage`,
    /// `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `animationColumn` drives only the grounded frames and `frameRate` only the grounded frames before
    /// frame 8, and `animationFrameCount` sets only how many flip columns repeat. On a Xebro bro the flip kick's hit is his own, so `damageType` has no effect there.
    /// </summary>
    [MeleePreset("Xebro")]
    public class XebroMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Xebro;
        public float flipJumpYI = 160f;

        /// <summary>No effect on a Xebro bro, whose own class sets the flip's gravity.</summary>
        public float flipGravityM = 0.7f;

        /// <summary>No effect on a Xebro bro, whose own class plays the war cry.</summary>
        public float warCryVolume = 0.1f;

        /// <summary>Starting column of the flip-kick animation.</summary>
        public int flipKickColumn = 19;

        /// <summary>
        /// Melee frame from which a flip makes its single hit check, on its first frame at or past it. No effect on a Xebro bro, whose own class handles the flip kick's hit.
        /// </summary>
        public int flipKickHitFrame = 4;

        /// <summary>Damage dealt by the flip kick hit. No effect on a Xebro bro, whose own class handles the flip kick's hit.</summary>
        public int flipKickDamage = 5;

        /// <summary>
        /// Reach of the flip kick's square hit box from its center, horizontally and vertically. No effect on a Xebro bro, whose own class handles the flip kick's hit.
        /// </summary>
        public float flipKickRange = 19f;

        /// <summary>Volume of the flip kick attack sound effect. No effect on a Xebro bro, whose own class handles the flip kick's hit.</summary>
        public float flipKickAttackVolume = 0.6f;

        /// <summary>Seconds per frame for the later frames of the grounded melee animation.</summary>
        public float lateFrameRate = 0.033f;

        /// <summary>Seconds per frame for the flip animation.</summary>
        public float flipFrameRate = 0.025f;

        /// <summary>
        /// The first clip of the `SoundHolder`'s `attack3Sounds`, taken from the `SourceBroType` prefab when JSON leaves it unset. No effect on a Xebro bro, whose own class plays
        /// the war cry.
        /// </summary>
        public AudioClip warCrySound;

        /// <summary>
        /// The `SoundHolder`'s `attackSounds`, taken from the `SourceBroType` prefab when JSON leaves it unset. No effect on a Xebro bro, whose own class handles the flip kick's
        /// hit.
        /// </summary>
        public AudioClip[] flipKickAttackSounds;

        [JsonIgnore] private bool isXebroFlipping;
        [JsonIgnore] private bool _hasFlipped;
        [JsonIgnore] private bool _hasHitDuringFlip;
        [JsonIgnore] private float _lastXebroFlipAttackPressTime;
        [JsonIgnore] private bool meleeRunning;

        private static readonly AccessTools.FieldRef<Xebro, bool> isXebroFlippingRef = AccessTools.FieldRefAccess<Xebro, bool>("isXebroFlipping");
        private static readonly AccessTools.FieldRef<Xebro, bool> hasFlippedRef = AccessTools.FieldRefAccess<Xebro, bool>("_hasFlipped");
        private static readonly AccessTools.FieldRef<Xebro, float> lastXebroFlipAttackPressTimeRef = AccessTools.FieldRefAccess<Xebro, float>("_lastXebroFlipAttackPressTime");
        private static readonly AccessTools.FieldRef<Xebro, float> normalSpeedRef = AccessTools.FieldRefAccess<Xebro, float>("normalSpeed");

        [JsonIgnore] private bool ownerIsXebro;
        [JsonIgnore] private Xebro ownerAsXebro;
        [JsonIgnore] private AudioSource warCryAudio;
        [JsonIgnore] private bool ownedWarCryAudio;
        [JsonIgnore] private XebroDisableListener disableListener;
        [JsonIgnore] private float invulnerableTime;

        private bool IsXebroFlipping
        {
            get => ownerIsXebro ? isXebroFlippingRef(ownerAsXebro) : isXebroFlipping;
            set
            {
                isXebroFlipping = value;
                if (ownerIsXebro)
                {
                    isXebroFlippingRef(ownerAsXebro) = value;
                }
            }
        }

        private bool HasFlipped
        {
            get => ownerIsXebro ? hasFlippedRef(ownerAsXebro) : _hasFlipped;
            set
            {
                _hasFlipped = value;
                if (ownerIsXebro)
                {
                    hasFlippedRef(ownerAsXebro) = value;
                }
            }
        }

        private bool OwnMeleeRunning => meleeRunning && hero.DoingMelee;

        private float LastXebroFlipAttackPressTime
        {
            get => ownerIsXebro ? lastXebroFlipAttackPressTimeRef(ownerAsXebro) : _lastXebroFlipAttackPressTime;
            set
            {
                _lastXebroFlipAttackPressTime = value;
                if (ownerIsXebro)
                {
                    lastXebroFlipAttackPressTimeRef(ownerAsXebro) = value;
                }
            }
        }

        private void SetFlipSpeed(float multiplier)
        {
            if (ownerIsXebro)
            {
                owner.speed = normalSpeedRef(ownerAsXebro) * multiplier;
            }
            else
            {
                ChangeOwnerSpeed(multiplier);
            }
        }

        private void RestoreFlipSpeed()
        {
            if (ownerIsXebro)
            {
                owner.speed = normalSpeedRef(ownerAsXebro);
            }
            else
            {
                RestoreOwnerSpeed();
            }
        }

        public XebroMelee()
        {
            meleeType = BroBase.MeleeType.Custom;
            customStart = true;
            punchMovement = true;
            animationRow = 11;
            animationColumn = 0;
            animationFrameCount = 12;
            frameRate = 0.022f;
            damageType = "Melee";
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (flipKickAttackSounds == null)
            {
                flipKickAttackSounds = sourceBro.soundHolder.attackSounds.CloneArray();
            }
            if (warCrySound == null && sourceBro.soundHolder.attack3Sounds != null && sourceBro.soundHolder.attack3Sounds.Length > 0)
            {
                warCrySound = sourceBro.soundHolder.attack3Sounds[0];
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            ownerIsXebro = owner is Xebro;
            ownerAsXebro = owner as Xebro;

            if (!ownerIsXebro)
            {
                warCryAudio = owner.gameObject.AddComponent<AudioSource>();
                warCryAudio.clip = warCrySound;
                warCryAudio.loop = true;
                warCryAudio.playOnAwake = false;
                warCryAudio.dopplerLevel = 0.06f;
                warCryAudio.rolloffMode = AudioRolloffMode.Linear;
                float num = 300f;
                warCryAudio.maxDistance = num;
                warCryAudio.minDistance = num;
                warCryAudio.volume = 0f;
                warCryAudio.Stop();
                ownedWarCryAudio = true;
                disableListener = owner.gameObject.AddComponent<XebroDisableListener>();
                disableListener.owner = owner;
                disableListener.onDisable = () =>
                {
                    if (warCryAudio != null)
                    {
                        warCryAudio.Stop();
                    }
                };
                disableListener.ownerWasEnabled = owner.enabled;
            }
        }

        public override void Cleanup()
        {
            if (disableListener != null)
            {
                disableListener.onDisable = null;
                Object.Destroy(disableListener);
                disableListener = null;
            }
            if (owner != null)
            {
                IsXebroFlipping = false;
                HasFlipped = false;
                RestoreOwnerSpeed();
            }
            if (warCryAudio != null)
            {
                warCryAudio.Stop();
                if (ownedWarCryAudio)
                {
                    Object.Destroy(warCryAudio);
                }
                warCryAudio = null;
            }
        }

        public override void Update()
        {
            if (ownerIsXebro)
            {
                return;
            }

            if (invulnerableTime > 0f && CutsceneController.Instance != null && !CutsceneController.InCutscene)
            {
                invulnerableTime -= hero.DeltaTime;
            }

            if (warCryAudio == null || warCryVolume <= 0f)
            {
                return;
            }

            if (IsXebroFlipping || (hero.DoingMelee && hero.CurrentMeleeType == BroBase.MeleeType.Custom))
            {
                if (!warCryAudio.isPlaying)
                {
                    warCryAudio.time = 0f;
                    warCryAudio.volume = 0f;
                    warCryAudio.Play();
                }
                float num = 1f + (0.05f * (1f - (warCryAudio.volume / warCryVolume)));
                warCryAudio.volume = warCryVolume;
                warCryAudio.pitch = num;
            }
            else if (warCryAudio.isPlaying)
            {
                float num2 = 1f - (0.2f * (1f - (warCryAudio.volume / warCryVolume)));
                warCryAudio.volume = Mathf.MoveTowards(warCryAudio.volume, 0f, hero.DeltaTime * warCryVolume * 8f);
                warCryAudio.pitch = num2;
                if (warCryAudio.volume <= 0f)
                {
                    warCryAudio.Stop();
                }
            }
        }

        public override bool HandlesMeleeType(BroBase.MeleeType currentMeleeType, bool fromMeleeButton)
        {
            if (ownerIsXebro)
            {
                return currentMeleeType != BroBase.MeleeType.Punch && currentMeleeType != BroBase.MeleeType.Knife;
            }
            return base.HandlesMeleeType(currentMeleeType, fromMeleeButton);
        }

        public override void StartMelee()
        {
            if (ownerIsXebro && warCryAudio == null)
            {
                warCryAudio = owner.GetFieldValue<AudioSource>("warCryAudio");
            }
            meleeRunning = true;

            if (owner.IsOnGround() && ((!owner.left && !owner.right) ||
                                       owner.CallMethod<bool>("IsGroundBelowAtXOffset", (float)owner.Direction * (owner.GetFieldValue<float>("feetWidth") + 0.2f), true)))
            {
                IsXebroFlipping = false;
                RestoreFlipSpeed();
            }
            else
            {
                if (!HasFlipped && owner.yI < flipJumpYI)
                {
                    owner.yI = flipJumpYI;
                }
                HasFlipped = true;
                IsXebroFlipping = true;
                SetFlipSpeed(1.33f);
            }

            _hasHitDuringFlip = false;

            if (!hero.DoingMelee)
            {
                owner.frame = 1;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else if (owner.frame > 7)
            {
                hero.MeleeFollowUp = true;
            }

            if (!hero.JumpingMelee)
            {
                hero.DashingMelee = true;
                owner.xI = (float)owner.Direction * owner.speed;
            }

            hero.StartMeleeCommon();

            if (IsXebroFlipping)
            {
                owner.frame = 2;
            }
            else
            {
                owner.frame = 3;
            }
            owner.counter = 0f;
            AnimateMelee();
            if (ownerIsXebro)
            {
                hero.InvulnerableTime = 0.5f;
            }
            else
            {
                // Another host's damage ignores its own invulnerable timer, so the flip keeps a timer of its own.
                invulnerableTime = 0.5f;
            }
        }

        public override void AnimateMelee()
        {
            if (owner.frame < 8)
            {
                hero.FrameRate = frameRate;
            }
            else
            {
                hero.FrameRate = lateFrameRate;
            }
            if ((owner.frame == 9 || owner.frame == 10) && owner.IsOnGround())
            {
                SetFlipSpeed(1.33f);
                owner.xI = owner.speed * owner.transform.localScale.x;
                owner.yI = flipJumpYI * 1.2f;
                IsXebroFlipping = true;
                HasFlipped = true;
                _hasHitDuringFlip = false;
                Map.ForgetPlayer(owner.playerNum, owner.X, owner.Y, 32f, true, false);
                Map.KnockMooks(owner, DamageType.Fall, 9f, 16f, owner.X + (float)(owner.Direction * 4), owner.Y, owner.xI * 0.55f, 50f + (Random.value * 170f), true, true, true);
            }
            if (IsXebroFlipping && (owner.frame > 21 || owner.yI < -80f) && Time.time - LastXebroFlipAttackPressTime < 0.2f && (owner.left || owner.right) &&
                owner.IsNearGround(34f) && owner.yI < 0f)
            {
                Map.ForgetPlayer(owner.playerNum, owner.X, owner.Y, 48f, 24f, true, false);
                if (!Map.KnockMooks(owner, DamageType.Fall, 13f, 18f, owner.X + (float)(owner.Direction * 7), owner.Y, owner.xI * 0.55f, 120f + (Random.value * 160f), true, true,
                        true))
                {
                    if (owner.yI > -80f)
                    {
                        owner.frame = 2;
                    }
                    else
                    {
                        owner.frame = 3;
                    }
                    IsXebroFlipping = false;
                }
                else
                {
                    SetFlipSpeed(1.33f);
                    IsXebroFlipping = true;
                    _hasHitDuringFlip = false;
                    owner.xI = owner.speed * owner.transform.localScale.x;
                    owner.yI = flipJumpYI * 1.2f;
                    owner.frame -= 12;
                }
            }
            if ((!IsXebroFlipping && owner.frame > 15) || (IsXebroFlipping && owner.frame > 21))
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
            else if (!IsXebroFlipping)
            {
                hero.Sprite.SetLowerLeftPixel((float)((animationColumn + owner.frame) * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
                if (owner.frame > 13)
                {
                    owner.frame = 0;
                    hero.CancelMelee();
                }
            }
            else
            {
                hero.DeactivateGun();
                hero.FrameRate = flipFrameRate;
                if (owner.frame < 0)
                {
                    owner.frame = 0;
                }
                if (!ownerIsXebro && !_hasHitDuringFlip && owner.frame >= flipKickHitFrame)
                {
                    _hasHitDuringFlip = true;
                    EffectsController.CreateMeleeStrikeEffect(owner.X + (float)(owner.Direction * 10), owner.Y + 8f, -owner.xI * 0.2f, 0f);
                    Map.HitUnits(owner, owner, owner.playerNum, flipKickDamage, parsedDamageType, flipKickRange, owner.X + (Mathf.Sign(owner.xI) * 5f), owner.Y - 5f,
                        owner.transform.localScale.x * 220f, 260f, true, true);
                    sound.PlaySoundEffectAt(flipKickAttackSounds, flipKickAttackVolume, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.Sprite.SetLowerLeftPixel((float)((flipKickColumn + (owner.frame % Mathf.Max(1, animationFrameCount))) * hero.SpritePixelWidth),
                    (float)(hero.SpritePixelHeight * animationRow));
            }
        }

        public override void RunMeleeMovement()
        {
            if (!owner.IsOnGround())
            {
                if (!ownerIsXebro)
                {
                    bool isInQuicksand = hero.IsInQuicksand;
                    bool isParachuteActive = owner.IsParachuteActive;
                    if (!isInQuicksand && !isParachuteActive && hero.DoingMelee && IsXebroFlipping)
                    {
                        owner.yI -= 1100f * hero.DeltaTime * flipGravityM;
                    }
                    else
                    {
                        hero.ApplyFallingGravity();
                    }
                }
                else
                {
                    hero.ApplyFallingGravity();
                }
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
                owner.xI = Mathf.Lerp(owner.xI, owner.speed * 1.26f * owner.transform.localScale.x, Time.deltaTime * 15f);
                SetFlipSpeed(1.25f);
            }
            else
            {
                RestoreFlipSpeed();
                if (owner.frame <= 2)
                {
                    owner.xI = 0f;
                    owner.yI = 0f;
                }
            }
        }

        public override void CancelMelee()
        {
            if (owner.heldMook != null)
            {
                owner.CallMethod("ReleaseHeldObject", false);
            }
            meleeRunning = false;
            IsXebroFlipping = false;
            RestoreOwnerSpeed();
        }

        public override void HandleAfterLand()
        {
            if (!ownerIsXebro)
            {
                IsXebroFlipping = false;
                HasFlipped = false;
            }
            RestoreOwnerSpeed();
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (warCryAudio != null && warCryAudio.isPlaying)
            {
                warCryAudio.Stop();
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (invulnerableTime > 0f)
            {
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleAlertNearbyMooks()
        {
            if (hero.DoingMelee && IsXebroFlipping)
            {
                return false;
            }
            return base.HandleAlertNearbyMooks();
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value)
            {
                HasFlipped = false;
                if (hero.DoingMelee)
                {
                    hero.CancelMelee();
                }
            }
            return base.HandleWallDrag(value);
        }

        public override void HandleAfterHitCeiling()
        {
            LastXebroFlipAttackPressTime = -1f;
        }

        public override bool HandleStartFiring()
        {
            LastXebroFlipAttackPressTime = Time.time;
            if (!ownerIsXebro && OwnMeleeRunning)
            {
                return false;
            }
            return base.HandleStartFiring();
        }

        public override bool HandleRunFiring()
        {
            // The owner's fire loop would cancel the melee and shoot.
            if (!ownerIsXebro && OwnMeleeRunning)
            {
                return false;
            }
            return base.HandleRunFiring();
        }

        public override bool HandleCanStartNewMelee(ref bool result)
        {
            if (!ownerIsXebro && !OwnMeleeRunning)
            {
                return base.HandleCanStartNewMelee(ref result);
            }
            result = !hero.DoingMelee;
            return false;
        }

        public override bool HandleIsLockedInMelee(ref bool result)
        {
            if (!ownerIsXebro && !OwnMeleeRunning)
            {
                return base.HandleIsLockedInMelee(ref result);
            }
            result = false;
            return false;
        }

        public override bool HandleApplyFallingGravity()
        {
            if (ownerIsXebro)
            {
                return base.HandleApplyFallingGravity();
            }

            if (!hero.IsInQuicksand && !owner.IsParachuteActive && hero.DoingMelee && IsXebroFlipping)
            {
                owner.yI -= 1100f * hero.DeltaTime * flipGravityM;
                return false;
            }
            return base.HandleApplyFallingGravity();
        }
    }
}
