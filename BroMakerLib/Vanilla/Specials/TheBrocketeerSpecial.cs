using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Passives;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// The Brocketeer's dive-bomb special. It acts on press without an animation, so `animationRow`, `animationColumn`, `animationFrameCount`, `frameRate`, `triggerFrame`,
    /// `instantUse`, `blockMovement` and `deactivateGun` have no effect. With a Bro Lee airdash passive attached, the dive's fast fall draws that passive's `downDashColumn` on
    /// its `animationRow` unless its `enableCustomAirdashAnimation` is false.
    /// </summary>
    [SpecialPreset("Brocketeer")]
    public class TheBrocketeerSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.TheBrocketeer;

        public TheBrocketeerSpecial()
        {
            stampAnimationRow = 8;
            stampAnimationStartColumn = 6;
            stampAnimationFrameCount = 4;
            stampAnimationEndFrame = 8;
            stampFrameRate = 0.09f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TheBrocketeer sourceBro = HeroController.GetHeroPrefab(SourceBroType) as TheBrocketeer;
            if (sourceBro == null)
            {
                return;
            }
            if (special2Sounds == null)
            {
                special2Sounds = sourceBro.soundHolder.special2Sounds.CloneArray();
            }
            if (jetpackLiftSound == null)
            {
                jetpackLiftSound = sourceBro.jetpackLiftSound;
            }
            if (jetpackDiveSound == null)
            {
                jetpackDiveSound = sourceBro.jetpackDiveSound;
            }
            jetpackDownDirection = sourceBro.jetpackDownDirection;
        }

        public float downSlamInvulnerabilityTime = 0.33f;

        /// <summary>
        /// Damage dealt to enemies within `blastKillRange` of the dive impact. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own
        /// blast at a wall.
        /// </summary>
        public int blastDamage = 25;

        /// <summary>
        /// Radius of the dive impact blast, inside which enemies beyond `blastKillRange` are only knocked back. On a `Brocketeer` bro it applies only to a dive ending on the
        /// ground, since the game makes its own blast at a wall.
        /// </summary>
        public float blastRange = 80f;

        /// <summary>
        /// Radius within which the dive impact blast damages enemies, up to `blastRange`. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game
        /// makes its own blast at a wall.
        /// </summary>
        public float blastKillRange = 30f;

        /// <summary>
        /// Knockback force pushing enemies away from the dive impact's center. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own
        /// blast at a wall.
        /// </summary>
        public float blastForce = 300f;

        /// <summary>
        /// Upward impulse added to the dive impact's knockback. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own blast at a wall.
        /// </summary>
        public float blastYI = 380f;

        /// <summary>
        /// Damage dealt to ground tiles on dive impact. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own blast at a wall.
        /// </summary>
        public int blastGroundDamage = 15;

        /// <summary>
        /// Diameter of the ground the dive impact damages, in world units. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own blast
        /// at a wall.
        /// </summary>
        public float blastGroundRange = 36f;

        /// <summary>Damage per hit dealt to enemies the bro touches through the whole dive, hang included.</summary>
        public float dashDamage = 2;

        /// <summary>Seconds between the dive's damage ticks.</summary>
        public float dashDamageRate = 0.025f;

        /// <summary>Radius of each of the dive's damage checks, in world units.</summary>
        public float dashDamageRange = 9f;

        /// <summary>Maximum seconds spent in the suspended-hang phase before automatically committing to the dive.</summary>
        public float suspendedAirdashDelayTime = 0.45f;

        /// <summary>Sounds of the dive impact. On a `Brocketeer` bro they play only for a dive ending on the ground, since the game makes its own blast at a wall.</summary>
        public AudioClip[] special2Sounds;

        /// <summary>When true, plays the stamp landing animation after a ground impact.</summary>
        public bool enableStampAnimation = true;

        public int stampAnimationRow;
        public int stampAnimationStartColumn;
        public int stampAnimationFrameCount;

        /// <summary>
        /// Frame the landing stamp ends on reaching, the last frame shown being the one before it, counting from -3 at the landing, though it ends 0.6 seconds after the landing at
        /// the latest.
        /// </summary>
        public int stampAnimationEndFrame;

        /// <summary>Seconds per frame of the landing stamp.</summary>
        public float stampFrameRate;

        /// <summary>
        /// Volume of the dive's impact sound. On a `Brocketeer` bro it applies only to a dive ending on the ground, since the game makes its own blast at a wall.
        /// </summary>
        public float dashBlastSoundVolume = 0.5f;

        /// <summary>Volume of `specialAttackSounds`, played when the special's own dive commits.</summary>
        public float airdashSoundVolume = 0.5f;

        public AudioClip jetpackLiftSound;
        public AudioClip jetpackDiveSound;

        /// <summary>With the `Brocketeer` passive attached, the passive's `jetpackSideDirection` applies instead.</summary>
        public Vector3 jetpackSideDirection = new Vector3(160f, -330f, 0f);

        [JsonIgnore] private float stampDelay;
        [JsonIgnore] private DirectionEnum downwardDashDirection;
        [JsonIgnore] public float suspendedAirdashDelay;
        [JsonIgnore] private float jetPackFlameCounter;
        [JsonIgnore] private float specialAttackDashCounter;
        [JsonIgnore] private Vector3 lastFlamePos;
        [JsonIgnore] private AudioSource ownedDiveAudio;
        [JsonIgnore] private bool isDiving;
        [JsonIgnore] private bool landingFromDive;
        [JsonIgnore] private bool ownerCouldAirdash;
        [JsonIgnore] private bool ownerAirdashRecorded;
        [JsonIgnore] private Vector3 currentJetpackDirection;
        [JsonIgnore] private Vector3 jetpackDownDirection = new Vector3(0f, -370f, 0f);

        private static readonly AccessTools.FieldRef<TheBrocketeer, AudioSource> jetpackAudioRef = AccessTools.FieldRefAccess<TheBrocketeer, AudioSource>("jetpackAudio");
        private static readonly AccessTools.FieldRef<TheBrocketeer, float> suspendedAirdashDelayRef = AccessTools.FieldRefAccess<TheBrocketeer, float>("suspendedAirdashDelay");

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            currentJetpackDirection = jetpackDownDirection;
        }

        public override bool HandleUpdate()
        {
            if (!ownerAirdashRecorded)
            {
                ownerCouldAirdash = hero.CanAirdash;
                hero.CanAirdash = true;
                ownerAirdashRecorded = true;
            }
            return base.HandleUpdate();
        }

        private AudioSource DiveAudio
        {
            get
            {
                TheBrocketeerPassive brocketeerPassive = hero != null ? hero.GetPassive<TheBrocketeerPassive>() : null;
                if (brocketeerPassive != null && brocketeerPassive.jetpackAudio != null)
                {
                    if (ownedDiveAudio != null)
                    {
                        Object.Destroy(ownedDiveAudio);
                        ownedDiveAudio = null;
                    }
                    return brocketeerPassive.jetpackAudio;
                }
                if (owner is TheBrocketeer)
                {
                    AudioSource nativeAudio = jetpackAudioRef((TheBrocketeer)owner);
                    if (nativeAudio != null)
                    {
                        return nativeAudio;
                    }
                }
                if (ownedDiveAudio == null && owner != null)
                {
                    ownedDiveAudio = owner.gameObject.AddComponent<AudioSource>();
                    ownedDiveAudio.rolloffMode = AudioRolloffMode.Linear;
                    ownedDiveAudio.minDistance = 350f;
                    ownedDiveAudio.maxDistance = 500f;
                    ownedDiveAudio.spatialBlend = 1f;
                    ownedDiveAudio.volume = 0.13f;
                    ownedDiveAudio.dopplerLevel = 0f;
                    ownedDiveAudio.pitch = 1f;
                    ownedDiveAudio.loop = true;
                    ownedDiveAudio.playOnAwake = false;
                    ownedDiveAudio.Stop();
                }
                return ownedDiveAudio;
            }
        }

        // A bro that airdashes on its own can be in a down dash this special didn't start.
        private bool OwnsCurrentDash => isDiving && hero.AirdashDirection == DirectionEnum.Down;

        public override void PressSpecial()
        {
            if (owner.health <= 0)
            {
                return;
            }

            float airdashTime = hero.AirdashTime;
            DirectionEnum airdashDirection = hero.AirdashDirection;
            if (owner.SpecialAmmo > 0 && (airdashTime <= 0f || airdashDirection == DirectionEnum.Any))
            {
                owner.SpecialAmmo--;
                bool onGround = owner.IsOnGround();
                // The Brocketeer's own airdashMaxTime times 5, fixed so a host with a shorter airdash doesn't run out of dive mid-air.
                hero.AirdashTime = 2.5f;
                hero.AirdashDirection = DirectionEnum.Down;
                owner.yI = owner.jumpForce * 0.8f;
                owner.xI = 0f;
                owner.SetFieldValue("airdashDownAvailable", false);
                owner.actionState = ActionState.Jumping;
                isDiving = true;
                hero.JumpTime = 0f;

                downwardDashDirection = owner.transform.localScale.x > 0f ? DirectionEnum.Right : DirectionEnum.Left;

                suspendedAirdashDelay = Mathf.Max(suspendedAirdashDelayTime, Mathf.Epsilon);
                if (owner is TheBrocketeer)
                {
                    suspendedAirdashDelayRef((TheBrocketeer)owner) = suspendedAirdashDelay;
                }
                jetPackFlameCounter = 0f;
                AudioSource liftAudio = DiveAudio;
                if (liftAudio != null)
                {
                    if (liftAudio.clip != jetpackLiftSound)
                    {
                        liftAudio.clip = jetpackLiftSound;
                    }
                    if (!liftAudio.isPlaying)
                    {
                        liftAudio.Play();
                    }
                }
                if (onGround)
                {
                    owner.yI = 300f;
                    TheBrocketeerPassive brocketeerPassive = hero.GetPassive<TheBrocketeerPassive>();
                    if (brocketeerPassive != null)
                    {
                        brocketeerPassive.BlastOff();
                    }
                    else
                    {
                        owner.CallMethod("CreateBlastOffFlames", Y);
                        owner.yI += 100f;
                        TheBrocketeer nativeBrocketeer = owner as TheBrocketeer;
                        if (nativeBrocketeer != null)
                        {
                            nativeBrocketeer.SetFieldValue("hoverSinCounter", nativeBrocketeer.hoverSinStart);
                            nativeBrocketeer.SetFieldValue("hoverTime", nativeBrocketeer.hoverDuration);
                        }
                        AudioSource diveAudio = DiveAudio;
                        if (diveAudio != null)
                        {
                            diveAudio.pitch = 1f;
                            diveAudio.volume = 0.13f;
                        }
                    }
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }

        public override bool HandleJump(bool wallJump)
        {
            if (hero.GetPassive<TheBrocketeerPassive>() != null)
            {
                return base.HandleJump(wallJump);
            }
            if (owner.left)
            {
                currentJetpackDirection = jetpackSideDirection;
            }
            else if (owner.right)
            {
                currentJetpackDirection = new Vector3(jetpackSideDirection.x * -1f, jetpackSideDirection.y, 0f);
            }
            return base.HandleJump(wallJump);
        }

        public override bool HandleGetGroundLayer(ref int result)
        {
            if (owner.health > 0 && hero.AirdashTime > 0f && OwnsCurrentDash)
            {
                result = hero.GroundLayer;
                return false;
            }
            return base.HandleGetGroundLayer(ref result);
        }

        public override bool HandleCanAirDash(DirectionEnum direction, ref bool result)
        {
            // Clamp to Down only when this special granted the airdash.
            if (ownerAirdashRecorded && !ownerCouldAirdash && direction != DirectionEnum.Down && hero.GetPassive<AirdashPassive>() == null)
            {
                result = false;
                return false;
            }
            return base.HandleCanAirDash(direction, ref result);
        }

        public override bool HandlePlayAidDashSound()
        {
            if (!OwnsCurrentDash)
            {
                return base.HandlePlayAidDashSound();
            }
            Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, airdashSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            return false;
        }

        public override bool HandlePlayAirDashChargeUpSound()
        {
            return !OwnsCurrentDash;
        }

        /// <summary>On a `BroctorDeath`, `BroLee` or `TheBrode` bro, a fire press ends the dive.</summary>
        public override bool HandleStartFiring()
        {
            if (OwnsCurrentDash && owner is BrocSnipes)
            {
                EndDive();
                suspendedAirdashDelay = 0f;
                AudioSource diveAudio = DiveAudio;
                if (diveAudio != null)
                {
                    diveAudio.volume = 0.13f;
                }
            }
            return base.HandleStartFiring();
        }

        public override bool HandleRunDownwardDash()
        {
            // Only take over a dive launched via PressSpecial; any other down airdash would get dive physics without spending SpecialAmmo.
            if (!OwnsCurrentDash)
            {
                return base.HandleRunDownwardDash();
            }

            if (owner.yI > -50f && suspendedAirdashDelay > 0f)
            {
                owner.yI = Mathf.Clamp(owner.yI - (1500f * hero.DeltaTime) + (Mathf.Clamp(owner.yI, -1000f, 18f) * 20f * hero.DeltaTime), owner.maxFallSpeed * 1.25f, 350f);
                if (owner.yI > -50f)
                {
                    suspendedAirdashDelay -= hero.DeltaTime;
                }
                if (owner.yI <= -50f || suspendedAirdashDelay <= 0f)
                {
                    owner.yI = -50f;
                    HandlePlayAidDashSound();
                    suspendedAirdashDelay = 0f;
                    EffectsController.CreateAirDashPoofEffect(X, Y + 8f, new Vector3(0f, 100f, 0f));
                    downwardDashDirection = owner.transform.localScale.x > 0f ? DirectionEnum.Right : DirectionEnum.Left;
                    hero.ChangeFrame();
                    AudioSource chargeAudio = DiveAudio;
                    if (chargeAudio != null)
                    {
                        if (chargeAudio.clip != jetpackDiveSound)
                        {
                            chargeAudio.clip = jetpackDiveSound;
                        }
                        if (!chargeAudio.isPlaying)
                        {
                            chargeAudio.Play();
                        }
                        chargeAudio.pitch = 0.4f;
                        chargeAudio.volume = 0.25f;
                    }
                }
                if (owner is TheBrocketeer)
                {
                    suspendedAirdashDelayRef((TheBrocketeer)owner) = suspendedAirdashDelay;
                }
                if (!owner.buttonJump || !(owner is TheBrocketeer || hero.GetPassive<TheBrocketeerPassive>() != null))
                {
                    jetPackFlameCounter += hero.DeltaTime;
                    if (jetPackFlameCounter > 0.0225f)
                    {
                        jetPackFlameCounter -= 0.02f;
                        TheBrocketeerPassive brocketeerPassive = hero.GetPassive<TheBrocketeerPassive>();
                        hero.CreateJetpackFlames(brocketeerPassive != null ? brocketeerPassive.currentJetpackDirection : currentJetpackDirection);
                    }
                }
                lastFlamePos = new Vector3(X, Y, 0f);
                AudioSource diveAudio = DiveAudio;
                if (diveAudio != null)
                {
                    diveAudio.pitch = Mathf.Lerp(diveAudio.pitch, 1.2f, hero.DeltaTime * 3f);
                }
            }
            else
            {
                owner.yI = Mathf.Clamp(owner.yI - (1500f * hero.DeltaTime) + (Mathf.Clamp(owner.yI, -1000f, 18f) * 20f * hero.DeltaTime), owner.maxFallSpeed * 1.25f, 300f);
                if (downwardDashDirection == DirectionEnum.Left)
                {
                    owner.xI = -Mathf.Abs(owner.yI);
                }
                else if (downwardDashDirection == DirectionEnum.Right)
                {
                    owner.xI = Mathf.Abs(owner.yI);
                }

                jetPackFlameCounter += hero.DeltaTime;
                if (jetPackFlameCounter > 0.0225f)
                {
                    jetPackFlameCounter -= 0.025f;
                    Vector3 currentPos = new Vector3(X, Y, 0f);
                    Vector3 diff = currentPos - lastFlamePos;
                    float magnitude = diff.magnitude;
                    Vector3 step = diff / magnitude;
                    int i = 0;
                    while (i < Mathf.Min(magnitude / 2f, 50f))
                    {
                        lastFlamePos += step * 2f;
                        EffectsController.CreatePlumeParticle(lastFlamePos.x + (2.5f * owner.transform.localScale.x) - (owner.transform.localScale.x * 4f), lastFlamePos.y + 15f,
                            4f, 4f, owner.xI * 0.05f, owner.yI * 0.05f, 0.4f, 1.3f);
                        EffectsController.CreatePlumeParticle(lastFlamePos.x - (2.5f * owner.transform.localScale.x) - (owner.transform.localScale.x * 4f), lastFlamePos.y + 10f,
                            4f, 4f, owner.xI * 0.05f, owner.yI * 0.05f, 0.4f, 1.3f);
                        i++;
                    }
                }
                AudioSource diveAudio = DiveAudio;
                if (diveAudio != null)
                {
                    diveAudio.pitch = Mathf.Lerp(diveAudio.pitch, 3f, hero.DeltaTime * 5f);
                }
            }

            specialAttackDashCounter += hero.DeltaTime;
            if (specialAttackDashCounter > 0f)
            {
                specialAttackDashCounter -= dashDamageRate;
                Map.HitUnits(owner, owner, PlayerNum, (int)dashDamage, DamageType.Crush, dashDamageRange, X, Y, owner.xI * 0.3f, 150f + (Random.value * 70f), true, true);
            }
            if (owner.yI < -100f && Y < owner.groundHeight + 30f)
            {
                hero.SetInvulnerable(0.35f, false, false);
            }
            return false;
        }

        private void EndDive()
        {
            isDiving = false;
            hero.AirdashDirection = DirectionEnum.Any;
            downwardDashDirection = DirectionEnum.None;
            hero.AirdashTime = 0f;
        }

        private void MakeDashBlast(float xPoint, float yPoint, bool groundWave)
        {
            owner.SetFieldValue("airDashJumpGrace", 0.15f);
            Map.ExplodeUnits(owner, blastDamage, DamageType.Explosion, blastRange, blastKillRange, xPoint, yPoint, blastForce, blastYI, PlayerNum, false, false, true);
            MapController.DamageGround(owner, blastGroundDamage, DamageType.Explosion, blastGroundRange, xPoint, yPoint, null, false);
            EffectsController.CreateWhiteFlashPop(xPoint, yPoint);
            SortOfFollow.Shake(0.9f);
            Sound.GetInstance().PlaySoundEffectAt(special2Sounds, dashBlastSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            if (groundWave)
            {
                EffectsController.CreateGroundWave(xPoint, yPoint + 1f, 80f);
                Map.ShakeTrees(X, Y, 120f, 40f, 90f);
            }
            Map.DisturbWildLife(X, Y, 48f, PlayerNum);
            hero.RollingFrames = 0;
            AudioSource diveAudio = DiveAudio;
            if (diveAudio != null)
            {
                diveAudio.volume = 0.13f;
            }
        }

        public override void HandleAfterHitRightWall()
        {
            if (hero.AirdashTime > 0f && OwnsCurrentDash && owner.transform.localScale.x > 0f)
            {
                MakeDashBlast(X + 7f, Y + 5f, true);
                owner.xIBlast = -100f;
                owner.yI += 50f;
                EndDive();
                if (hero.PressedJumpInAirSoJumpIfTouchGroundGrace > 0f)
                {
                    hero.Jump(false);
                }
            }
        }

        public override void HandleAfterHitLeftWall()
        {
            if (hero.AirdashTime > 0f && OwnsCurrentDash && owner.transform.localScale.x < 0f)
            {
                MakeDashBlast(X - 7f, Y + 5f, true);
                owner.xIBlast = 100f;
                owner.yI += 50f;
                EndDive();
                if (hero.PressedJumpInAirSoJumpIfTouchGroundGrace > 0f)
                {
                    hero.Jump(false);
                }
            }
        }

        public override bool HandleAnimateIdle()
        {
            if (enableStampAnimation && stampDelay > 0f)
            {
                hero.DeactivateGun();
                hero.FrameRate = stampFrameRate;
                hero.Sprite.SetLowerLeftPixel((float)((stampAnimationStartColumn + Mathf.Clamp(owner.frame, 0, stampAnimationFrameCount - 1)) * hero.SpritePixelWidth),
                    (float)(hero.SpritePixelHeight * stampAnimationRow));
                if (owner.frame >= stampAnimationEndFrame - 1)
                {
                    stampDelay = 0f;
                }
                return false;
            }
            return base.HandleAnimateIdle();
        }

        public override void Update()
        {
            stampDelay -= hero.DeltaTime;

            if (owner.health <= 0)
            {
                if (ownedDiveAudio != null && ownedDiveAudio.isPlaying)
                {
                    ownedDiveAudio.Stop();
                }
                return;
            }

            if (isDiving && (hero.AirdashTime <= 0f || hero.AirdashDirection != DirectionEnum.Down))
            {
                isDiving = false;
            }

            if (!isDiving && ownedDiveAudio != null && ownedDiveAudio.isPlaying)
            {
                ownedDiveAudio.Stop();
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            isDiving = false;
            if (ownedDiveAudio != null && ownedDiveAudio.isPlaying)
            {
                ownedDiveAudio.Stop();
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleLand()
        {
            landingFromDive = hero.AirdashTime > 0f && OwnsCurrentDash;
            if (landingFromDive)
            {
                MakeDashBlast(X, owner.groundHeight + 9f, true);
                float groundHeightGround = owner.GetGroundHeightGround();
                if (Mathf.Abs(groundHeightGround - Y) < 24f)
                {
                    owner.Y = groundHeightGround;
                    owner.groundHeight = groundHeightGround;
                }
                if (hero.PressedJumpInAirSoJumpIfTouchGroundGrace <= 0f)
                {
                    if (enableStampAnimation)
                    {
                        stampDelay = 0.6f;
                        owner.frame = -3;
                    }
                    owner.yI = 0f;
                }
                hero.SetInvulnerable(downSlamInvulnerabilityTime, false, false);
                EndDive();
                owner.xI = 0f;
                owner.xIBlast = 0f;
            }
            return base.HandleLand();
        }

        public override void HandleAfterLand()
        {
            if (landingFromDive && hero.GetPassive<TheBrocketeerPassive>() == null && hero.PressedJumpInAirSoJumpIfTouchGroundGrace > 0f && owner.yI <= 0f)
            {
                hero.Jump(true);
            }
            jetPackFlameCounter = 0f;
        }

        public override void Cleanup()
        {
            if (ownerAirdashRecorded)
            {
                if (hero.GetPassive<AirdashPassive>() == null)
                {
                    hero.CanAirdash = ownerCouldAirdash;
                }
                ownerAirdashRecorded = false;
            }
            if (ownedDiveAudio != null)
            {
                Object.Destroy(ownedDiveAudio);
            }
        }
    }
}
