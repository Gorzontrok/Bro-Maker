using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// B.A. Broracus's headbutt melee. `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, `jumpingAnimationRow` draws only a jumping melee, and the headbutt
    /// always deals 5 damage to a wall, so `terrainDamage` has none either.
    /// </summary>
    [MeleePreset("BaBroracus")]
    public class BaBroracusMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.BaBroracus;

        /// <summary>Reach of the headbutt's doodad damage from its center, horizontally and vertically.</summary>
        public float doodadRange = 6f;

        /// <summary>Door kick range for the punch.</summary>
        public float kickDoorRange = 25f;

        /// <summary>Volume for the alternate melee hit sound.</summary>
        public float hitSoundVolume = 0.5f;

        /// <summary>Volume for the miss sound.</summary>
        public float missSoundVolume = 0.15f;

        /// <summary>
        /// Multiplier applied to a thrown mook's horizontal velocity while not performance enhanced. No effect on a B.A. Broracus bro, whose own class sets a thrown mook's speed.
        /// </summary>
        public float thrownMookXMultiplier = 1.5f;

        /// <summary>
        /// Multiplier applied to a thrown mook's vertical velocity while not performance enhanced. No effect on a B.A. Broracus bro, whose own class sets a thrown mook's speed.
        /// </summary>
        public float thrownMookYMultiplier = 1.2f;

        public BaBroracusMelee()
        {
            meleeType = BroBase.MeleeType.Custom;
            customStart = true;
            punchMovement = false;
            restartFrame = 12;
            animationColumn = 25;
            animationRow = 9;
            animationFrameCount = 9;
            hitFrame = 4;
            endFrame = 7;
            hitFrameCounterDelay = 0.0668f;
            jumpingAnimationRow = 10;
            damage = 6;
            knockbackX = 250f;
            knockbackY = 250f;
            hitRangeX = 19f;
            hitRangeY = 12f;
            hitOffsetX = 7f;
            hitOffsetY = 12f;
            damageType = "Melee";
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                owner.frame = 1;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            if (hero.DoingMelee && owner.frame < restartFrame)
            {
                hero.MeleeFollowUp = true;
            }
            if (!hero.JumpingMelee)
            {
                hero.DashingMelee = true;
                owner.xI = (float)owner.Direction * owner.speed;
            }
            hero.StartMeleeCommon();
        }

        public override void AnimateMelee()
        {
            AnimateMeleeCommonWithFrameRate();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            int num2 = animationRow;
            if (hero.JumpingMelee)
            {
                num2 = jumpingAnimationRow;
            }
            if (owner.frame == hitFrame)
            {
                owner.counter -= hitFrameCounterDelay;
            }
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(num2 * hero.SpritePixelHeight));
            if (owner.frame == hitFrame && !hero.MeleeHasHit)
            {
                Vector3 vector = new Vector3(X + (Direction * hitOffsetX), Y + hitOffsetY, 0f);
                bool flag;
                Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, doodadRange, PlayerNum, out flag, null);
                hero.KickDoors(kickDoorRange);
                if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, vector.x, vector.y, owner.transform.localScale.x * knockbackX, knockbackY,
                        true, false, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    EffectsController.CreateProjectilePopWhiteEffect(X + (owner.width * owner.transform.localScale.x), Y + owner.height + 8f);
                }
                else
                {
                    if (!hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    hero.HasPlayedMissSound = true;
                }
                hero.MeleeChosenUnit = null;
                if (hitTerrain && !hero.MeleeHasHit && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            if (!owner.useNewKnifingFrames)
            {
                if (owner.Y > owner.groundHeight + 1f)
                {
                    hero.ApplyFallingGravity();
                }
            }
            else if (hero.JumpingMelee)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
            }
            else if (hero.DashingMelee)
            {
                if (owner.frame <= 1)
                {
                    owner.xI = 0f;
                    owner.yI = 0f;
                }
                else if (owner.frame <= 4)
                {
                    if (hero.MeleeChosenUnit == null)
                    {
                        owner.xI = owner.speed * 1f * owner.transform.localScale.x;
                        owner.yI = 0f;
                    }
                    else
                    {
                        owner.xI = (owner.speed * 0.5f * owner.transform.localScale.x) + ((hero.MeleeChosenUnit.X - owner.X) * 6f);
                    }
                }
                else if (owner.frame <= 5)
                {
                    owner.xI = owner.speed * 0.3f * owner.transform.localScale.x;
                    hero.ApplyFallingGravity();
                }
                else
                {
                    hero.ApplyFallingGravity();
                }
            }
            else if (owner.Y > owner.groundHeight + 1f)
            {
                hero.CancelMelee();
            }
        }

        public override bool HandleSetupThrownMookVelocity(ref float xI, ref float yI)
        {
            if (!(owner is BaBroracus) && !owner.IsPerformanceEnhanced)
            {
                xI *= thrownMookXMultiplier;
                yI *= thrownMookYMultiplier;
            }
            return base.HandleSetupThrownMookVelocity(ref xI, ref yI);
        }

        public override bool TryMeleeTerrain(int offset, int meleeDamage)
        {
            RaycastHit raycastHit;
            if (!Physics.Raycast(new Vector3(X - (Direction * 4f), Y + 8f, 0f), new Vector3(Direction, 0f, 0f), out raycastHit, (float)(16 + offset), hero.GroundLayer))
            {
                return false;
            }
            Cage cage = raycastHit.collider.GetComponent<Cage>();
            if (cage == null && raycastHit.collider.transform.parent != null)
            {
                cage = raycastHit.collider.transform.parent.GetComponent<Cage>();
            }
            if (cage != null)
            {
                MapController.Damage_Networked(owner, raycastHit.collider.gameObject, cage.health, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y);
                return true;
            }
            MapController.Damage_Networked(owner, raycastHit.collider.gameObject, 5, DamageType.Melee, 0f, 40f, raycastHit.point.x, raycastHit.point.y);
            if (hero.CurrentMeleeType == BroBase.MeleeType.Knife)
            {
                sound.PlaySoundEffectAt(meleeHitTerrainSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
            }
            else
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
            }
            EffectsController.CreateProjectilePopWhiteEffect(X + (owner.width * owner.transform.localScale.x), Y + owner.height + 8f);
            return true;
        }
    }
}
