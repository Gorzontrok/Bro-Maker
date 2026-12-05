using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bro Max's returning boomerang special. The catch has its own animation fields and always hides the gun, so `animationRow`, `animationColumn`, `animationFrameCount`,
    /// `frameRate`, `triggerFrame` and `deactivateGun` drive only the throw.
    /// </summary>
    [SpecialPreset("BroMax")]
    public class BroMaxSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroMax;

        /// <summary>Boomerang thrown by the special, one per use since each caught boomerang refunds a special ammo, so `count` and `spread` have no effect.</summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            name = "Boomerang",
            speed = 240f,
            speedY = 0f,
            offsetX = 6f,
            offsetY = 15f
        };

        /// <summary>Frame rate of the catch animation when the boomerang returns.</summary>
        public float catchFrameRate = 0.045f;

        /// <summary>Sprite sheet row of the catch animation.</summary>
        public int catchAnimationRow;

        /// <summary>Leftmost sprite sheet column of the catch animation, which plays right to left and ends on it.</summary>
        public int catchAnimationColumn;

        /// <summary>Number of frames in the catch animation.</summary>
        public int catchAnimationFrameCount;

        [JsonIgnore] protected internal bool grabbingBoomerang;
        [JsonIgnore] protected internal int catchFrame;

        public BroMaxSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
            catchAnimationRow = 5;
            catchAnimationColumn = 17;
            catchAnimationFrameCount = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner);
        }

        public override void PressSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                grabbingBoomerang = false;
            }
            base.PressSpecial();
        }

        public override void AnimateSpecial()
        {
            if (grabbingBoomerang)
            {
                catchFrame--;
                hero.SetSpriteOffset(0f, 0f);
                hero.DeactivateGun();
                hero.FrameRate = catchFrameRate;
                int column = catchAnimationColumn + Mathf.Max(catchFrame, 0);
                hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, catchAnimationRow * hero.SpritePixelHeight);
                if (catchFrame <= 0)
                {
                    owner.frame = 0;
                    hero.UsingSpecial = false;
                    grabbingBoomerang = false;
                }
            }
            else
            {
                base.AnimateSpecial();
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                PlayThrowLightSound(0.4f);
                owner.SpecialAmmo--;
                if (owner.IsMine)
                {
                    ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX), Y + projectile.offsetY,
                        Direction * projectile.speed, projectile.speedY, false, PlayerNum, false, false, 0f);
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
            hero.PressSpecialFacingDirection = 0;
        }
    }
}
