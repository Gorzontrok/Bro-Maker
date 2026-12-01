using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using BroMakerLib.Infos;
using BroMakerLib.Loggers;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>
    /// Snake Broskin's glider. Its frame follows the glide angle, so `frameRate` has no effect, and its `animationFrameCount` frames run leftward from `animationColumn`.
    /// </summary>
    [PassivePreset("SnakeBroskin")]
    [ConflictsWithPreset("SethBrondle", Scope = ConflictScope.ListedOnly)]
    public class SnakeBroskinPassive : PassiveAbility
    {
        protected override HeroType SourceBroType => HeroType.SnakeBroSkin;

        protected override bool IsOwnerRedundant(BroBase owner) => owner is SnakeBroskin;

        private const float PresetGliderTerminalVelocity = 400f;

        public float gliderTerminalVelocity = PresetGliderTerminalVelocity;

        /// <summary>How fast the glide speed decays, each frame scaling it by one minus this times the frame's seconds.</summary>
        public float dragCoefficient = 0.5f;

        /// <summary>Degrees per second at which the glide vector rotates when the bro pitches up or down.</summary>
        public float pitchRate = 180f;

        /// <summary>Looping sound played while the glider is active.</summary>
        public AudioClip gliderSound;

        /// <summary>Sounds played when the glider opens.</summary>
        public AudioClip[] activateSounds;

        /// <summary>Sounds played when the glider closes.</summary>
        public AudioClip[] deactivateSounds;

        [JsonIgnore] private bool gliderActive;
        [JsonIgnore] private AudioSource gliderAudio;
        [JsonIgnore] private AudioSource prefabGliderAudio;
        [JsonIgnore] private float defaultGliderTerminalVelocity;

        public SnakeBroskinPassive()
        {
            animationRow = 10;
            animationColumn = 18;
            animationFrameCount = 19;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            if (IsRedundant)
            {
                return;
            }

            if (gliderTerminalVelocity <= 0f)
            {
                CustomBroInfo info = (owner as ICustomHero)?.Info;
                BMLogger.Warning(
                    $"Passive preset 'SnakeBroskin' has 'gliderTerminalVelocity' set to {gliderTerminalVelocity}, which should be above 0, so {PresetGliderTerminalVelocity} is used instead",
                    mod: info?.Mod?.Name, bro: info?.name);
                gliderTerminalVelocity = PresetGliderTerminalVelocity;
            }
            defaultGliderTerminalVelocity = gliderTerminalVelocity;

            gliderAudio = owner.gameObject.AddComponent<AudioSource>();
            if (prefabGliderAudio != null)
            {
                gliderAudio.rolloffMode = prefabGliderAudio.rolloffMode;
                gliderAudio.minDistance = prefabGliderAudio.minDistance;
                gliderAudio.maxDistance = prefabGliderAudio.maxDistance;
                gliderAudio.spatialBlend = prefabGliderAudio.spatialBlend;
                gliderAudio.volume = prefabGliderAudio.volume;
                gliderAudio.dopplerLevel = prefabGliderAudio.dopplerLevel;
                gliderAudio.pitch = prefabGliderAudio.pitch;
                gliderAudio.spread = prefabGliderAudio.spread;
                gliderAudio.priority = prefabGliderAudio.priority;
                gliderAudio.outputAudioMixerGroup = prefabGliderAudio.outputAudioMixerGroup;
                gliderAudio.loop = prefabGliderAudio.loop;
                gliderAudio.playOnAwake = prefabGliderAudio.playOnAwake;
            }
            else
            {
                gliderAudio.rolloffMode = AudioRolloffMode.Linear;
                gliderAudio.minDistance = 350f;
                gliderAudio.maxDistance = 500f;
                gliderAudio.spatialBlend = 1f;
                gliderAudio.volume = 0.075f;
                gliderAudio.dopplerLevel = 0f;
                gliderAudio.pitch = 0.3f;
                gliderAudio.loop = true;
                gliderAudio.playOnAwake = false;
            }
            gliderAudio.clip = gliderSound;
            gliderAudio.Stop();
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            SnakeBroskin sourceBro = HeroController.GetHeroPrefab(SourceBroType) as SnakeBroskin;
            if (sourceBro == null)
            {
                return;
            }
            if (sourceBro.gliderAudio != null)
            {
                prefabGliderAudio = sourceBro.gliderAudio;
                if (gliderSound == null)
                {
                    gliderSound = sourceBro.gliderAudio.clip;
                }
            }
            if (activateSounds == null)
            {
                activateSounds = sourceBro.soundHolder.special3Sounds.CloneArray();
            }
            if (deactivateSounds == null)
            {
                deactivateSounds = sourceBro.soundHolder.special4Sounds.CloneArray();
            }
        }

        public void DeactivateGlider()
        {
            if (!gliderActive)
            {
                return;
            }
            gliderActive = false;
            if (gliderAudio != null && gliderAudio.isPlaying)
            {
                gliderAudio.Stop();
            }
            hero.ActivateGun();
            Sound.GetInstance().PlaySoundEffectAt(deactivateSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
        }

        /// <summary>A fall during an airdash, a corpse's included, opens no glider.</summary>
        public override bool HandleRunFalling()
        {
            if (!gliderActive && owner.buttonJump && !hero.WallClimbing && !(hero.CanAirdash && hero.AirdashTime > 0f))
            {
                gliderActive = true;
                gliderTerminalVelocity = defaultGliderTerminalVelocity;
                if (gliderAudio != null && gliderSound != null)
                {
                    gliderAudio.clip = gliderSound;
                    gliderAudio.Play();
                }
                Sound.GetInstance().PlaySoundEffectAt(activateSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                hero.DeactivateGun();
            }
            return base.HandleRunFalling();
        }

        public override bool HandleApplyFallingGravity()
        {
            if (hero.ChimneyFlip && hero.ChimneyFlipConstrained)
            {
                return base.HandleApplyFallingGravity();
            }
            if (owner.actionState == ActionState.ClimbingLadder)
            {
                return base.HandleApplyFallingGravity();
            }
            if (!gliderActive)
            {
                return base.HandleApplyFallingGravity();
            }
            if (hero.IsInQuicksand)
            {
                return base.HandleApplyFallingGravity();
            }

            Vector2 vector = Vector2.ClampMagnitude(new Vector2(owner.xI, owner.yI), gliderTerminalVelocity);
            vector *= 1f - (hero.DeltaTime * dragCoefficient);

            if (owner.up)
            {
                if (Mathf.Abs(owner.xI) > 50f || owner.yI < 0f)
                {
                    vector = Quaternion.AngleAxis(pitchRate * hero.DeltaTime * owner.transform.localScale.x, Vector3.forward) * vector;
                }
            }
            else if (owner.down && (Mathf.Abs(owner.xI) > 50f || owner.yI > 0f))
            {
                vector = Quaternion.AngleAxis(-pitchRate * hero.DeltaTime * owner.transform.localScale.x, Vector3.forward) * vector;
            }

            owner.xI = vector.x;
            owner.yI = vector.y;
            float magnitude = vector.magnitude;

            if (owner.yI > 0f)
            {
                owner.yI -= 1100f * hero.DeltaTime * 0.1f;
            }
            if (magnitude < 150f)
            {
                owner.yI -= 1100f * hero.DeltaTime * (1f - (magnitude / 150f)) * 0.75f;
            }
            if (Mathf.Abs(owner.xI) < 200f && owner.yI < 0f)
            {
                owner.yI -= 1100f * hero.DeltaTime * (1f - (Mathf.Abs(vector.x) / 200f)) * 0.5f;
            }

            if (gliderAudio != null)
            {
                gliderAudio.pitch = Mathf.Lerp(0.3f, 2.5f, magnitude / gliderTerminalVelocity);
                gliderAudio.volume = Mathf.Lerp(0.075f, 0.35f, magnitude / gliderTerminalVelocity);
            }
            return false;
        }

        public override bool HandleAddSpeedLeft()
        {
            return !gliderActive;
        }

        public override bool HandleAddSpeedRight()
        {
            return !gliderActive;
        }

        public override bool HandleAnimateActualJumpingFrames()
        {
            if (!gliderActive)
            {
                return base.HandleAnimateActualJumpingFrames();
            }
            int num = animationColumn - (int)(((Math.GetAngle(Mathf.Abs(owner.xI), owner.yI) / 3.1415927f) + 0.5f) * (animationFrameCount - 0.01f));
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
            return false;
        }

        public override bool HandleLand()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleLand();
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value && gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleWallDrag(value);
        }

        public override bool HandleUseFire()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleUseFire();
        }

        public override bool HandlePressSpecial()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandlePressSpecial();
        }

        public override bool HandlePressHighFiveMelee(ref bool forceHighFive)
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandlePressHighFiveMelee(ref forceHighFive);
        }

        /// <summary>A sideways airdash's start closes the glider before the dash's first frame is drawn.</summary>
        public override bool HandleAirDashLeft()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleAirDashLeft();
        }

        /// <summary>Variant of `HandleAirDashLeft`.</summary>
        public override bool HandleAirDashRight()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleAirDashRight();
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleActivateGun()
        {
            return !gliderActive;
        }

        public override bool HandleLedgeGrapple(bool left, bool right, float radius, float heightOpenOffset)
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleLedgeGrapple(left, right, radius, heightOpenOffset);
        }

        public override bool HandleAnimateWallAnticipation()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleAnimateWallAnticipation();
        }

        public override bool HandleAnimateWallClimb()
        {
            if (gliderActive)
            {
                DeactivateGlider();
            }
            return base.HandleAnimateWallClimb();
        }

        public override void HandleAfterCheckForQuicksand()
        {
            if (hero.IsInQuicksand && gliderActive)
            {
                DeactivateGlider();
            }
        }

        /// <summary>An airdash in progress closes the glider.</summary>
        public override void Update()
        {
            if (!gliderActive)
            {
                return;
            }
            if (owner.actionState == ActionState.ClimbingLadder || (hero.CanAirdash && hero.AirdashTime > 0f))
            {
                DeactivateGlider();
            }
        }

        public override void Cleanup()
        {
            if (owner != null)
            {
                DeactivateGlider();
            }
            else
            {
                gliderActive = false;
            }
            if (gliderAudio != null)
            {
                Object.Destroy(gliderAudio);
            }
        }
    }
}
