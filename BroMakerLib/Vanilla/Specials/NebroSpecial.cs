using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Mr. Anderbro's projectile-return zone special.</summary>
    [SpecialPreset("MrAnderbro")]
    public class NebroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Nebro;

        /// <summary>Seconds of invulnerability granted on each use.</summary>
        public float invulnerableOnUse = 0.2f;

        /// <summary>Sprite sheet column for the gun sprite while the return zone is active and the gun is idle.</summary>
        public int zoneGunColumn = 0;

        /// <summary>Gun sprite row shown while the return zone is active and the gun is idle.</summary>
        public int zoneGunRow = 3;

        [JsonIgnore] private ProjectileReturnZone returnZonePrefab;
        [JsonIgnore] private ProjectileReturnZone currentZone;

        public NebroSpecial()
        {
            animationRow = 1;
            animationColumn = 16;
            animationFrameCount = 5;
            triggerFrame = 2;
            frameRate = 0.0334f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Nebro nebro = HeroController.GetHeroPrefab(SourceBroType) as Nebro;
            if (nebro == null)
            {
                return;
            }
            if (returnZonePrefab == null)
            {
                returnZonePrefab = nebro.returnZonePrefab;
            }
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            if (deactivateGun)
            {
                hero.DeactivateGun();
            }
            hero.FrameRate = frameRate;
            int column = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, animationRow * hero.SpritePixelHeight);
            if (IsTriggerFrame(triggerFrame))
            {
                UseSpecial();
            }
            if (owner.frame >= animationFrameCount - 1)
            {
                owner.frame = 0;
                hero.ActivateGun();
                hero.UsingSpecial = false;
            }
        }

        public override void UseSpecial()
        {
            if (returnZonePrefab == null)
            {
                return;
            }
            if (owner.SpecialAmmo > 0 && (currentZone == null || currentZone.PoolIndex == -1 || currentZone.life <= 0f))
            {
                hero.SetInvulnerable(invulnerableOnUse, false, false);
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                currentZone = EffectsController.InstantiateEffect(returnZonePrefab,
                    owner.transform.position + (Vector3.right * owner.transform.localScale.x * 10f) + (Vector3.up * 7f), Quaternion.identity) as ProjectileReturnZone;
                currentZone.playerNum = PlayerNum;
                currentZone.firedBy = owner;
                currentZone.transform.parent = owner.transform;
            }
        }

        public override bool HandleReleaseSpecial()
        {
            if (currentZone != null && currentZone.PoolIndex != -1)
            {
                currentZone.life = Mathf.Clamp(currentZone.life - 1f, 0.01f, returnZonePrefab.life);
            }
            return base.HandleReleaseSpecial();
        }

        public override void HandleAfterRunGun()
        {
            if (!hero.WallDrag && hero.GunFrame <= 0 && currentZone != null && currentZone.PoolIndex != -1)
            {
                owner.gunSprite.SetLowerLeftPixel(zoneGunColumn * hero.GunSpritePixelWidth, (1 + zoneGunRow) * hero.GunSpritePixelHeight);
            }
        }
    }
}
