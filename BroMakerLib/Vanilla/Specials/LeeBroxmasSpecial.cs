using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Lee Broxmas's knife-spray special. A spray always shows the `upDiagonalColumn` frames and ends on `endFrame`, so `animationColumn` sets only the frames of a press
    /// without special ammo made before any press with it, and `animationFrameCount` only caps the frame shown. `frameRate` times every frame of the animation except the
    /// restarted first frame of each repeat cycle, which `loopFrameRate` times. A spray always holds the bro still, so `blockMovement` acts only on a press without special
    /// ammo. With `instantUse` a press throws one knife for one special ammo, with no spray. The knives play `attackSounds`.
    /// </summary>
    [SpecialPreset("LeeBroxmas")]
    public class LeeBroxmasSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.LeeBroxmas;

        /// <summary>
        /// Knife thrown by the spray, where `count` is the number of extra spray cycles rather than knives per throw, the spray angle fields replace `spread`, and `speed` drives
        /// both axes in place of `speedY`.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            name = "KnifeSpray",
            speed = 420f,
            count = 4,
            MinCount = 0,
            offsetX = 10f,
            offsetY = 8f
        };

        /// <summary>Volume of the `attackSounds` clip played for each knife thrown.</summary>
        public float throwSoundVolume = 0.44f;

        /// <summary>Base angle offset applied to the spray direction, in degrees.</summary>
        public float sprayAngleOffset = -18.25f;

        /// <summary>Per-knife angle step applied based on fire index mod 3, in degrees.</summary>
        public float sprayAngleStep1 = 9.5f;

        /// <summary>Per-knife angle step applied based on fire index mod 6, in degrees.</summary>
        public float sprayAngleStep2 = 4.5f;

        /// <summary>Minimum random multiplier for each knife's horizontal speed.</summary>
        public float xSpeedVarianceMin = 0.95f;

        /// <summary>Maximum random multiplier for each knife's horizontal speed.</summary>
        public float xSpeedVarianceMax = 1.125f;

        /// <summary>Minimum random multiplier for each knife's vertical speed.</summary>
        public float ySpeedVarianceMin = 0.9f;

        /// <summary>Maximum random multiplier for each knife's vertical speed.</summary>
        public float ySpeedVarianceMax = 1.125f;

        [JsonIgnore] private int knifeSprayCountLeft;
        [JsonIgnore] private float lastKnifeSprayAngle;
        [JsonIgnore] private int fireCount;
        [JsonIgnore] private bool ownerIsLeeBroxmas;

        private static readonly AccessTools.FieldRef<LeeBroxmas, int> fireCountRef = AccessTools.FieldRefAccess<LeeBroxmas, int>("fireCount");

        /// <summary>First sprite column of every spray's animation.</summary>
        public int upDiagonalColumn = 4;

        /// <summary>Second animation frame that throws a knife, after `triggerFrame`.</summary>
        public int secondTriggerFrame = 2;

        /// <summary>Third animation frame that throws a knife.</summary>
        public int thirdTriggerFrame = 3;

        /// <summary>Frame at which the animation restarts for another spray cycle.</summary>
        public int loopFrame = 4;

        /// <summary>Frame at which the spray ends.</summary>
        public int endFrame = 5;

        /// <summary>Frame rate of the restarted first frame of each repeat spray cycle.</summary>
        public float loopFrameRate = 0.02f;

        public LeeBroxmasSpecial()
        {
            animationRow = 8;
            animationColumn = 0;
            animationFrameCount = 4;
            frameRate = 0.0334f;
            triggerFrame = 1;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerIsLeeBroxmas = owner is LeeBroxmas;
            projectile.Initialize(owner);
        }

        private int FireCount
        {
            get
            {
                return ownerIsLeeBroxmas ? fireCountRef((LeeBroxmas)owner) : fireCount;
            }
            set
            {
                if (ownerIsLeeBroxmas)
                {
                    fireCountRef((LeeBroxmas)owner) = value;
                }
                else
                {
                    fireCount = value;
                }
            }
        }

        public override void PressSpecial()
        {
            if (owner.hasBeenCoverInAcid || hero.UsingSpecial || owner.health <= 0)
            {
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                knifeSprayCountLeft = projectile.count;
                lastKnifeSprayAngle = GetKnifeSprayAngle();
                FireCount = -1;
                hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
            }
            else
            {
                knifeSprayCountLeft = 0;
            }
            base.PressSpecial();
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            if (deactivateGun)
            {
                hero.DeactivateGun();
            }
            hero.FrameRate = frameRate;

            Vector3 dir = Math.Point3OnCircle((720f + lastKnifeSprayAngle) / 180f * 3.1415927f, 1f);
            int firstColumn = Mathf.Abs(dir.x) * 0.25f > Mathf.Abs(dir.y) ? animationColumn : upDiagonalColumn;
            if (IsTriggerFrame(triggerFrame) && owner.SpecialAmmo > 0)
            {
                ActivateSpecial();
            }
            if (IsTriggerFrame(secondTriggerFrame) && owner.SpecialAmmo > 0)
            {
                ActivateSpecial();
            }
            if (IsTriggerFrame(thirdTriggerFrame) && owner.SpecialAmmo > 0)
            {
                ActivateSpecial();
            }
            if (owner.frame >= loopFrame && knifeSprayCountLeft > 0)
            {
                owner.frame = 0;
                knifeSprayCountLeft--;
                hero.FrameRate = loopFrameRate;
            }
            if (owner.frame >= endFrame)
            {
                owner.Stop();
                owner.frame = 0;
                hero.ActivateGun();
                hero.UsingSpecial = false;
                if (owner.Y < owner.groundHeight + 1f)
                {
                    owner.actionState = ActionState.Idle;
                }
                else
                {
                    owner.actionState = ActionState.Jumping;
                }
                hero.ChangeFrame();
            }
            int col = firstColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
        }

        public override void ActivateSpecial()
        {
            int count = FireCount + 1;
            FireCount = count;
            float knifeSprayAngle = GetKnifeSprayAngle();
            Vector3 knifeSprayDirection = Math.Point3OnCircle(
                (720f + knifeSprayAngle + sprayAngleOffset + (sprayAngleStep1 * (count % 3)) + (sprayAngleStep2 * (count % 6))) / 180f * 3.1415927f, 1f);

            float xSpeed = Mathf.Sign(knifeSprayDirection.x) * projectile.speed * Random.Range(xSpeedVarianceMin, xSpeedVarianceMax);
            float ySpeed = knifeSprayDirection.y * projectile.speed * Random.Range(ySpeedVarianceMin, ySpeedVarianceMax);
            Sound.GetInstance().PlaySoundEffectAt(attackSounds, throwSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            ProjectileController.SpawnProjectileLocally(projectile.basePrefab, owner, X + (knifeSprayDirection.x * projectile.offsetX),
                Y + (knifeSprayDirection.y * projectile.offsetY) + 8f, xSpeed, ySpeed, PlayerNum);

            lastKnifeSprayAngle = knifeSprayAngle;
        }

        public override bool HandleCalculateMovement(ref float xI, ref float yI)
        {
            if (hero.UsingSpecial && owner.SpecialAmmo > 0)
            {
                xI = 0f;
                yI = 0f;
                return false;
            }
            return base.HandleCalculateMovement(ref xI, ref yI);
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            bool wasUsingSpecial = hero.UsingSpecial;
            hero.UsingSpecial = false;
            owner.Stop();
            hero.UsingSpecial = wasUsingSpecial;
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleStop()
        {
            if (hero.UsingSpecial)
            {
                hero.UsingSpecial = false;
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
            }
            return base.HandleStop();
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            hero.UsingSpecial = false;
            owner.Stop();
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleIsLockedInMelee(ref bool result)
        {
            // The game calls `IsLockedInMelee` only from `CheckInput`, right after its `ReleaseFire` check, which a Lee Broxmas owner runs on its own counter.
            if (!ownerIsLeeBroxmas && !owner.fire && owner.wasFire)
            {
                fireCount = 0;
            }
            return base.HandleIsLockedInMelee(ref result);
        }

        private float GetKnifeSprayAngle()
        {
            if (owner.transform.localScale.x > 0f)
            {
                return 45f;
            }
            return 135f;
        }
    }
}
