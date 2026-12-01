using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// The Brofessional's Brotilda targeting-wave special. The gun is always hidden during it, so `deactivateGun` has no effect. The frame at `triggerFrame` lasts 0.2 seconds
    /// longer than `frameRate`.
    /// </summary>
    [SpecialPreset("TheBrofessional")]
    public class TheBrofessionalSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.TheBrofessional;

        public TheBrofessionalSpecial()
        {
            animationColumn = 25;
            animationFrameCount = 7;
            triggerFrame = 4;
        }

        [JsonIgnore] protected MatildaTargettingWave matildaWavePrefab;
        [JsonIgnore] private bool usedSpecial;

        /// <summary>Horizontal offset from the bro, in the facing direction, where the matilda wave spawns.</summary>
        public float spawnOffsetX = 5f;

        /// <summary>Vertical offset from the bro where the matilda wave spawns.</summary>
        public float spawnOffsetY = 9f;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TheBrofessional sourceBro = HeroController.GetHeroPrefab(SourceBroType) as TheBrofessional;
            if (sourceBro == null)
            {
                return;
            }
            if (matildaWavePrefab == null)
            {
                matildaWavePrefab = sourceBro.matildaTargettingWavePrefab;
            }
        }

        public override void PressSpecial()
        {
            base.PressSpecial();
            usedSpecial = false;
        }

        public override bool HandleMustIgnoreHighFiveMeleePress(ref bool result)
        {
            if (hero.UsingSpecial)
            {
                hero.MeleeFollowUp = true;
            }
            return base.HandleMustIgnoreHighFiveMeleePress(ref result);
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            hero.FrameRate = frameRate;
            int column = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            if (owner.frame == 0)
            {
                owner.counter -= 0.033f;
            }
            if (owner.frame == triggerFrame && !usedSpecial)
            {
                UseSpecial();
                owner.counter -= 0.2f;
            }
            if (owner.frame >= animationFrameCount - 1)
            {
                if (owner.player != null)
                {
                    owner.player.SetAvatarSpecialFrame(2f);
                }
                owner.frame = 0;
                hero.UsingSpecial = false;
                if (hero.MeleeFollowUp)
                {
                    owner.CallMethod("PressHighFiveMelee", false);
                }
                else
                {
                    hero.ActivateGun();
                    hero.ChangeFrame();
                }
            }
        }

        public override void UseSpecial()
        {
            usedSpecial = true;
            if (owner.SpecialAmmo > 0)
            {
                float spawnY = Y + spawnOffsetY;
                hero.CeilingHeight = owner.CalculateCeilingHeight();
                float ceilingHeight = hero.CeilingHeight;
                if (ceilingHeight - 20f >= owner.groundHeight + 9f)
                {
                    if (ceilingHeight - 20f < spawnY)
                    {
                        spawnY = ceilingHeight - 20f;
                    }
                }
                owner.SpecialAmmo--;
                FlameWallExplosion wave = Networking.Networking.Instantiate<MatildaTargettingWave>(matildaWavePrefab, new Vector3(X + (Direction * spawnOffsetX), spawnY, 0f),
                    Quaternion.identity, null, false);
                DirectionEnum dir;
                if (owner.right)
                {
                    dir = DirectionEnum.Right;
                }
                else if (owner.left)
                {
                    dir = DirectionEnum.Left;
                }
                else if (owner.transform.localScale.x > 0f)
                {
                    dir = DirectionEnum.Right;
                }
                else
                {
                    dir = DirectionEnum.Left;
                }
                wave.Setup(PlayerNum, owner, dir);
                hero.PressSpecialFacingDirection = 0;
            }
            else
            {
                if (owner.player != null)
                {
                    owner.player.StopAvatarSpecialFrame();
                }
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }
    }
}
