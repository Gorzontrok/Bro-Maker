using System;
using System.Collections.Generic;
using BroMakerLib.CustomObjects;
using BroMakerLib.Infos;
using BroMakerLib.Loaders;
using BroMakerLib.Loggers;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Abilities
{
    /// <summary>
    /// Projectile spawn settings for an ability, whose prefab clones made for a `damage` or `sprite` override are shared by every bro using the same settings for the rest of
    /// the session.
    /// </summary>
    public class ProjectileConfig
    {
        /// <summary>Name of the vanilla projectile prefab to spawn.</summary>
        public string name;

        /// <summary>Damage each projectile deals. When unset, the prefab's own damage is kept.</summary>
        public int? damage;

        /// <summary>Image file to swap onto the projectile, relative to the bro's folder. When unset, the prefab's own sprite is kept.</summary>
        public string sprite;

        /// <summary>How many projectiles spawn at once.</summary>
        public int count = 1;

        /// <summary>Total angle in degrees that the fan of projectiles covers when more than one spawns.</summary>
        public float spread;

        /// <summary>Horizontal launch speed.</summary>
        public float speed;

        /// <summary>Vertical launch speed.</summary>
        public float speedY;

        /// <summary>
        /// Horizontal spawn offset from the bro along the ability's spawn direction, its facing direction except on spray-type abilities, which scale it by their aim vector.
        /// </summary>
        public float offsetX;

        /// <summary>Vertical spawn offset from the bro, which spray-type abilities scale by their aim vector.</summary>
        public float offsetY;

        [JsonIgnore] internal Projectile basePrefab;

        [JsonIgnore] internal int MinCount { get; set; } = 1;

        /// <summary>Prefab to spawn from once `Initialize` has run.</summary>
        [JsonIgnore]
        public Projectile Prefab { get { return basePrefab; } }

        /// <summary>
        /// Returns the launch vector for one projectile of a multi-projectile spawn, fanned so `count` projectiles cover `spread` degrees centered on the base vector.
        /// </summary>
        /// <param name="speedX">Base horizontal launch speed, already signed by the shooter's facing direction.</param>
        /// <param name="speedY">Base vertical launch speed.</param>
        /// <param name="index">Zero-based index of this projectile within the spawn.</param>
        public Vector2 GetSpawnVector(float speedX, float speedY, int index)
        {
            if (count <= 1 || spread == 0f)
            {
                return new Vector2(speedX, speedY);
            }

            float angle = spread * ((index / (float)(count - 1)) - 0.5f) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            return new Vector2((speedX * cos) - (speedY * sin), (speedX * sin) + (speedY * cos));
        }

        private const int MaxCount = 100;

        private static readonly Dictionary<string, Projectile> clonedPrefabs = new Dictionary<string, Projectile>();

        /// <summary>Resolves the prefab to spawn from, baking any `damage` or `sprite` override into a shared clone so the vanilla prefab is never mutated.</summary>
        /// <param name="owner">Bro the ability is attached to, whose folder `sprite` is resolved against.</param>
        /// <param name="fallbackPrefab">Prefab to use when `name` is unset, for abilities whose projectile isn't in the vanilla name registry.</param>
        public void Initialize(BroBase owner, Projectile fallbackPrefab = null)
        {
            CustomBroInfo info = (owner as ICustomHero)?.Info;
            string modPath = info?.path ?? string.Empty;
            string broName = info?.name;
            string mod = info?.Mod?.Name;

            if (count < MinCount)
            {
                if (MinCount == 1)
                {
                    BMLogger.Warning($"Projectile 'count' {count} is below 1 and would spawn nothing while still using ammo, so it was raised to 1", mod: mod, bro: broName);
                }
                else if (count < 0)
                {
                    BMLogger.Warning($"Projectile 'count' {count} is negative, so it was raised to 0", mod: mod, bro: broName);
                }
                count = MinCount;
            }
            else if (count > MaxCount)
            {
                BMLogger.Warning($"Projectile 'count' {count} is above the maximum of {MaxCount}, so it was lowered to {MaxCount}", mod: mod, bro: broName);
                count = MaxCount;
            }

            Projectile resolvedPrefab;
            bool resolvedFromName = false;
            if (!string.IsNullOrEmpty(name) && !name.Contains(":") && !LoadBroforceObjects.projectileVanilla.ContainsKey(name))
            {
                BMLogger.Warning($"Unknown projectile '{name}', using the default projectile", mod: mod, bro: broName);
                resolvedPrefab = LoadBroforceObjects.GetProjectileFromName("Default");
            }
            else
            {
                using (BMLogger.Scope(mod, broName))
                {
                    resolvedPrefab = !string.IsNullOrEmpty(name) ? LoadBroforceObjects.GetProjectileFromName(name) : fallbackPrefab;
                }
                resolvedFromName = resolvedPrefab != null && !string.IsNullOrEmpty(name);
            }
            if (resolvedPrefab == null)
            {
                if (string.IsNullOrEmpty(name))
                {
                    BMLogger.Warning("No projectile 'name' is set and the ability has no projectile of its own, using the default projectile", mod: mod, bro: broName);
                }
                else
                {
                    BMLogger.Warning($"Projectile '{name}' couldn't be loaded as a usable projectile, using the default projectile", mod: mod, bro: broName);
                }
                resolvedPrefab = LoadBroforceObjects.GetProjectileFromName("Default");
            }
            string prefabLabel = resolvedFromName ? name : resolvedPrefab.name;

            if (!damage.HasValue && string.IsNullOrEmpty(sprite))
            {
                basePrefab = resolvedPrefab;
                return;
            }

            string cacheKey = $"{resolvedPrefab.GetInstanceID()}|{damage}|{sprite ?? string.Empty}|{modPath}";
            Projectile cachedClone;
            if (clonedPrefabs.TryGetValue(cacheKey, out cachedClone) && cachedClone != null)
            {
                basePrefab = cachedClone;
                return;
            }

            Texture2D texture = null;
            if (!string.IsNullOrEmpty(sprite))
            {
                try
                {
                    texture = ResourcesController.LoadTexture(modPath, sprite);
                }
                catch (Exception ex)
                {
                    BMLogger.Warning($"Couldn't load projectile sprite '{sprite}', so the projectile keeps its own sprite", ex, mod, broName);
                }
            }
            if (texture != null)
            {
                AnimatedTexture animatedTexture = resolvedPrefab.GetComponent<AnimatedTexture>();
                SpriteSM prefabSprite = resolvedPrefab.GetComponent<SpriteSM>();
                if (animatedTexture != null && prefabSprite != null)
                {
                    int frameWidth = animatedTexture.forcePixelDimensions ? (int)animatedTexture.pixelDimensionForcedX : (int)prefabSprite.pixelDimensions.x;
                    if (frameWidth > 0 && texture.width / frameWidth == 0)
                    {
                        BMLogger.Warning(
                            $"Can't show projectile sprite '{sprite}' on '{prefabLabel}' because it is narrower than one {frameWidth}-pixel animation frame, so the projectile keeps its own sprite",
                            mod: mod, bro: broName);
                        texture = null;
                    }
                }
            }

            Projectile clone = BroMakerUtilities.ClonePrefab(resolvedPrefab);

            if (damage.HasValue)
            {
                clone.damage = damage.Value;
            }
            if (texture != null)
            {
                if (!BroMakerUtilities.SetCloneTexture(clone, texture))
                {
                    BMLogger.Warning($"Can't show projectile sprite '{sprite}' on '{prefabLabel}' because it has no renderer or material, so it keeps its own sprite", mod: mod,
                        bro: broName);
                }

                // Swapped in at runtime by CheckFriendlyFireMaterial, which would otherwise drop the custom texture.
                if (clone.friendlyMaterial != null)
                {
                    clone.friendlyMaterial = new Material(clone.friendlyMaterial);
                    clone.friendlyMaterial.mainTexture = texture;
                }
                if (clone.enemyMaterial != null)
                {
                    clone.enemyMaterial = new Material(clone.enemyMaterial);
                    clone.enemyMaterial.mainTexture = texture;
                }
            }

            clonedPrefabs[cacheKey] = clone;
            basePrefab = clone;
        }
    }
}
