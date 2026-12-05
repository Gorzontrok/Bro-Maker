using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Brommando's rapid-fire rocket barrage special. The rockets play `attackSounds`.</summary>
    [SpecialPreset("Brommando")]
    public class BrommandoSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Brommando;

        /// <summary>Rocket fired by each shot of the barrage.</summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            name = "DrunkRocket",
            speed = 150f,
            speedY = 0f,
            offsetX = 16f,
            offsetY = 6.5f
        };

        public int barageCount = 4;

        /// <summary>Time in seconds between successive rockets in a barrage.</summary>
        public float barageInterval = 0.1333f;

        [JsonIgnore] private float specialX;
        [JsonIgnore] private float specialY;
        [JsonIgnore] private int barageDirection;
        [JsonIgnore] private int currentBarageCount;
        [JsonIgnore] private float barageCounter;
        [JsonIgnore] private bool firingBarage;

        public BrommandoSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner);
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                if (owner.IsMine)
                {
                    specialX = X + (Direction * projectile.offsetX);
                    specialY = Y + projectile.offsetY;
                    barageDirection = (int)Mathf.Sign(owner.transform.localScale.x);
                    FireBarageRocket();
                    firingBarage = true;
                    barageCounter = barageInterval;
                    currentBarageCount = barageCount;
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                owner.gunSprite.gameObject.SetActive(true);
            }
            hero.PressSpecialFacingDirection = 0;
        }

        private void FireBarageRocket()
        {
            for (int i = 0; i < projectile.count; i++)
            {
                Vector2 velocity = projectile.GetSpawnVector(barageDirection * projectile.speed, projectile.speedY, i);
                ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, specialX, specialY, velocity.x, velocity.y, false, PlayerNum, false, false, 0f);
            }
            Sound.GetInstance().PlaySoundEffectAt(attackSounds, 0.3f, owner.transform.position, 1f + owner.pitchShiftAmount);
        }

        public override void Update()
        {
            if (firingBarage)
            {
                barageCounter -= hero.DeltaTime;
                if (barageCounter <= 0f)
                {
                    barageCounter = barageInterval;
                    currentBarageCount--;
                    if (currentBarageCount >= 0)
                    {
                        FireBarageRocket();
                    }
                    else
                    {
                        firingBarage = false;
                    }
                }
            }
        }
    }
}
