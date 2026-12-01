using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>
    /// Mr. Anderbro's airdash. It draws the game's airdash frames, so `animationColumn` and `animationFrameCount` have no effect, and `animationRow` and `frameRate` drive only
    /// the landing stamp.
    /// </summary>
    [PassivePreset("MrAnderbro")]
    [ConflictsWithPreset("BroLee", Scope = ConflictScope.ListedOnly)]
    public class NebroPassive : AirdashPassive
    {
        protected override HeroType SourceBroType => HeroType.Nebro;

        protected override bool IsOwnerRedundant(BroBase owner) => owner is Nebro;

        public NebroPassive()
        {
            airdashMaxTime = 0.3f;
            animationRow = 8;
            frameRate = 0.066f;
        }

        /// <summary>Damage dealt per tick during a horizontal airdash.</summary>
        public int horizontalDashDamage = 1;

        /// <summary>
        /// Damage dealt per tick during a downward airdash, and during an upward one only while ticks are left over from an earlier sideways or downward dash, which happens only
        /// when its frames ran longer than 1/30 of a second.
        /// </summary>
        public int verticalDashDamage = 3;

        /// <summary>Hit radius of the per-tick dash damage, in world units.</summary>
        public float dashDamageRange = 9f;

        public float airdashFadeRate = 0.05f;
        public float downSlamInvulnerabilityTime = 0.36f;

        /// <summary>When true, a downward airdash's landing plays a stamp from row `animationRow` at the stamp columns below.</summary>
        public bool enableStampAnimation = true;

        public int stampAnimationStartColumn = 6;
        public int stampAnimationFrameCount = 4;

        /// <summary>Frame the landing stamp ends on reaching, the last frame shown being the one before it, counting from -3 at the landing.</summary>
        public int stampAnimationEndFrame = 8;

        /// <summary>Longest the landing stamp shows, in seconds, ending sooner when it reaches frame `stampAnimationEndFrame`.</summary>
        public float stampDuration = 0.4f;

        /// <summary>Damage dealt to enemies within `blastKillRange` of the dash impact.</summary>
        public int blastDamage = 25;

        /// <summary>Radius of the dash impact blast, inside which enemies beyond `blastKillRange` are only knocked back.</summary>
        public float blastRange = 64f;

        /// <summary>Radius within which the dash impact blast damages enemies, up to `blastRange`.</summary>
        public float blastKillRange = 20f;

        /// <summary>Knockback force pushing enemies away from the dash impact's center.</summary>
        public float blastForce = 300f;

        /// <summary>Upward impulse added to the dash impact's knockback.</summary>
        public float blastYI = 240f;

        /// <summary>Diameter of the ground the dash impact damages, in world units.</summary>
        public float blastGroundRange = 25f;

        /// <summary>Damage applied to terrain at the dash-impact point.</summary>
        public int blastGroundDamage = 15;

        public AudioClip[] specialAttackSounds;

        /// <summary>Sounds played during the airdash charge-up.</summary>
        public AudioClip[] panicSounds;

        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private float specialAttackDashCounter;
        [JsonIgnore] private float airdashFadeCounter;
        [JsonIgnore] private float stampDelay;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Nebro sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Nebro;
            if (sourceBro == null)
            {
                return;
            }
            // CreateFaderTrailInstance reads owner.faderSpritePrefab. Rambro's is null.
            if (owner.faderSpritePrefab == null)
            {
                owner.faderSpritePrefab = sourceBro.faderSpritePrefab;
                assignedFaderSpritePrefab = true;
            }
            if (specialAttackSounds == null)
            {
                specialAttackSounds = sourceBro.soundHolder.specialAttackSounds.CloneArray();
            }
            if (panicSounds == null)
            {
                panicSounds = sourceBro.soundHolder.panic.CloneArray();
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (owner != null && assignedFaderSpritePrefab)
            {
                owner.faderSpritePrefab = null;
                assignedFaderSpritePrefab = false;
            }
        }

        public override bool HandlePressDashButton()
        {
            if (!hero.CanAirdash)
            {
                return base.HandlePressDashButton();
            }
            bool wasdash = hero.WasDashButton;
            if (wasdash)
            {
                return base.HandlePressDashButton();
            }

            if (owner.up && hero.CanAirDash(DirectionEnum.Up)) { hero.Airdash(true); }
            else if (owner.right && hero.CanAirDash(DirectionEnum.Right)) { hero.Airdash(true); }
            else if (owner.left && hero.CanAirDash(DirectionEnum.Left)) { hero.Airdash(true); }
            else if (owner.down && hero.CanAirDash(DirectionEnum.Down)) { hero.Airdash(true); }
            return base.HandlePressDashButton();
        }

        public override bool HandleJump(bool wallJump)
        {
            if (hero.HoldingHighFive && hero.AirdashUpAvailable)
            {
                owner.up = true;
                hero.Airdash(true);
                return false;
            }
            return base.HandleJump(wallJump);
        }

        public override void HandleAfterRunLeftAirDash()
        {
            TickDashDamage();
            TickFaderTrail();
        }

        public override void HandleAfterRunRightAirDash()
        {
            TickDashDamage();
            TickFaderTrail();
        }

        public override bool HandleRunUpwardDash()
        {
            if (specialAttackDashCounter > 0f)
            {
                specialAttackDashCounter -= 0.0333f;
                Map.HitUnits(owner, owner, PlayerNum, verticalDashDamage, DamageType.Crush, dashDamageRange, X, Y + 8f, 0f, 200f, true, true);
            }
            return base.HandleRunUpwardDash();
        }

        public override void HandleAfterRunUpwardDash()
        {
            airdashFadeCounter += Time.deltaTime;
            if (airdashFadeCounter > airdashFadeRate)
            {
                airdashFadeCounter -= airdashFadeRate;
                hero.CreateFaderTrailInstance();
            }
        }

        public override bool HandlePlayAidDashSound()
        {
            if (specialAttackSounds == null || specialAttackSounds.Length == 0)
            {
                return base.HandlePlayAidDashSound();
            }
            Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, 1f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            return false;
        }

        public override bool HandlePlayAirDashChargeUpSound()
        {
            if (panicSounds == null || panicSounds.Length == 0)
            {
                return base.HandlePlayAirDashChargeUpSound();
            }
            Sound.GetInstance().PlaySoundEffectAt(panicSounds, 0.6f, owner.transform.position, 1f, true, false, false, 0f);
            return false;
        }

        public override void HandleAfterRunDownwardDash()
        {
            specialAttackDashCounter += hero.DeltaTime;
            if (specialAttackDashCounter > 0f)
            {
                specialAttackDashCounter -= 0.0333f;
                Map.HitUnits(owner, owner, PlayerNum, verticalDashDamage, DamageType.Crush, dashDamageRange, X, Y - 5f, 0f, 200f, true, true);
            }
            if (owner.yI < -100f)
            {
                airdashFadeCounter += Time.deltaTime;
                if (airdashFadeCounter > airdashFadeRate)
                {
                    airdashFadeCounter -= airdashFadeRate;
                    hero.CreateFaderTrailInstance();
                }
                if (Y < owner.groundHeight + 30f)
                {
                    hero.SetInvulnerable(0.35f, false, false);
                }
            }
        }

        public override bool HandleHitRightWall()
        {
            float airdashTime = hero.AirdashTime;
            DirectionEnum airdashDirection = hero.AirdashDirection;
            if (airdashTime > 0f && airdashDirection == DirectionEnum.Right)
            {
                MakeDashBlast(X + 7f, Y + 5f, true);
                owner.xIBlast = -100f;
                owner.yI += 50f;
                hero.AirdashDirection = DirectionEnum.Any;
                hero.AirdashTime = 0f;
                return false;
            }
            return base.HandleHitRightWall();
        }

        public override bool HandleHitLeftWall()
        {
            float airdashTime = hero.AirdashTime;
            DirectionEnum airdashDirection = hero.AirdashDirection;
            if (airdashTime > 0f && airdashDirection == DirectionEnum.Left)
            {
                MakeDashBlast(X - 7f, Y + 5f, true);
                owner.xIBlast = 100f;
                owner.yI += 50f;
                hero.AirdashDirection = DirectionEnum.Any;
                hero.AirdashTime = 0f;
                return false;
            }
            return base.HandleHitLeftWall();
        }

        public override bool HandleHitCeiling()
        {
            float airdashTime = hero.AirdashTime;
            DirectionEnum airdashDirection = hero.AirdashDirection;
            if (airdashTime > 0f && airdashDirection == DirectionEnum.Up)
            {
                MakeDashBlast(X, Y + owner.headHeight + 5f, false);
                hero.AirdashTime = 0f;
            }
            return base.HandleHitCeiling();
        }

        public override bool HandleLand()
        {
            hero.SetAirdashAvailable();

            float airdashTime = hero.AirdashTime;
            DirectionEnum airdashDirection = hero.AirdashDirection;
            if (airdashTime > 0f && airdashDirection == DirectionEnum.Down)
            {
                MakeDashBlast(X, owner.groundHeight, true);
                float groundHeightGround = owner.GetGroundHeightGround();
                if (Mathf.Abs(groundHeightGround - Y) < 24f)
                {
                    owner.Y = groundHeightGround;
                    owner.groundHeight = groundHeightGround;
                }
                if (enableStampAnimation)
                {
                    stampDelay = stampDuration;
                    owner.frame = -3;
                }
                hero.SetInvulnerable(downSlamInvulnerabilityTime, false, false);
            }
            return base.HandleLand();
        }

        public override bool HandleAnimateIdle()
        {
            if (!enableStampAnimation || stampDelay <= 0f)
            {
                return base.HandleAnimateIdle();
            }
            hero.DeactivateGun();
            hero.FrameRate = frameRate;
            hero.Sprite.SetLowerLeftPixel((float)((stampAnimationStartColumn + Mathf.Clamp(owner.frame, 0, stampAnimationFrameCount - 1)) * hero.SpritePixelWidth),
                (float)(hero.SpritePixelHeight * animationRow));
            if (owner.frame >= stampAnimationEndFrame - 1)
            {
                stampDelay = 0f;
            }
            return false;
        }

        public override void Update()
        {
            if (stampDelay > 0f)
            {
                stampDelay -= hero.DeltaTime;
            }
        }

        private void TickDashDamage()
        {
            specialAttackDashCounter += hero.DeltaTime;
            if (specialAttackDashCounter > 0f)
            {
                specialAttackDashCounter -= 0.0333f;
                Map.HitUnits(owner, owner, PlayerNum, horizontalDashDamage, DamageType.Crush, dashDamageRange, X, Y, owner.xI * 0.3f, 500f + (Random.value * 200f), true, true);
            }
        }

        private void TickFaderTrail()
        {
            if (hero.AirDashDelay > 0f)
            {
                return;
            }
            airdashFadeCounter += Time.deltaTime;
            if (airdashFadeCounter > airdashFadeRate)
            {
                airdashFadeCounter -= airdashFadeRate;
                hero.CreateFaderTrailInstance();
            }
        }

        private void MakeDashBlast(float xPoint, float yPoint, bool groundWave)
        {
            Map.ExplodeUnits(owner, blastDamage, DamageType.Crush, blastRange, blastKillRange, xPoint, yPoint, blastForce, blastYI, PlayerNum, false, false, true);
            MapController.DamageGround(owner, blastGroundDamage, DamageType.Explosion, blastGroundRange, xPoint, yPoint, null, false);
            EffectsController.CreateWhiteFlashPop(xPoint, yPoint);
            if (groundWave)
            {
                EffectsController.CreateGroundWave(xPoint, yPoint + 1f, 80f);
                Map.ShakeTrees(X, Y, 64f, 32f, 64f);
            }
            Map.DisturbWildLife(X, Y, 48f, PlayerNum);
        }
    }
}
