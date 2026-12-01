using BroMakerLib.Attributes;
using UnityEngine;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>
    /// Bro Lee's airdash. It draws its dash frames from row `animationRow` at its own column fields, so `animationColumn`, `animationFrameCount` and `frameRate` have no
    /// effect.
    /// </summary>
    [PassivePreset("BroLee")]
    public class BroLeePassive : AirdashPassive
    {
        protected override HeroType SourceBroType => HeroType.BroLee;

        protected override bool IsOwnerRedundant(BroBase owner) => owner is BroLee;

        /// <summary>Fraction of `airdashMaxTime` used for upward dash duration.</summary>
        public float upDashTimeMultiplier = 0.5f;

        /// <summary>
        /// When true, the airdash draws Bro Lee's frames from row `animationRow` at the dash columns below, and when false, the game's own airdash frames.
        /// </summary>
        public bool enableCustomAirdashAnimation = true;

        public int upDashColumn = 1;
        public int downDashColumn = 2;
        public int horizontalDashColumn = 0;
        public int horizontalDashWindupColumn = 18;

        /// <summary>Vertical speed at or below which the custom down-dash shows its own frame instead of the jumping frames.</summary>
        public float downDashSlowThreshold = -50f;

        public AudioClip[] specialAttackSounds;

        public BroLeePassive()
        {
            defaultAirdashDelay = 0.075f;
            airdashMaxTime = 0.225f;
            animationRow = 6;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BroLee sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroLee;
            if (sourceBro == null)
            {
                return;
            }
            if (specialAttackSounds == null)
            {
                specialAttackSounds = sourceBro.soundHolder.specialAttackSounds.CloneArray();
            }
        }

        public override bool HandlePlayAidDashSound()
        {
            if (specialAttackSounds != null && specialAttackSounds.Length > 0)
            {
                sound.PlaySoundEffectAt(specialAttackSounds, 0.5f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            }
            return false;
        }

        public override bool HandleAirDashLeft()
        {
            ResetAirAttacks();
            return base.HandleAirDashLeft();
        }

        public override bool HandleAirDashRight()
        {
            ResetAirAttacks();
            return base.HandleAirDashRight();
        }

        public override bool HandleAirDashDown()
        {
            ResetAirAttacks();
            return base.HandleAirDashDown();
        }

        public override void HandleAfterAirDashUp()
        {
            base.HandleAfterAirDashUp();
            ResetAirAttacks();
            hero.AirdashTime = owner.airdashMaxTime * upDashTimeMultiplier;
        }

        private void ResetAirAttacks()
        {
            BrocSnipes brocSnipes = owner as BrocSnipes;
            if (brocSnipes != null)
            {
                brocSnipes.hasAttackedDownwards = false;
                brocSnipes.hasAttackedForwards = false;
                brocSnipes.hasAttackedUpwards = false;
            }
        }

        public override bool HandleAnimateAirdash()
        {
            if (!enableCustomAirdashAnimation)
            {
                return base.HandleAnimateAirdash();
            }

            DirectionEnum direction = hero.AirdashDirection;
            switch (direction)
            {
                case DirectionEnum.Up:
                    hero.DeactivateGun();
                    hero.Sprite.SetLowerLeftPixel((float)(upDashColumn * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
                    return false;
                case DirectionEnum.Down:
                    if (owner.yI > downDashSlowThreshold)
                    {
                        hero.AnimateJumping();
                    }
                    else
                    {
                        hero.DeactivateGun();
                        hero.Sprite.SetLowerLeftPixel((float)(downDashColumn * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
                    }
                    return false;
                case DirectionEnum.Left:
                case DirectionEnum.Right:
                    hero.DeactivateGun();
                    float airDashDelay = hero.AirDashDelay;
                    int col = airDashDelay > 0f ? horizontalDashWindupColumn : horizontalDashColumn;
                    hero.Sprite.SetLowerLeftPixel((float)(col * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
                    return false;
                default:
                    return base.HandleAnimateAirdash();
            }
        }
    }
}
