using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Bro Heart's sword-throw melee. `jumpingAnimationRow` and `jumpingAnimationColumn` draw only a throw started in the air until the bro lands. `attackOnFollowUpFrames` and
    /// `restartFrame` have no effect, and the other common fields drive only the bare-handed punch made while the sword is away. On a Bro Heart bro the throw is his own, so
    /// `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect there.
    /// </summary>
    [MeleePreset("BroHeart")]
    public class BroveHeartMelee : PunchMelee
    {
        protected override HeroType SourceBroType => HeroType.BroveHeart;

        /// <summary>
        /// Projectile the sword throw launches, one per throw at `throwSpeed`, or at `throwSpeedDown` and `throwSpeedDownY` while aiming down, so its `count`, `spread`, `speed`
        /// and `speedY` have no effect. It disarms the bro only when it is a sword, and has no effect on a Bro Heart bro, whose throw is his own.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            offsetX = 6f,
            offsetY = 15f
        };

        /// <summary>
        /// Sprite sheet row of the sword-throw animation, drawn only after an earlier melee ended without clearing its standing state, a throw started on the ground otherwise
        /// keeping the body's last cell. No effect on a Bro Heart bro, whose own class handles the throw.
        /// </summary>
        public int throwAnimationRow;

        /// <summary>
        /// Starting column of the sword-throw animation, drawn only after an earlier melee ended without clearing its standing state. No effect on a Bro Heart bro, whose own class
        /// handles the throw.
        /// </summary>
        public int throwAnimationColumn;

        /// <summary>
        /// Number of body sprite sheet columns the sword throw steps through, holding the last until `throwEndFrame` ends the throw. No effect on a Bro Heart bro, whose own class
        /// handles the throw.
        /// </summary>
        public int throwAnimationFrameCount;

        /// <summary>Seconds per frame of the sword-throw animation. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public float throwFrameRate;

        /// <summary>
        /// Frame of the bro's current animation above which a sword throw starts from frame 0, a throw pressed at or below it starting from the bro's current frame. No effect on a
        /// Bro Heart bro, whose own class handles the throw.
        /// </summary>
        public int throwRestartFrame;

        /// <summary>Frame at which the throw ends, disarming the bro if it threw a sword. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public int throwEndFrame;

        /// <summary>Gun sheet column the sword-throw hand frames start at. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public int throwGunColumn;

        /// <summary>Gun sheet row of the sword-throw hand frames. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public int throwGunRow;

        /// <summary>Frame the sword is released on. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public int throwFrame;

        /// <summary>Horizontal speed the sword is thrown at. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public float throwSpeed;

        /// <summary>Horizontal speed the sword is thrown at while aiming down. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public float throwSpeedDown;

        /// <summary>Vertical speed the sword is thrown at while aiming down. No effect on a Bro Heart bro, whose own class handles the throw.</summary>
        public float throwSpeedDownY;

        /// <summary>No effect on a Bro Heart bro, whose own class disarms it.</summary>
        public Material disarmedGunMaterial;

        /// <summary>Pixel size the gun sprite is resized to while disarmed. No effect on a Bro Heart bro, whose own class disarms it.</summary>
        public float disarmedGunSpriteSize = 32f;

        /// <summary>Offset the gun sprite is positioned at while disarmed. No effect on a Bro Heart bro, whose own class disarms it.</summary>
        public Vector2 disarmedGunSpriteOffset;

        private static readonly AccessTools.FieldRef<BroveHeart, bool> disarmedRef = AccessTools.FieldRefAccess<BroveHeart, bool>("disarmed");

        [JsonIgnore] private bool throwingSword;
        [JsonIgnore] private bool disarmed;

        [JsonIgnore] private Material armedGunMaterial;
        [JsonIgnore] private Vector2 armedGunSpriteSize;
        [JsonIgnore] private Vector2 armedGunPixelDimensions;

        [JsonIgnore] private BroBase.MeleeType vanillaCurrentMeleeType = BroBase.MeleeType.Knife;
        [JsonIgnore] private bool syncCurrentMeleeType;

        public BroveHeartMelee()
        {
            jumpingAnimationRow = 6;
            jumpingAnimationColumn = 17;
            throwAnimationRow = 1;
            throwAnimationColumn = 25;
            throwAnimationFrameCount = 7;
            throwFrameRate = 0.025f;
            throwRestartFrame = 3;
            throwEndFrame = 6;
            throwGunColumn = 9;
            throwGunRow = 0;
            throwFrame = 4;
            throwSpeed = 270f;
            throwSpeedDown = 50f;
            throwSpeedDownY = -25f;
            disarmedGunSpriteOffset = new Vector2(3f, 0f);
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            BroveHeart sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroveHeart;
            projectile.Initialize(owner, sourceBro != null ? sourceBro.swordPrefab : null);
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();

            BroveHeart sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroveHeart;
            if (sourceBro == null)
            {
                return;
            }

            if (disarmedGunMaterial == null)
            {
                disarmedGunMaterial = sourceBro.disarmedGunMaterial;
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (disarmed && owner != null && owner.gunSprite != null)
            {
                SetDisarmed(false);
            }
        }

        public override void Update()
        {
            base.Update();
            if (syncCurrentMeleeType)
            {
                vanillaCurrentMeleeType = hero.CurrentMeleeType;
                syncCurrentMeleeType = false;
            }
        }

        public override bool HandleSetGunPosition(ref float xOffset, ref float yOffset)
        {
            if (owner is BroveHeart)
            {
                return base.HandleSetGunPosition(ref xOffset, ref yOffset);
            }
            // Armed placement is left to the owner's own GunSpriteOffset instead of BroveHeart's armed offset.
            if (!GetDisarmed())
            {
                return base.HandleSetGunPosition(ref xOffset, ref yOffset);
            }
            owner.gunSprite.transform.localPosition = new Vector3(xOffset + disarmedGunSpriteOffset.x, yOffset + disarmedGunSpriteOffset.y, -1f);
            return false;
        }

        public override bool HandleStartMelee()
        {
            if (!hero.MeleeFromButton)
            {
                return base.HandleStartMelee();
            }
            if (hero.DoingMelee)
            {
                return false;
            }
            if (GetDisarmed())
            {
                syncCurrentMeleeType = true;
                return base.HandleStartMelee();
            }
            if (owner is BroveHeart)
            {
                return base.HandleStartMelee();
            }
            if (owner is Desperabro && owner.GetFieldValue<bool>("isSerenading"))
            {
                return base.HandleStartMelee();
            }
            if (owner is ScorpionBro && owner.GetFieldValue<bool>("isInScorpionMode") && (owner.IsHanging() || hero.WallDrag))
            {
                return false;
            }
            if ((hero.SpecialAbility != null && !hero.SpecialAbility.HandleStartMeleeAttack()) || (hero.MeleeAbility != null && !hero.MeleeAbility.HandleStartMeleeAttack()))
            {
                return false;
            }
            foreach (PassiveAbility passive in hero.Passives)
            {
                if (passive != null && !passive.HandleStartMeleeAttack())
                {
                    return false;
                }
            }
            hero.CurrentMeleeType = meleeType;
            hero.ClaimMelee();
            StartMelee();
            return false;
        }

        public override bool HandlesMeleeType(BroBase.MeleeType currentMeleeType, bool fromMeleeButton)
        {
            if (owner is BroveHeart && !GetDisarmed())
            {
                return false;
            }
            return base.HandlesMeleeType(currentMeleeType, fromMeleeButton);
        }

        public override void StartMelee()
        {
            if (GetDisarmed())
            {
                vanillaCurrentMeleeType = hero.CurrentMeleeType;
                syncCurrentMeleeType = false;
                base.StartMelee();
                return;
            }
            hero.ShowHighFiveAfterMeleeTimer = 0f;
            hero.DoingMelee = true;
            hero.MeleeHasHit = false;
            throwingSword = false;
            if (owner.frame > throwRestartFrame)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else if (hero.DoingMelee)
            {
                hero.MeleeFollowUp = true;
            }
            if (!owner.IsOnGround())
            {
                hero.JumpingMelee = true;
            }
        }

        public override void AnimateMelee()
        {
            if (GetDisarmed() && !throwingSword)
            {
                base.AnimateMelee();
                return;
            }
            owner.gunSprite.gameObject.SetActive(true);
            hero.SetSpriteOffset(0f, 0f);
            hero.RollingFrames = 0;
            if (owner.frame == 1)
            {
                owner.counter -= 0.0334f;
            }
            hero.SetGunSprite(throwGunColumn + owner.frame, throwGunRow);
            hero.FrameRate = throwFrameRate;
            if (hero.StandingMelee)
            {
                int num = throwAnimationColumn + Mathf.Clamp(owner.frame, 0, throwAnimationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(throwAnimationRow * hero.SpritePixelHeight));
            }
            else if (hero.JumpingMelee)
            {
                int num2 = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, throwAnimationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel((float)(num2 * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * jumpingAnimationRow));
            }
            else if (hero.DashingMelee)
            {
                int num3 = jumpingAnimationColumn + Mathf.Clamp(owner.frame, 0, throwAnimationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel((float)(num3 * hero.SpritePixelWidth), (float)(hero.SpritePixelHeight * jumpingAnimationRow));
                if (owner.frame == 4)
                {
                    owner.counter -= 0.0334f;
                }
                else if (owner.frame == 5)
                {
                    owner.counter -= 0.0334f;
                }
            }
            if (owner.frame == throwFrame)
            {
                if (owner.IsMine)
                {
                    float num4 = !owner.down ? throwSpeed : throwSpeedDown;
                    ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, owner.X + (owner.transform.localScale.x * projectile.offsetX),
                        owner.Y + projectile.offsetY, owner.transform.localScale.x * num4, !owner.down ? 0f : throwSpeedDownY, false, owner.playerNum, false, false, 0f);
                }
                throwingSword = true;
            }
            if (owner.frame >= throwEndFrame)
            {
                owner.frame = 0;
                if (throwingSword && projectile.basePrefab is BroveheartSword)
                {
                    SetDisarmed(true);
                }
                throwingSword = false;
                hero.CancelMelee();
            }
            if (owner.frame == 2 && hero.NearbyMook != null && hero.NearbyMook.CanBeThrown() && hero.HighFive)
            {
                hero.CancelMelee();
                hero.ThrowBackMook(hero.NearbyMook);
                hero.NearbyMook = null;
                throwingSword = false;
            }
        }

        public override void RunMeleeMovement()
        {
            if (vanillaCurrentMeleeType == BroBase.MeleeType.Knife)
            {
                RunKnifeMeleeMovement();
                return;
            }
            RunPunchMeleeMovement();
        }

        private bool GetDisarmed()
        {
            BroveHeart broveHeart = owner as BroveHeart;
            if (broveHeart != null)
            {
                return disarmedRef(broveHeart);
            }
            return disarmed;
        }

        internal void SetDisarmed(bool value)
        {
            if (value == GetDisarmed())
            {
                return;
            }

            BroveHeart broveHeart = owner as BroveHeart;
            Renderer gunRenderer = owner.gunSprite.GetComponent<Renderer>();
            if (value)
            {
                armedGunMaterial = broveHeart != null && broveHeart.defaultGunMaterial != null ? broveHeart.defaultGunMaterial : gunRenderer.material;
                armedGunSpriteSize = new Vector2(owner.gunSprite.width, owner.gunSprite.height);
                armedGunPixelDimensions = owner.gunSprite.pixelDimensions;

                if (disarmedGunMaterial != null)
                {
                    owner.gunSprite.SetMaterialAndRefresh(disarmedGunMaterial);
                }
                owner.gunSprite.SetSize(disarmedGunSpriteSize, disarmedGunSpriteSize);
                owner.gunSprite.SetLowerLeftPixel(0f, disarmedGunSpriteSize);
            }
            else
            {
                if (armedGunMaterial != null && (broveHeart != null || disarmedGunMaterial == null || ShowsSheet(gunRenderer.sharedMaterial, disarmedGunMaterial)))
                {
                    owner.gunSprite.SetMaterialAndRefresh(armedGunMaterial);
                }
                owner.gunSprite.SetSize(armedGunSpriteSize.x, armedGunSpriteSize.y);
                owner.gunSprite.SetLowerLeftPixel(0f, armedGunPixelDimensions.y);
            }
            int gunPixelWidth = value ? (int)disarmedGunSpriteSize : (int)armedGunPixelDimensions.x;
            int gunPixelHeight = value ? (int)disarmedGunSpriteSize : (int)armedGunPixelDimensions.y;
            owner.SetFieldValue("gunSpritePixelHeight", gunPixelHeight);
            owner.SetFieldValue("gunSpritePixelWidth", gunPixelWidth);
            owner.gunSprite.SetPixelDimensions(gunPixelWidth, gunPixelHeight);
            gunRenderer.material.SetColor("_TintColor", Color.gray);
            hero.SetGunSprite(0, 0);

            disarmed = value;
            if (broveHeart != null)
            {
                disarmedRef(broveHeart) = value;
            }
            owner.CallMethod("SetGunPosition", 0f, 0f);
        }
    }
}
