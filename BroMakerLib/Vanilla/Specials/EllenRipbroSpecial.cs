using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Ellen Ripbro's flame-wave special. `deactivateGun` and `instantUse` have no effect.</summary>
    [SpecialPreset("EllenRipbro")]
    public class EllenRipbroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.EllenRipbro;

        /// <summary>
        /// Delay in seconds after a flame wave is spawned before its special ammo is spent, at once when zero or below, and none is spent if the latest wave has ended by then. A
        /// wave thrown before the delay has run out restarts it, so waves thrown that close together spend one special ammo between them.
        /// </summary>
        public float ammoDecrementDelay = 0.2f;

        [JsonIgnore] protected FlameWallExplosion flameWavePrefab;
        [JsonIgnore] private FlameWallExplosion currentFlameWave;
        [JsonIgnore] private bool firedSpecial;
        [JsonIgnore] private float flameWaveSpecialUseDelay;

        /// <summary>Horizontal offset from the bro, in the facing direction, where the flame wave spawns.</summary>
        public float spawnOffsetX = 5f;

        /// <summary>Vertical offset from the bro where the flame wave spawns.</summary>
        public float spawnOffsetY = 9f;

        public EllenRipbroSpecial()
        {
            animationRow = 7;
            animationColumn = 0;
            animationFrameCount = 7;
            triggerFrame = 3;
            frameRate = 0.0334f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            EllenRipbro sourceBro = HeroController.GetHeroPrefab(SourceBroType) as EllenRipbro;
            if (sourceBro == null)
            {
                return;
            }
            if (flameWavePrefab == null)
            {
                flameWavePrefab = sourceBro.flameWavePrefab;
            }
        }

        public override void PressSpecial()
        {
            if (!owner.hasBeenCoverInAcid && !hero.UsingSpecial)
            {
                if (owner.SpecialAmmo > 0)
                {
                    hero.UsingSpecial = true;
                    firedSpecial = false;
                    owner.frame = 0;
                    hero.ChangeFrame();
                    owner.counter = 0f;
                    hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                }
                else
                {
                    HeroController.FlashSpecialAmmo(PlayerNum);
                }
            }
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            hero.FrameRate = frameRate;
            int column = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            if (owner.frame == triggerFrame && !firedSpecial)
            {
                UseSpecial();
            }
            if (owner.frame >= animationFrameCount - 1)
            {
                owner.frame = 0;
                hero.UsingSpecial = false;
                hero.ActivateGun();
                hero.ChangeFrame();
            }
        }

        public override void UseSpecial()
        {
            if (!owner.IsMine)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                firedSpecial = true;
                flameWaveSpecialUseDelay = ammoDecrementDelay;
                currentFlameWave = Networking.Networking.Instantiate<FlameWallExplosion>(flameWavePrefab, new Vector3(X + (Direction * spawnOffsetX), Y + spawnOffsetY, 0f),
                    Quaternion.identity, null, false);
                if (ammoDecrementDelay <= 0f && currentFlameWave != null)
                {
                    owner.SpecialAmmo--;
                }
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
                currentFlameWave.Setup(PlayerNum, owner, dir);
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
            hero.PressSpecialFacingDirection = 0;
        }

        public override void Update()
        {
            if (flameWaveSpecialUseDelay > 0f)
            {
                flameWaveSpecialUseDelay -= hero.DeltaTime;
                if (flameWaveSpecialUseDelay <= 0f && currentFlameWave != null)
                {
                    owner.SpecialAmmo--;
                }
            }
        }
    }
}
