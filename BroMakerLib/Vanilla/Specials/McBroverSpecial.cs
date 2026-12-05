using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// MacBrover's turkey-bomb throw special. It throws on press without an animation, so `animationRow`, `animationColumn`, `animationFrameCount`, `frameRate`,
    /// `triggerFrame`, `instantUse`, `blockMovement` and `deactivateGun` have no effect, and the throw plays `specialAttackSounds`.
    /// </summary>
    [SpecialPreset("MacBrover")]
    public class McBroverSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.McBrover;

        /// <summary>
        /// Turkey bomb thrown by the special, one per use since pressing special again detonates it, with its speed taken from the standing and ducking speed fields, so `speed`,
        /// `speedY`, `count` and `spread` have no effect.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            offsetX = 6f,
            offsetY = 6.5f
        };

        /// <summary>Volume of the `specialAttackSounds` clip played on the throw.</summary>
        public float specialSoundVolume = 0.5f;

        /// <summary>Gun sprite frame shown at each special press that throws or detonates the turkey, from which the gun lowers one frame at a time afterward.</summary>
        public int throwGunFrame = 3;

        /// <summary>
        /// Gun sprite row shown at each special press that throws or detonates the turkey. Afterward the gun lowers on the first gun row whatever this row is.
        /// </summary>
        public int throwGunRow = 0;

        /// <summary>Horizontal launch speed when standing.</summary>
        public float standingSpeedX = 100f;

        /// <summary>Vertical launch speed when standing.</summary>
        public float standingSpeedY = 100f;

        /// <summary>Horizontal launch speed when ducking.</summary>
        public float duckingSpeedX = 35f;

        /// <summary>Vertical launch speed when ducking.</summary>
        public float duckingSpeedY = 70f;

        /// <summary>Fraction of the bro's horizontal velocity added to the turkey's launch speed when standing.</summary>
        public float momentumX = 0.7f;

        /// <summary>Fraction of the bro's upward velocity added to the turkey's launch speed when standing.</summary>
        public float momentumY = 0.5f;

        /// <summary>Fraction of the bro's horizontal velocity added to the turkey's launch speed when ducking.</summary>
        public float duckingMomentumX = 0.3f;

        [JsonIgnore] protected Projectile currentTurkey;

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            McBrover mcBrover = HeroController.GetHeroPrefab(SourceBroType) as McBrover;
            projectile.Initialize(owner, mcBrover != null ? mcBrover.turkeyProjectile : null);
        }

        public override void PressSpecial()
        {
            if (owner.hasBeenCoverInAcid || owner.health <= 0)
            {
                return;
            }
            if (owner.SpecialAmmo > 0 || currentTurkey != null)
            {
                UseSpecial();
            }
            else
            {
                owner.player.FlashSpecialAmmo();
            }
        }

        public override void UseSpecial()
        {
            owner.gunSprite.SetLowerLeftPixel(hero.GunSpritePixelWidth * throwGunFrame, hero.GunSpritePixelHeight * (1 + throwGunRow));
            if (owner is McBrover)
            {
                hero.GunFrame = throwGunFrame;
            }
            else
            {
                StartGunCountdown(throwGunFrame, 0);
            }
            if (currentTurkey != null)
            {
                currentTurkey.Death();
            }
            else if (owner.SpecialAmmo > 0)
            {
                sound.PlaySoundEffectAt(specialAttackSounds, specialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                if (owner.IsMine)
                {
                    if (owner.down && owner.IsOnGround() && hero.Ducking)
                    {
                        currentTurkey = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX), Y + projectile.offsetY,
                            (Direction * duckingSpeedX) + (owner.xI * duckingMomentumX), duckingSpeedY, false, PlayerNum, false, false, 0f);
                    }
                    else
                    {
                        currentTurkey = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX), Y + projectile.offsetY,
                            (Direction * standingSpeedX) + (owner.xI * momentumX), standingSpeedY + (owner.yI <= 0f ? 0f : owner.yI * momentumY), false, PlayerNum, false, false,
                            0f);
                    }
                }
                hero.UsingSpecial = false;
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                owner.gunSprite.gameObject.SetActive(true);
                hero.UsingSpecial = false;
            }
            hero.PressSpecialFacingDirection = 0;
        }
    }
}
