using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Burt Brommer's satchel-pack punch melee. `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, and a punch that puts a satchel
    /// pack on an enemy or wall deals no hit of its own, so `damage`, `damageType`, `knockbackX`, `knockbackY`, `hitRangeX`, `hitRangeY`, `hitOffsetX`, `hitOffsetY`,
    /// `hitTerrain`, `terrainDamage` and `kickRange` apply only to a punch within half a second of the last pack or with no enemy or wall right in front.
    /// </summary>
    [MeleePreset("BurtBrommer")]
    public class BroGummerMelee : PunchMelee
    {
        protected override HeroType SourceBroType => HeroType.BroGummer;

        /// <summary>
        /// Satchel pack the punch puts on an enemy or wall, and the one a thrown-back mook carries. Its `count`, `spread`, `speed`, `speedY`, `offsetX` and `offsetY` apply only to
        /// a pack put on a wall. A mook a Burt Brommer bro throws back carries the bro's own pack instead.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 10f,
            speedY = 10f,
            offsetX = 6f,
            offsetY = 10f
        };

        [JsonIgnore] private float sachelPackCooldown;
        [JsonIgnore] private RaycastHit raycastHit;

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            BroGummer sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroGummer;
            projectile.Initialize(owner, sourceBro != null ? sourceBro.sachelPackProjectile : null);
        }

        public override bool HandleUpdate()
        {
            sachelPackCooldown -= hero.DeltaTime;
            return base.HandleUpdate();
        }

        protected override void PerformPunchAttack(bool shouldTryHitTerrain, bool playMissSound)
        {
            if (sachelPackCooldown > 0f)
            {
                base.PerformPunchAttack(shouldTryHitTerrain, playMissSound);
                return;
            }
            Unit unit = Map.GeLivingtUnit(owner.playerNum, 8f, 8f, owner.X + (float)(owner.Direction * 6), owner.Y + 6f);
            if (unit != null)
            {
                ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, unit.X, unit.Y + 6f, 0f, 0f, false, owner.playerNum, false, false, 0f);
                sachelPackCooldown = 0.5f;
            }
            else if ((owner.Direction < 0 &&
                      Physics.Raycast(new Vector3(owner.X + 6f, owner.Y + 10f, 0f), Vector3.left, out raycastHit, 16f, hero.GroundLayer | hero.FragileLayer)) ||
                     (owner.Direction > 0 && Physics.Raycast(new Vector3(owner.X - 6f, owner.Y + 10f, 0f), Vector3.right, out raycastHit, 12f,
                         hero.GroundLayer | hero.FragileLayer)))
            {
                for (int i = 0; i < projectile.count; i++)
                {
                    Vector2 velocity = projectile.GetSpawnVector(owner.Direction * projectile.speed, projectile.speedY, i);
                    ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, owner.X + (owner.Direction * projectile.offsetX), owner.Y + projectile.offsetY,
                        velocity.x, velocity.y, false, owner.playerNum, false, false, 0f);
                }
                sachelPackCooldown = 0.5f;
            }
            else
            {
                base.PerformPunchAttack(shouldTryHitTerrain, playMissSound);
            }
        }

        public override bool HandleThrowBackMook(Mook mook)
        {
            if (!(owner is BroGummer) && owner.IsMine)
            {
                SachelPack sachelPack = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, mook.X, mook.Y + 10f,
                    (owner.transform.localScale.x * 100f) + (owner.xI * 0.7f), owner.yI, false, PlayerNum, false, false, 0f) as SachelPack;
                if (sachelPack != null)
                {
                    sachelPack.TryStickToUnit(mook, true);
                }
            }
            return base.HandleThrowBackMook(mook);
        }
    }
}
