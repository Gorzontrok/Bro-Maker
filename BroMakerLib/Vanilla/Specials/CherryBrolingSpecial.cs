using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Melees;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Cherry Broling's rocket-jump special. The animation fields drive the somersault after the jump, and `triggerFrame`, `instantUse`, `blockMovement` and `deactivateGun`
    /// have no effect.
    /// </summary>
    [SpecialPreset("CherryBroling")]
    public class CherryBrolingSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.CherryBroling;

        /// <summary>
        /// Rocket fired by the special, whose speed comes from the ducking speed and fire direction fields instead of `speed` and `speedY`, with `offsetX`/`offsetY` applying only
        /// to the ducking rocket.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            offsetX = 10f,
            offsetY = 6f
        };

        /// <summary>Horizontal rocket speed when fired while ducking on the ground.</summary>
        public float duckingSpeedX = 400f;

        /// <summary>Horizontal blast-back applied to the bro when firing the ducking rocket.</summary>
        public float duckingRecoilX = 60f;

        public Vector3 fireLeftDirection = new Vector3(-160f, -330f, 0f);
        public Vector3 fireDownDirection = new Vector3(0f, -370f, 0f);
        public Vector3 fireRightDirection = new Vector3(160f, -330f, 0f);

        /// <summary>Seconds after a knock during which `hoverFireRateBonus` applies. No effect on a `CherryBroling` bro, whose own class handles knocks.</summary>
        public float knockHoverTime = 1f;

        /// <summary>
        /// Fraction faster the bro's primary-fire timers run for `knockHoverTime` seconds after a knock. On a `CherryBroling` bro it applies only to the fire delay during the
        /// somersault, within the second after a knock that its own class times.
        /// </summary>
        public float hoverFireRateBonus = 0.2f;

        /// <summary>Limit applied to the bro's horizontal speed and blast after a knock. No effect on a `CherryBroling` bro, whose own class handles knocks.</summary>
        public float knockSpeedClamp = 200f;

        /// <summary>Lowest vertical speed a knock can leave the bro at. No effect on a `CherryBroling` bro, whose own class handles knocks.</summary>
        public float knockMinYSpeed = -20000f;

        /// <summary>Highest vertical speed a knock can leave the bro at. No effect on a `CherryBroling` bro, whose own class handles knocks.</summary>
        public float knockMaxYSpeed = 400f;

        internal static readonly AccessTools.FieldRef<CherryBroling, bool> somersaultingRef = AccessTools.FieldRefAccess<CherryBroling, bool>("somersaulting");
        internal static readonly AccessTools.FieldRef<CherryBroling, float> hoverTimeRef = AccessTools.FieldRefAccess<CherryBroling, float>("hoverTime");

        [JsonIgnore] private bool somersaulting;
        [JsonIgnore] private int somersaultFrame;
        [JsonIgnore] private bool ownerIsCherryBroling;
        [JsonIgnore] private float hoverTime;
        [JsonIgnore] private bool deltaTimeScaled;
        [JsonIgnore] private float unscaledDeltaTime;
        [JsonIgnore] private float knockStartXI;
        [JsonIgnore] private float knockStartXIBlast;
        [JsonIgnore] private float knockStartYI;

        public CherryBrolingSpecial()
        {
            animationRow = 8;
            animationColumn = 0;
            animationFrameCount = 11;
            frameRate = 0.04f;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerIsCherryBroling = owner is CherryBroling;
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            CherryBroling cherry = sourceBro as CherryBroling;
            projectile.Initialize(owner, cherry != null ? cherry.rocketGrenade : null);
        }

        public override void PressSpecial()
        {
            if (!owner.hasBeenCoverInAcid)
            {
                if (owner.SpecialAmmo > 0)
                {
                    if (owner.health > 0)
                    {
                        if (hero.InvulnerableTime > 0f)
                        {
                            hero.InvulnerableTime = 0f;
                            owner.invulnerable = false;
                        }
                        hero.DoingMelee = false;
                        UseSpecial();
                    }
                }
                else
                {
                    HeroController.FlashSpecialAmmo(PlayerNum);
                }
            }
        }

        public override void AnimateSpecial()
        {
            hero.UsingSpecial = false;
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                PlayThrowLightSound(0.4f);
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                if ((hero.Ducking || owner.down) && owner.IsOnGround())
                {
                    if (owner.IsMine)
                    {
                        for (int i = 0; i < projectile.count; i++)
                        {
                            Vector2 velocity = projectile.GetSpawnVector(Direction * duckingSpeedX, 0f, i);
                            ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX), Y + projectile.offsetY, velocity.x,
                                velocity.y, false, PlayerNum, false, false, 0f);
                        }
                        owner.xIBlast -= Direction * duckingRecoilX;
                    }
                }
                else
                {
                    (hero.MeleeAbility as CherryBrolingMelee)?.CancelSomersault();
                    somersaulting = true;
                    somersaultFrame = 0;
                    owner.actionState = ActionState.Jumping;
                    hero.AnimateJumping();
                    if (owner.IsMine)
                    {
                        Vector3 dir;
                        if (owner.left)
                        {
                            dir = fireRightDirection;
                        }
                        else if (owner.right)
                        {
                            dir = fireLeftDirection;
                        }
                        else
                        {
                            dir = fireDownDirection;
                        }
                        if (ownerIsCherryBroling)
                        {
                            owner.SetFieldValue("currentFireDirection", dir);
                        }
                        owner.yI -= dir.y * 0.5f;
                        owner.xIBlast -= dir.x * 0.1f;
                        for (int i = 0; i < projectile.count; i++)
                        {
                            Vector2 velocity = projectile.GetSpawnVector(dir.x * 1.2f, dir.y * 1.2f, i);
                            ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X, Y + 4f, velocity.x, velocity.y, false, PlayerNum, false, false, 0f);
                        }
                    }
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        internal void CancelSomersault()
        {
            somersaulting = false;
            somersaultFrame = 0;
        }

        public override bool HandleKnock(DamageType damageType, float xI, float yI, bool forceTumble)
        {
            knockStartXI = owner.xI;
            knockStartXIBlast = owner.xIBlast;
            knockStartYI = owner.yI;
            return base.HandleKnock(damageType, xI, yI, forceTumble);
        }

        public override void HandleAfterKnock(DamageType damageType, float xI, float yI, bool forceTumble)
        {
            if (ownerIsCherryBroling)
            {
                return;
            }
            if (hero.FrozenTime <= 0f)
            {
                owner.xI = Mathf.Clamp(knockStartXI + (xI / 2f), -knockSpeedClamp, knockSpeedClamp);
                owner.xIBlast = Mathf.Clamp(knockStartXIBlast + (xI / (float)(2 + (!owner.dashing ? 0 : 1))), -knockSpeedClamp, knockSpeedClamp);
                owner.yI = Mathf.Clamp(knockStartYI + yI, knockMinYSpeed, knockMaxYSpeed);
            }
            hoverTime = knockHoverTime;
        }

        public override bool HandleUpdate()
        {
            if (!ownerIsCherryBroling)
            {
                hoverTime -= hero.DeltaTime;
            }
            if (somersaulting && (owner.actionState != ActionState.Jumping || hero.WallDrag))
            {
                CancelSomersault();
            }
            return true;
        }

        public override bool HandleAnimateJumping()
        {
            if (!somersaulting)
            {
                return base.HandleAnimateJumping();
            }
            hero.DeactivateGun();
            hero.Sprite.SetLowerLeftPixel((float)((animationColumn + somersaultFrame) * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
            somersaultFrame++;
            if (somersaultFrame >= animationFrameCount)
            {
                somersaulting = false;
            }
            hero.FrameRate = frameRate;
            return false;
        }

        public override void HandleAfterLand()
        {
            CancelSomersault();
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value)
            {
                CancelSomersault();
            }
            return base.HandleWallDrag(value);
        }

        public override bool HandleRunFiring()
        {
            deltaTimeScaled = false;
            // The somersault skips the owner's whole RunFiring; vanilla's gate only blocks Cherry Broling's own shots.
            if (somersaulting || (ownerIsCherryBroling && somersaultingRef((CherryBroling)owner)) || ((hero.MeleeAbility as CherryBrolingMelee)?.somersaulting ?? false))
            {
                if (ownerIsCherryBroling)
                {
                    owner.fireDelay -= hero.DeltaTime * (1f + (hoverTimeRef((CherryBroling)owner) <= 0f ? 0f : hoverFireRateBonus));
                }
                if (owner.fire)
                {
                    hero.RollingFrames = 0;
                }
                return false;
            }
            if (!ownerIsCherryBroling && hoverTime > 0f)
            {
                unscaledDeltaTime = hero.DeltaTime;
                deltaTimeScaled = true;
                // Other owners get the hover fire-rate bonus by speeding up every timer in their fire loop.
                hero.DeltaTime = unscaledDeltaTime * (1f + hoverFireRateBonus);
            }
            return base.HandleRunFiring();
        }

        public override void HandleAfterRunFiring()
        {
            if (deltaTimeScaled)
            {
                hero.DeltaTime = unscaledDeltaTime;
                deltaTimeScaled = false;
            }
        }
    }
}
