using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for throwing-knife melee, which deals no hit of its own, so `hitFrame` sets the frame the knife is thrown on and `damage`, `damageType`, `knockbackX`,
    /// `knockbackY`, `hitRangeX`, `hitRangeY`, `hitOffsetX`, `hitOffsetY`, `hitTerrain`, `terrainDamage`, `hitFrameCounterDelay`, `attackOnFollowUpFrames`,
    /// `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect. Used by: Blade. Extended by: TheBrodeMelee.
    /// </summary>
    [MeleePreset("KnifeThrowMelee")]
    public class KnifeThrowMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Blade;

        /// <summary>Knife thrown mid-swing.</summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 250f,
            speedY = 0f,
            offsetX = 16f,
            offsetY = 10f
        };

        [JsonIgnore] protected bool knifeThrown;

        public AudioClip[] attackSounds;

        /// <summary>Whether a combo follow-up clears the owner's melee hit/miss state.</summary>
        public bool resetValuesOnFollowUp = true;

        public KnifeThrowMelee()
        {
            meleeType = BroBase.MeleeType.ThrowingKnife;
            customStart = true;
            punchMovement = true;
            animationRow = 7;
            animationColumn = 25;
            animationFrameCount = 7;
            frameRate = 0.025f;
            hitFrame = 3;
            restartFrame = 3;
            endFrame = 6;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            projectile.Initialize(owner, GetKnifePrefab());
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (attackSounds == null)
            {
                attackSounds = sourceBro.soundHolder.attackSounds.CloneArray();
            }
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else
            {
                hero.MeleeFollowUp = true;
            }
            hero.StartMeleeCommon();
            knifeThrown = false;
        }

        public override void AnimateMelee()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.RollingFrames = 0;
            if (owner.frame == 1)
            {
                owner.counter -= 0.0334f;
            }
            if (owner.frame == endFrame && hero.MeleeFollowUp)
            {
                owner.counter -= 0.08f;
                owner.frame = 1;
                hero.MeleeFollowUp = false;
                if (resetValuesOnFollowUp)
                {
                    hero.ResetMeleeValues();
                }
            }
            hero.FrameRate = frameRate;
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !knifeThrown)
            {
                knifeThrown = true;
                sound.PlaySoundEffectAt(attackSounds, 0.44f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                for (int i = 0; i < projectile.count; i++)
                {
                    Vector2 velocity = projectile.GetSpawnVector(projectile.speed * Direction, projectile.speedY, i);
                    ProjectileController.SpawnProjectileLocally(projectile.basePrefab, owner, X + (projectile.offsetX * Direction), Y + projectile.offsetY, owner.xI + velocity.x,
                        velocity.y, PlayerNum);
                }
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
            if (owner.frame == 2 && hero.NearbyMook != null && hero.NearbyMook.CanBeThrown() && hero.HighFive)
            {
                hero.CancelMelee();
                Mook nearbyMook = hero.NearbyMook;
                hero.ThrowBackMook(nearbyMook);
                hero.NearbyMook = null;
            }
        }

        /// <summary>
        /// Prefab thrown when `projectile.name` is unset. By default the `SourceBroType` prefab's `throwingKnife` when that prefab is a `Blade`, else none.
        /// </summary>
        protected virtual Projectile GetKnifePrefab()
        {
            Blade sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Blade;
            return sourceBro != null ? sourceBro.throwingKnife : null;
        }
    }
}
