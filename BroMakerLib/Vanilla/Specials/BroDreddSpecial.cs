using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bro Dredd's remote-controlled rocket special. Firing the rocket, or pressing without special ammo, ends the animation on `triggerFrame`, so `animationFrameCount` only
    /// matters up to that frame.
    /// </summary>
    [SpecialPreset("BroDredd")]
    public class BroDreddSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroDredd;

        /// <summary>Remote-controlled rocket fired by the special, one per use since the bro steers it, so `count` and `spread` have no effect.</summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 120f,
            speedY = 0f,
            offsetX = 6f,
            offsetY = 11f
        };

        public BroDreddSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        [JsonIgnore] private Projectile specialRocketPrefab;
        [JsonIgnore] private int pressFrame = -1;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BroDredd broDredd = HeroController.GetHeroPrefab(SourceBroType) as BroDredd;
            if (broDredd == null)
            {
                return;
            }
            specialRocketPrefab = broDredd.specialRocketPrefab;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner, specialRocketPrefab);
        }

        public override void PressSpecial()
        {
            pressFrame = Time.frameCount;
            base.PressSpecial();
        }

        public override void HandleAfterCheckInput()
        {
            if (owner.remoteProjectile == null || !owner.remoteProjectile.gameObject.activeInHierarchy)
            {
                return;
            }

            // A rocket from a prefab outside the game's spawn list spawns with no network id, so the game's boost RPC never reaches it
            if (owner.special && !owner.wasSpecial && !owner.remoteProjectile.doubleSpeed)
            {
                owner.remoteProjectile.SetDoubleSpeed();
            }
        }

        public override void UseSpecial()
        {
            // Only `instantUse` or an early `triggerFrame` reaches a use on the press's own frame, before the game's input check would end a press made while steering the rocket
            if (Time.frameCount == pressFrame && owner.remoteProjectile != null && owner.remoteProjectile.gameObject.activeInHierarchy)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                if (owner.IsMine)
                {
                    owner.remoteProjectile = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX),
                        Y + projectile.offsetY, Direction * projectile.speed, projectile.speedY, true, PlayerNum, true, false, 0f);
                    if (owner.remoteProjectile != null)
                    {
                        hero.UsingSpecial = false;
                        owner.fire = false;
                        hero.ControllingProjectile = true;
                        owner.SetFieldValue("projectileTime", Time.time);
                        owner.frame = 0;
                    }
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                owner.gunSprite.gameObject.SetActive(true);
                hero.UsingSpecial = false;
            }
        }
    }
}
