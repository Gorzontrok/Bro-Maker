using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Specials;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Cherry Broling's flip-kick melee, which in the air holds on frame `endFrame` until the bro lands. `frameRate` times the frames from `hitFrame` up to `endFrame` until
    /// the kick connects, the other frames running at 0.025 seconds, and `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames`
    /// have no effect.
    /// </summary>
    [MeleePreset("CherryBroling")]
    public class CherryBrolingMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.CherryBroling;

        /// <summary>The `SoundHolder`'s `alternateMeleeMissSound`, taken from the `SourceBroType` prefab when JSON leaves it unset.</summary>
        public AudioClip[] alternateMeleeMissSounds;

        /// <summary>Whether a successful kick triggers the airborne somersault animation.</summary>
        public bool enableSomersault = true;

        /// <summary>
        /// Sprite sheet row for the somersault animation. No effect on a Cherry Broling bro without a Cherry Broling special, where the kick restarts the bro's own somersault.
        /// </summary>
        public int somersaultAnimationRow = 8;

        /// <summary>
        /// Starting column of the somersault animation. No effect on a Cherry Broling bro without a Cherry Broling special, where the kick restarts the bro's own somersault.
        /// </summary>
        public int somersaultAnimationColumn = 0;

        /// <summary>
        /// Number of somersault animation frames played. No effect on a Cherry Broling bro without a Cherry Broling special, where the kick restarts the bro's own somersault.
        /// </summary>
        public int somersaultFrameCount = 11;

        /// <summary>
        /// Seconds per somersault frame. No effect on a Cherry Broling bro without a Cherry Broling special, where the kick restarts the bro's own somersault.
        /// </summary>
        public float somersaultFrameRate = 0.04f;

        [JsonIgnore] internal bool somersaulting;
        [JsonIgnore] private int somersaultFrame;
        [JsonIgnore] private bool ownerIsCherryBroling;

        public CherryBrolingMelee()
        {
            meleeType = BroBase.MeleeType.FlipKick;
            customStart = true;
            punchMovement = true;
            animationRow = 9;
            animationColumn = 18;
            animationFrameCount = 12;
            frameRate = 0.0167f;
            damage = 8;
            damageType = "Knifed";
            hitRangeX = 10f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 200f;
            knockbackY = 500f;
            hitFrame = 9;
            restartFrame = 10;
            endFrame = 14;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerIsCherryBroling = owner is CherryBroling;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (alternateMeleeMissSounds == null)
            {
                alternateMeleeMissSounds = sourceBro.soundHolder.alternateMeleeMissSound.CloneArray();
            }
        }

        public override void StartMelee()
        {
            if (!hero.DoingMelee || owner.frame > restartFrame)
            {
                if (hero.DoingMelee)
                {
                    owner.frame = 3;
                }
                else
                {
                    owner.frame = 0;
                }
                owner.counter = -0.05f;
                AnimateMelee();
            }
            if (!hero.JumpingMelee)
            {
                hero.DashingMelee = true;
                owner.xI = (float)owner.Direction * owner.speed;
            }
            owner.SetFieldValue("lerpToMeleeTargetPos", 0f);
            hero.DoingMelee = true;
            hero.MeleeHasHit = false;
            hero.PerformedMeleeAttack = false;
            hero.HasPlayedMissSound = false;
            hero.ShowHighFiveAfterMeleeTimer = 0f;
            hero.DeactivateGun();
            hero.SetMeleeType();
            owner.SetFieldValue("meleeStartPos", owner.transform.position);
            AnimateMelee();
        }

        public override void AnimateMelee()
        {
            hero.AnimateMeleeCommon();
            int num = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
            if (owner.frame > 3 && !hero.MeleeHasHit)
            {
                hero.KickDoors(24f);
            }
            if (owner.frame >= hitFrame && owner.frame < endFrame && !hero.MeleeHasHit)
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, X + (float)(owner.Direction * 4), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                Unit unit = Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX),
                    Y + hitOffsetY + (float)(owner.yI >= -60f ? 0 : -6), owner.transform.localScale.x * knockbackX, knockbackY, true, false, owner.IsMine, false, true);
                if (unit)
                {
                    sound.PlaySoundEffectAt(alternateMeleeHitSounds, 1f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    hero.CancelMelee();
                    (hero.SpecialAbility as CherryBrolingSpecial)?.CancelSomersault();
                    if (enableSomersault && ownerIsCherryBroling && !(hero.SpecialAbility is CherryBrolingSpecial))
                    {
                        CherryBrolingSpecial.somersaultingRef((CherryBroling)owner) = true;
                        owner.SetFieldValue("somersaultFrame", 0);
                    }
                    else if (enableSomersault)
                    {
                        somersaulting = true;
                        somersaultFrame = 0;
                    }
                    owner.actionState = ActionState.Jumping;
                    owner.yI = 400f;
                    hero.InvulnerableTime = 0.2f;
                    hero.AnimateJumping();
                }
                else
                {
                    sound.PlaySoundEffectAt(alternateMeleeMissSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.MeleeChosenUnit = null;
                if (hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
                hero.FrameRate = frameRate;
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = endFrame - 1;
                if (owner.IsOnGround())
                {
                    hero.CancelMelee();
                }
            }
        }

        public override void RunMeleeMovement()
        {
            if (hero.JumpingMelee)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
            }
            else if (owner.frame <= 4)
            {
                owner.xI = 0f;
                owner.yI = 0f;
            }
            else if (owner.frame <= 7)
            {
                if (hero.MeleeChosenUnit == null)
                {
                    owner.xI = owner.speed * 1.5f * owner.transform.localScale.x;
                    owner.yI = 50f;
                }
                else
                {
                    owner.xI = (owner.speed * 0.5f * owner.transform.localScale.x) + ((hero.MeleeChosenUnit.X - owner.X) * 6f);
                }
            }
            else if (owner.frame <= 13)
            {
                owner.xI = owner.speed * 0.8f * owner.transform.localScale.x;
                hero.ApplyFallingGravity();
            }
            else
            {
                hero.ApplyFallingGravity();
            }
        }

        internal void CancelSomersault()
        {
            somersaulting = false;
            somersaultFrame = 0;
        }

        public override bool HandleUpdate()
        {
            if (somersaulting && (owner.actionState != ActionState.Jumping || hero.WallDrag))
            {
                CancelSomersault();
            }
            return base.HandleUpdate();
        }

        public override void HandleAfterLand()
        {
            CancelSomersault();
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value)
            {
                CancelSomersault();
            }
            return base.HandleWallDrag(value);
        }

        public override bool HandleAnimateJumping()
        {
            if (!somersaulting)
            {
                return base.HandleAnimateJumping();
            }
            hero.DeactivateGun();
            int col = somersaultAnimationColumn + somersaultFrame;
            hero.Sprite.SetLowerLeftPixel((float)(col * hero.SpritePixelWidth), (float)(somersaultAnimationRow * hero.SpritePixelHeight));
            somersaultFrame++;
            if (somersaultFrame >= somersaultFrameCount)
            {
                somersaulting = false;
            }
            hero.FrameRate = somersaultFrameRate;
            return false;
        }

        public override bool HandleRunFiring()
        {
            if (hero.SpecialAbility is CherryBrolingSpecial)
            {
                return base.HandleRunFiring();
            }
            // The somersault skips the owner's whole RunFiring, since vanilla's gate only blocks Cherry Broling's own shots.
            if (somersaulting)
            {
                if (owner.fire)
                {
                    hero.RollingFrames = 0;
                }
                return false;
            }
            return base.HandleRunFiring();
        }
    }
}
