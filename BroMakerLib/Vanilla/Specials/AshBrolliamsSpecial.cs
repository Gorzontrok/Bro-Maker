using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Ash Brolliams's chainsaw rampage. The rampage shows the gun, so `deactivateGun` hides it only while no rampage is running.</summary>
    [SpecialPreset("AshBrolliams")]
    public class AshBrolliamsSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.AshBrolliams;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (effortSounds == null)
            {
                effortSounds = sourceBro.soundHolder.effortSounds.CloneArray();
            }

            AshBrolliams ashBrolliams = sourceBro as AshBrolliams;
            if (ashBrolliams == null)
            {
                return;
            }
            if (chainsawStart == null)
            {
                chainsawStart = ashBrolliams.chainsawStart;
            }
            if (chainsawSpin == null)
            {
                chainsawSpin = ashBrolliams.chainsawSpin;
            }
            if (chainsawWindDown == null)
            {
                chainsawWindDown = ashBrolliams.chainsawWindDown;
            }
            if (bloodyAvatar == null)
            {
                bloodyAvatar = ashBrolliams.bloodyAvatar;
            }
        }

        /// <summary>How long the rampage lasts in seconds.</summary>
        public float rampageDuration = 5.5f;

        /// <summary>Seconds between each chainsaw damage tick during rampage.</summary>
        public float rampageDamageRate = 0.03334f;

        /// <summary>Damage per chainsaw tick against units.</summary>
        public int chainsawDamage = 1;

        /// <summary>Horizontal hit range of the chainsaw sweep.</summary>
        public float chainsawRange = 16f;

        /// <summary>Vertical hit range of the chainsaw sweep.</summary>
        public float chainsawYRange = 16f;

        /// <summary>Horizontal impulse applied to units hit by the chainsaw.</summary>
        public float chainsawHitXI = 70f;

        /// <summary>Vertical impulse applied to units hit by the chainsaw.</summary>
        public float chainsawHitYI = 70f;

        /// <summary>Radius within which incoming projectiles are deflected during rampage.</summary>
        public float deflectRange = 20f;

        /// <summary>Horizontal radius within which nearby enemies are panicked each tick.</summary>
        public float panicRange = 64f;

        /// <summary>Vertical radius within which nearby enemies are panicked each tick.</summary>
        public float panicYRange = 16f;

        /// <summary>How long the panic effect lasts on affected enemies.</summary>
        public float panicDuration = 0.5f;

        /// <summary>Damage dealt to terrain per chainsaw tick.</summary>
        public int groundDamage = 3;

        /// <summary>Damage dealt to doodads per chainsaw tick.</summary>
        public int doodadDamage = 3;

        /// <summary>Speed multiplier applied when moving in the facing direction during rampage.</summary>
        public float speedForwardMultiplier = 1.6f;

        /// <summary>Speed multiplier applied during rampage while no direction is held, when the bro runs forward on its own.</summary>
        public float speedDefaultMultiplier = 1.3f;

        /// <summary>Duration of the invulnerability window granted when rampage ends.</summary>
        public float endInvulnerableTime = 0.5f;

        /// <summary>The HUD avatar switches to the bloody sprite on red-blood chainsaw hit number `bloodyAvatarThreshold` + 2.</summary>
        public int bloodyAvatarThreshold = 15;

        /// <summary>Sprite sheet column of the first rampage gun animation frame.</summary>
        public int rampageGunColumn = 11;

        /// <summary>Sprite sheet row of the rampage gun animation.</summary>
        public int rampageGunRow = 0;

        /// <summary>Column offset added to the rampage gun animation while the latest chainsaw damage tick hit a unit.</summary>
        public int rampageGunHitOffset = 3;

        /// <summary>Number of frames in the rampage gun animation.</summary>
        public int rampageGunFrameCount = 4;

        /// <summary>
        /// Delay before the rampage gun animation advances a frame, counted down by one update's frame time each time the bro's own animation changes frame, so the gun never
        /// advances faster than the bro's animation and each gun frame lasts longer than this many seconds.
        /// </summary>
        public float rampageGunFrameRate = 0.02f;

        [JsonIgnore] private bool onRampage;
        [JsonIgnore] private float rampageTime;
        [JsonIgnore] private float rampageDamageDelay;
        [JsonIgnore] private float rampageFrameDelay;
        [JsonIgnore] private int rampageFrame;
        [JsonIgnore] private int chainsawHits;
        [JsonIgnore] private bool haveSwitchedMaterial;
        [JsonIgnore] private bool hitChainsawLastFrame;
        [JsonIgnore] private Material originalAvatar;
        public AudioClip[] effortSounds;
        [JsonIgnore] internal AudioSource chainsawAudio;
        public AudioClip chainsawStart;
        public AudioClip chainsawSpin;
        public AudioClip chainsawWindDown;
        public Material bloodyAvatar;

        public AshBrolliamsSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            chainsawAudio = owner.gameObject.AddComponent<AudioSource>();
            chainsawAudio.rolloffMode = AudioRolloffMode.Linear;
            chainsawAudio.dopplerLevel = 0.1f;
            chainsawAudio.minDistance = 500f;
            chainsawAudio.volume = 0.4f;
        }

        public override void UseSpecial()
        {
            if (!onRampage && owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                rampageTime = rampageDuration;
                onRampage = true;
                if (!(owner is AshBrolliams))
                {
                    owner.fire = false;
                }
                if (chainsawAudio != null && chainsawStart != null)
                {
                    chainsawAudio.clip = chainsawStart;
                    chainsawAudio.loop = false;
                    chainsawAudio.Play();
                }
                HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
            }
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if ((damageType == DamageType.Melee || damageType == DamageType.Knifed || damageType == DamageType.Blade) && (hero.UsingSpecial || onRampage) &&
                Mathf.Sign(owner.transform.localScale.x) != Mathf.Sign(xI))
            {
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override void Update()
        {
            if (!onRampage)
            {
                return;
            }

            if (chainsawAudio != null && chainsawAudio.clip == chainsawStart && !chainsawAudio.isPlaying)
            {
                chainsawAudio.loop = true;
                chainsawAudio.clip = chainsawSpin;
                chainsawAudio.Play();
            }

            rampageTime -= hero.DeltaTime;
            if (rampageTime < 0f || owner.isOnHelicopter || !CutsceneController.PlayersCanMove())
            {
                onRampage = false;
                RestoreOwnerSpeed();
                hero.SetInvulnerable(endInvulnerableTime, true, false);
                StopChainsawAudio();
                HeroController.SetAvatarCalm(PlayerNum, true);
                return;
            }

            rampageDamageDelay -= hero.DeltaTime;
            if (rampageDamageDelay < 0f)
            {
                rampageDamageDelay += rampageDamageRate;
                BloodColor bloodColor = BloodColor.None;
                float halfWidth = owner.width / 2f;
                float halfHeight = owner.height / 2f;
                if (Map.HitUnits(owner, owner, PlayerNum, chainsawDamage, DamageType.Chainsaw, chainsawRange, chainsawYRange, X + (owner.transform.localScale.x * halfWidth),
                        Y + halfHeight, owner.transform.localScale.x * chainsawHitXI, chainsawHitYI, false, true, true, true, ref bloodColor, null, false))
                {
                    sound.PlaySoundEffectAt(effortSounds, 0.5f, owner.transform.position, 1f, true, false, false, 0f);
                    if (bloodColor == BloodColor.Green || bloodColor == BloodColor.Red)
                    {
                        EffectsController.CreateBloodParticles(bloodColor, X + (owner.transform.localScale.x * owner.width * 0.25f), Y + halfHeight, 5, 4f, 4f, 60f,
                            owner.transform.localScale.x * owner.speed, 350f);
                    }
                    else
                    {
                        EffectsController.CreateSparkParticles(X + (owner.transform.localScale.x * owner.width), Y + (owner.height * 2f), 1f, 5, 2f, 70f,
                            owner.transform.localScale.x * owner.speed, 250f, Random.value, 1f);
                    }
                    if (chainsawAudio != null)
                    {
                        chainsawAudio.pitch = Mathf.Clamp(chainsawAudio.pitch + 0.03f, 0.85f, 1.25f);
                    }
                    if (bloodColor == BloodColor.Red && !haveSwitchedMaterial && chainsawHits++ > bloodyAvatarThreshold)
                    {
                        haveSwitchedMaterial = true;
                        if (bloodyAvatar != null)
                        {
                            PlayerHUD hud = HeroController.players[PlayerNum].hud;
                            originalAvatar = hud.avatar.GetComponent<Renderer>().sharedMaterial;
                            hud.SetAvatar(bloodyAvatar);
                        }
                    }
                    hitChainsawLastFrame = true;
                }
                else
                {
                    if (chainsawAudio != null)
                    {
                        chainsawAudio.pitch = Mathf.Lerp(chainsawAudio.pitch, 0.85f, 0.1667f);
                    }
                    hitChainsawLastFrame = false;
                }
                MapController.DamageGround(owner, groundDamage, DamageType.Normal, 4f, X + (owner.transform.localScale.x * owner.width / 2f), Y + (owner.height / 2f), null, false);
                Map.DeflectProjectiles(owner, PlayerNum, deflectRange, X + (Mathf.Sign(owner.transform.localScale.x) * 6f), Y + 6f, Mathf.Sign(owner.transform.localScale.x) * 200f,
                    true);
                Map.PanicUnits(X, Y, panicRange, panicYRange, (int)owner.transform.localScale.x, panicDuration, false);
                bool flag;
                Map.DamageDoodads(doodadDamage, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
            }
        }

        public override bool HandleCalculateMovement(ref float xI, ref float yI)
        {
            if (onRampage)
            {
                if (owner.transform.localScale.x < 0f)
                {
                    if (!owner.right && owner.left)
                    {
                        ChangeOwnerSpeed(speedForwardMultiplier);
                    }
                    else if (!owner.right)
                    {
                        ChangeOwnerSpeed(speedDefaultMultiplier);
                        owner.left = true;
                    }
                }
                else
                {
                    if (!owner.left && owner.right)
                    {
                        ChangeOwnerSpeed(speedForwardMultiplier);
                    }
                    else if (!owner.left)
                    {
                        ChangeOwnerSpeed(speedDefaultMultiplier);
                        owner.right = true;
                    }
                }
            }
            return base.HandleCalculateMovement(ref xI, ref yI);
        }

        public override void HandleAfterChangeFrame()
        {
            if (onRampage && owner.health > 0)
            {
                owner.gunSprite.gameObject.SetActive(true);
                rampageFrameDelay -= hero.DeltaTime;
                if (rampageFrameDelay < 0f)
                {
                    rampageFrameDelay = rampageGunFrameRate;
                    rampageFrame = (rampageFrame + 1) % rampageGunFrameCount;
                }
                owner.gunSprite.SetLowerLeftPixel(hero.GunSpritePixelWidth * (rampageGunColumn + rampageFrame + (hitChainsawLastFrame ? rampageGunHitOffset : 0)),
                    hero.GunSpritePixelHeight * (1 + rampageGunRow));
            }
        }

        /// <summary>On a bro that isn't Ash Brolliams, takes the fire input away during the rampage once the input check has run.</summary>
        public override void HandleAfterCheckInput()
        {
            if (onRampage && !(owner is AshBrolliams))
            {
                owner.fire = false;
            }
        }

        public override bool HandleRunFiring()
        {
            if (onRampage)
            {
                owner.fire = false;
            }
            return base.HandleRunFiring();
        }

        public override bool HandleStartMeleeAttack()
        {
            return !onRampage;
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            rampageTime -= 100f;
            StopChainsawAudio();
        }

        public override bool HandleCanInseminate(ref bool result)
        {
            if (onRampage)
            {
                result = false;
                return false;
            }
            return base.HandleCanInseminate(ref result);
        }

        public override bool HandleStartPilotingUnit()
        {
            StopChainsawAudio();
            rampageTime -= 100f;
            onRampage = false;
            owner.dashing = false;
            RestoreOwnerSpeed();
            hero.DoingMelee = false;
            return base.HandleStartPilotingUnit();
        }

        private void StopChainsawAudio()
        {
            if (chainsawAudio != null && chainsawAudio.isPlaying && chainsawAudio.clip == chainsawSpin)
            {
                chainsawAudio.loop = false;
                chainsawAudio.clip = chainsawWindDown;
                chainsawAudio.Play();
            }
        }

        public override void Cleanup()
        {
            if (owner != null)
            {
                if (onRampage)
                {
                    onRampage = false;
                    RestoreOwnerSpeed();
                    HeroController.SetAvatarCalm(PlayerNum, true);
                }
                if (haveSwitchedMaterial)
                {
                    haveSwitchedMaterial = false;
                    Player player = PlayerNum >= 0 && PlayerNum < HeroController.players.Length ? HeroController.players[PlayerNum] : null;
                    if (originalAvatar != null && player != null && player.hud != null)
                    {
                        player.hud.SetAvatar(originalAvatar);
                    }
                }
            }
            if (chainsawAudio != null)
            {
                Object.Destroy(chainsawAudio);
            }
        }
    }
}
