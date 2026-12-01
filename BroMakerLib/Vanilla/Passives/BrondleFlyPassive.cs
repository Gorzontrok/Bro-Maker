using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using BroMakerLib.Infos;
using BroMakerLib.Loggers;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>Seth Brondle's toggle hover.</summary>
    [PassivePreset("SethBrondle")]
    public class BrondleFlyPassive : PassiveAbility
    {
        protected override HeroType SourceBroType => HeroType.BrondleFly;

        protected override bool IsOwnerRedundant(BroBase owner) => owner is BrondleFly;

        /// <summary>Seconds a hover lasts before it expires on its own.</summary>
        public float hoverDuration = 4f;

        /// <summary>How fast vertical speed decays while hovering, each frame scaling it by one minus this times the frame's seconds.</summary>
        public float yDampingRate = 12f;

        /// <summary>Rate at which horizontal velocity damps while hovering with no directional input.</summary>
        public float xDampingIdle = 5f;

        /// <summary>Rate at which horizontal velocity damps while hovering with directional input held.</summary>
        public float xDampingMoving = 3f;

        /// <summary>Fraction of vertical velocity retained when hover starts with downward momentum.</summary>
        public float initialYDampen = 0.4f;

        /// <summary>Upward speed added when a hover runs out of time or is ended by a stun or chimney flip.</summary>
        public float expireYBoost = 40f;

        /// <summary>Upward velocity impulse applied when hover is canceled by a second jump press.</summary>
        public float cancelYBoost = 90f;

        public AudioClip hoverClip;

        [JsonIgnore] private bool hasHovered;
        [JsonIgnore] private float hoverTime;
        [JsonIgnore] private int hoverFrame;
        [JsonIgnore] private AudioSource hoverAudio;

        private const int PresetAnimationFrameCount = 6;

        public BrondleFlyPassive()
        {
            animationRow = 7;
            animationColumn = 23;
            animationFrameCount = PresetAnimationFrameCount;
            frameRate = 0.033f;
        }

        private bool IsHovering => hoverTime > 0f && owner.health > 0 && owner.actionState == ActionState.Jumping;

        private void SetHovering(bool active)
        {
            if (active)
            {
                hoverTime = hoverDuration;
                if (hoverAudio != null && !hoverAudio.isPlaying)
                {
                    hoverAudio.Play();
                }
            }
            else
            {
                hoverTime = 0f;
                if (hoverAudio != null && hoverAudio.isPlaying)
                {
                    hoverAudio.Stop();
                }
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            if (IsRedundant)
            {
                return;
            }

            if (animationFrameCount == 0)
            {
                CustomBroInfo info = (owner as ICustomHero)?.Info;
                BMLogger.Warning(
                    $"Passive preset 'SethBrondle' has 'animationFrameCount' set to 0, which would leave the hover no frames to show, so {PresetAnimationFrameCount} is used instead",
                    mod: info?.Mod?.Name, bro: info?.name);
                animationFrameCount = PresetAnimationFrameCount;
            }

            hoverAudio = owner.gameObject.AddComponent<AudioSource>();
            hoverAudio.rolloffMode = AudioRolloffMode.Linear;
            hoverAudio.maxDistance = 500f;
            hoverAudio.minDistance = 128f;
            hoverAudio.clip = hoverClip;
            hoverAudio.playOnAwake = false;
            hoverAudio.dopplerLevel = 0.1f;
            hoverAudio.volume = 0.2f;
            hoverAudio.pitch = 0.7f;
            hoverAudio.spatialBlend = 0.5f;
            hoverAudio.loop = true;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BrondleFly sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BrondleFly;
            if (sourceBro == null)
            {
                return;
            }
            if (hoverClip == null)
            {
                hoverClip = sourceBro.hoverClip;
            }
        }

        /// <summary>A jump press during an airdash opens no hover.</summary>
        public override bool HandleAirJump()
        {
            if (owner.health <= 0 || owner.hasBeenCoverInAcid)
            {
                return base.HandleAirJump();
            }
            if (owner.wasButtonJump)
            {
                return base.HandleAirJump();
            }
            if (owner.actionState == ActionState.ClimbingLadder)
            {
                return base.HandleAirJump();
            }
            if (Time.time - hero.LastJumpTime <= 0.05f)
            {
                return base.HandleAirJump();
            }
            if (hero.CanAirdash && hero.AirdashTime > 0f)
            {
                return base.HandleAirJump();
            }

            if (!hasHovered)
            {
                hasHovered = true;
                SetHovering(true);
                if (owner.yI < 0f)
                {
                    owner.yI *= initialYDampen;
                }
                return false;
            }
            else if (hoverTime > 0f)
            {
                SetHovering(false);
                owner.yI += cancelYBoost;
                return false;
            }
            return false;
        }

        public override bool HandleApplyFallingGravity()
        {
            if (!IsHovering)
            {
                return base.HandleApplyFallingGravity();
            }
            owner.yI *= 1f - (hero.DeltaTime * yDampingRate);
            return false;
        }

        public override bool HandleAddSpeedLeft()
        {
            if (!IsHovering)
            {
                return base.HandleAddSpeedLeft();
            }
            owner.xI -= owner.speed * 1f * hero.DeltaTime;
            owner.xI *= 1f - (hero.DeltaTime * xDampingMoving);
            return false;
        }

        public override bool HandleAddSpeedRight()
        {
            if (!IsHovering)
            {
                return base.HandleAddSpeedRight();
            }
            owner.xI += owner.speed * 1f * hero.DeltaTime;
            owner.xI *= 1f - (hero.DeltaTime * xDampingMoving);
            return false;
        }

        public override void HandleAfterCalculateMovement()
        {
            if (IsHovering && !owner.left && !owner.right)
            {
                owner.xI *= 1f - (hero.DeltaTime * xDampingIdle);
            }
        }

        public override bool HandleAnimateActualJumpingFrames()
        {
            if (!IsHovering)
            {
                return base.HandleAnimateActualJumpingFrames();
            }
            AnimateHovering();
            return false;
        }

        public override bool HandleAnimateActualJumpingDuckingFrames()
        {
            if (!IsHovering)
            {
                return base.HandleAnimateActualJumpingDuckingFrames();
            }
            AnimateHovering();
            return false;
        }

        private void AnimateHovering()
        {
            hero.DeactivateGun();
            hoverFrame++;
            hero.FrameRate = frameRate;
            hero.Sprite.SetLowerLeftPixel((float)((animationColumn + (hoverFrame % animationFrameCount)) * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * animationRow));
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value)
            {
                if (hoverTime > 0f)
                {
                    SetHovering(false);
                }
                hasHovered = false;
            }
            return base.HandleWallDrag(value);
        }

        public override bool HandleIsOverLadder()
        {
            return !IsHovering;
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            SetHovering(false);
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleLand()
        {
            hasHovered = false;
            return base.HandleLand();
        }

        public override bool HandlePressHighFiveMelee(ref bool forceHighFive)
        {
            SetHovering(false);
            return base.HandlePressHighFiveMelee(ref forceHighFive);
        }

        /// <summary>An airdash in progress ends the hover.</summary>
        public override void Update()
        {
            if (hoverTime > 0f && hero.CanAirdash && hero.AirdashTime > 0f)
            {
                SetHovering(false);
            }
            if (hoverTime > 0f)
            {
                if (hero.ChimneyFlip || hero.StunTime > 0f)
                {
                    SetHovering(false);
                }
                hoverTime -= Time.deltaTime;
                if (hoverTime <= 0f)
                {
                    owner.yI += expireYBoost;
                    SetHovering(false);
                }
            }

            if (owner.actionState != ActionState.Jumping || hero.ChimneyFlip)
            {
                hasHovered = false;
                SetHovering(false);
            }

            if (hoverAudio != null && hoverAudio.isPlaying)
            {
                hoverAudio.pitch = 0.6f + (Mathf.Abs(owner.xI) / 150f);
            }
        }

        public override void Cleanup()
        {
            if (hoverAudio != null)
            {
                Object.Destroy(hoverAudio);
            }
        }
    }
}
