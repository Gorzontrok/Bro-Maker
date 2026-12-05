using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Brochete's knife flurry special. Each aim direction has its own first column and the flurry ends on `endFrame`, so `animationColumn` sets only the sideways column and
    /// `animationFrameCount` only caps the frame shown. `frameRate` times every frame of the animation except the restarted first frame of each repeat cycle, which
    /// `loopFrameRate` times. A flurry always holds the bro still, so `blockMovement` acts only on a press without special ammo. With `instantUse` a press throws one machete
    /// for one special ammo, with no flurry. The machetes play `attackSounds`.
    /// </summary>
    [SpecialPreset("Brochete")]
    public class BrocheteSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Brochete;

        /// <summary>
        /// Machete thrown by the flurry, where `count` is the number of extra spray cycles rather than machetes per throw, the spray angle fields replace `spread`, and `speed`
        /// drives both axes in place of `speedY`.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            name = "MacheteSpray",
            speed = 400f,
            count = 6,
            MinCount = 0,
            offsetX = 10f,
            offsetY = 8f
        };

        /// <summary>Volume of the `attackSounds` clip played for each machete thrown.</summary>
        public float throwSoundVolume = 0.44f;

        /// <summary>Angular offset applied to the base spray direction.</summary>
        public float sprayAngleOffset = -13.25f;

        /// <summary>Per-machete angle step applied based on fire index mod 3, in degrees.</summary>
        public float sprayAngleStep1 = 7.5f;

        /// <summary>Per-machete angle step applied based on fire index mod 6, in degrees.</summary>
        public float sprayAngleStep2 = 2.5f;

        /// <summary>Lerp speed used to smooth the spray angle toward the target direction each shot.</summary>
        public float angleLerpSpeed = 0.33f;

        [JsonIgnore] private int knifeSprayCountLeft;
        [JsonIgnore] private float knifeSprayAngle;
        [JsonIgnore] private float lastKnifeSprayAngle;
        [JsonIgnore] private int fireCount;
        [JsonIgnore] private bool ownerIsBrochete;

        private static readonly AccessTools.FieldRef<Brochete, int> fireCountRef = AccessTools.FieldRefAccess<Brochete, int>("fireCount");

        /// <summary>Sprite column base for the shallow-up diagonal spray direction.</summary>
        public int upDiagonalColumn = 4;

        /// <summary>Sprite column base for the straight-up spray direction.</summary>
        public int upColumn = 8;

        /// <summary>Sprite column base for the shallow-down diagonal spray direction.</summary>
        public int downDiagonalColumn = 12;

        /// <summary>Sprite column base for the straight-down spray direction.</summary>
        public int downColumn = 16;

        /// <summary>Second animation frame that throws a machete, after `triggerFrame`.</summary>
        public int secondTriggerFrame = 3;

        /// <summary>Frame at which the animation restarts for another spray cycle.</summary>
        public int loopFrame = 4;

        /// <summary>Frame at which the spray ends.</summary>
        public int endFrame = 5;

        /// <summary>Frame rate of the restarted first frame of each repeat spray cycle.</summary>
        public float loopFrameRate = 0.02f;

        public BrocheteSpecial()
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
            ownerIsBrochete = owner is Brochete;
            projectile.Initialize(owner);
        }

        private int FireCount
        {
            get
            {
                return ownerIsBrochete ? fireCountRef((Brochete)owner) : fireCount;
            }
            set
            {
                if (ownerIsBrochete)
                {
                    fireCountRef((Brochete)owner) = value;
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
                lastKnifeSprayAngle = knifeSprayAngle = GetKnifeSprayAngle(true);
                FireCount = -1;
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

            if (IsTriggerFrame(triggerFrame) && owner.SpecialAmmo > 0)
            {
                ActivateSpecial();
            }
            if (IsTriggerFrame(secondTriggerFrame) && owner.SpecialAmmo > 0)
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

            if (Mathf.Abs(dir.x) * 0.25f > Mathf.Abs(dir.y))
            {
                int col = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
            }
            else if (Mathf.Abs(dir.x) * 1.3f > Mathf.Abs(dir.y))
            {
                if (dir.y > 0f)
                {
                    int col = upDiagonalColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
                }
                else
                {
                    int col = downDiagonalColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
                }
            }
            else
            {
                if (dir.y > 0f)
                {
                    int col = upColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
                }
                else
                {
                    int col = downColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, hero.SpritePixelHeight * animationRow);
                }
            }
        }

        public override void ActivateSpecial()
        {
            int count = FireCount + 1;
            FireCount = count;
            float targetAngle = GetKnifeSprayAngle(false);
            knifeSprayAngle = Mathf.LerpAngle(knifeSprayAngle, targetAngle, angleLerpSpeed);
            Vector3 knifeSprayDirection = Math.Point3OnCircle(
                (720f + knifeSprayAngle + sprayAngleOffset + (sprayAngleStep1 * (count % 3)) + (sprayAngleStep2 * (count % 6))) / 180f * 3.1415927f, 1f);

            Sound.GetInstance().PlaySoundEffectAt(attackSounds, throwSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            ProjectileController.SpawnProjectileLocally(projectile.basePrefab, owner, X + (knifeSprayDirection.x * projectile.offsetX),
                Y + (knifeSprayDirection.y * projectile.offsetY) + 8f, knifeSprayDirection.x * projectile.speed, knifeSprayDirection.y * projectile.speed, PlayerNum);

            lastKnifeSprayAngle = knifeSprayAngle;
            hero.PressSpecialFacingDirection = 0;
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
            // The game calls `IsLockedInMelee` only from `CheckInput`, right after its `ReleaseFire` check, which a Brochete owner runs on its own counter.
            if (!ownerIsBrochete && !owner.fire && owner.wasFire)
            {
                fireCount = 0;
            }
            return base.HandleIsLockedInMelee(ref result);
        }

        private float GetKnifeSprayAngle(bool useFacing)
        {
            float angle;
            if (owner.right)
            {
                if (owner.up)
                {
                    angle = 45f;
                }
                else if (owner.down)
                {
                    angle = -45f;
                }
                else
                {
                    angle = 0f;
                }
            }
            else if (owner.left)
            {
                if (owner.up)
                {
                    angle = 135f;
                }
                else if (owner.down)
                {
                    angle = -135f;
                }
                else
                {
                    angle = -180f;
                }
            }
            else if (owner.up)
            {
                angle = 90f;
            }
            else if (owner.down)
            {
                angle = -90f;
            }
            else
            {
                if (!useFacing)
                {
                    return knifeSprayAngle;
                }
                angle = owner.transform.localScale.x > 0f ? 0f : -180f;
            }
            return angle;
        }
    }
}
