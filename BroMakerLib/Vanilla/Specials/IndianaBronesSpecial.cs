using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Indiana Brones's piercing revolver shot special. It fires on press without an animation, so `animationRow`, `animationColumn`, `animationFrameCount`, `frameRate`,
    /// `triggerFrame`, `instantUse`, `blockMovement` and `deactivateGun` have no effect, and the shot plays `attackSounds`.
    /// </summary>
    [SpecialPreset("IndianaBrones")]
    public class IndianaBronesSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.IndianaBrones;

        /// <summary>Shot fired during the special, whose vertical speed is randomized per shot from `fireSpeedYVariance` in place of `speedY`.</summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            name = "IndianaBrones",
            speed = 800f,
            offsetX = 14f,
            offsetY = 9f
        };

        /// <summary>Maximum random vertical speed variance applied to each shot.</summary>
        public int fireSpeedYVariance = 10;

        /// <summary>Gun sprite frame shown while the revolver fires, from which the gun lowers one frame at a time after the shot.</summary>
        public int shootingGunFrame = 3;

        /// <summary>Gun sprite row shown while the revolver fires. After the shot the gun lowers on the first gun row whatever this row is.</summary>
        public int shootingGunRow = 1;

        /// <summary>Volume of the revolver shot.</summary>
        public float attackSoundVolume = 0.55f;

        /// <summary>Vertical recoil applied to the bro on firing.</summary>
        public float recoilY = 50f;

        /// <summary>Horizontal recoil applied to the bro on firing.</summary>
        public float recoilX = 50f;

        /// <summary>Camera shake magnitude on firing.</summary>
        public float shakeAmount = 0.4f;

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner);
        }

        public override void PressSpecial()
        {
            if (owner.hasBeenCoverInAcid || hero.HostUsingSpecial || owner.health <= 0)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                float x = X + (Direction * projectile.offsetX);
                float y = Y + projectile.offsetY;
                float xSpeed = Direction * projectile.speed;
                float ySpeed = (float)Random.Range(-fireSpeedYVariance, fireSpeedYVariance);
                hero.SetGunSprite(shootingGunFrame, shootingGunRow);
                if (owner is IndianaBrones)
                {
                    hero.GunFrame = shootingGunFrame;
                }
                else
                {
                    StartGunCountdown(shootingGunFrame, 0);
                }
                EffectsController.CreateMuzzleFlashBigEffect(x + (Mathf.Sign(xSpeed) * 5f), y, -25f, xSpeed * 0.03f, ySpeed * 0.03f);
                for (int i = 0; i < projectile.count; i++)
                {
                    Vector2 velocity = projectile.GetSpawnVector(xSpeed, ySpeed, i);
                    ProjectileController.SpawnProjectileLocally(projectile.basePrefab, owner, x, y, velocity.x, velocity.y, PlayerNum);
                }
                sound.PlaySoundEffectAt(attackSounds, attackSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                Map.DisturbWildLife(X, Y, 60f, PlayerNum);
                SortOfFollow.Shake(shakeAmount, shakeAmount);
                hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                owner.yI += recoilY;
                owner.xIBlast = -Direction * recoilX;
            }
        }
    }
}
