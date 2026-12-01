using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>Shared base for airdash passives. Extended by: NebroPassive, BroLeePassive.</summary>
    [ConflictsWithPreset("Brocketeer", Scope = ConflictScope.NativeOnly)]
    public abstract class AirdashPassive : PassiveAbility
    {
        public float defaultAirdashDelay = 0.15f;
        public float airdashMaxTime = 0.5f;

        [JsonIgnore] private bool appliedAirdashState;
        [JsonIgnore] private bool originalCanAirdash;
        [JsonIgnore] private float originalAirdashDelay;
        [JsonIgnore] private float originalAirdashMaxTime;

        public override bool HandleUpdate()
        {
            if (!appliedAirdashState)
            {
                originalCanAirdash = hero.CanAirdash;
                originalAirdashDelay = hero.DefaultAirdashDelay;
                originalAirdashMaxTime = owner.airdashMaxTime;

                hero.CanAirdash = true;
                hero.SetAirdashAvailable();
                hero.DefaultAirdashDelay = defaultAirdashDelay;
                owner.airdashMaxTime = airdashMaxTime;
                appliedAirdashState = true;
            }
            return base.HandleUpdate();
        }

        public override void Cleanup()
        {
            if (owner == null || !appliedAirdashState)
            {
                return;
            }
            hero.CanAirdash = originalCanAirdash;
            hero.DefaultAirdashDelay = originalAirdashDelay;
            owner.airdashMaxTime = originalAirdashMaxTime;
            appliedAirdashState = false;
        }

        public override bool HandlePressHighFiveMelee(ref bool forceHighFive)
        {
            bool wasHighFive = hero.WasHighFive;
            if (owner.up && hero.CanAirDash(DirectionEnum.Up))
            {
                if (!wasHighFive)
                {
                    hero.Airdash(true);
                }
                return false;
            }
            if (owner.right && hero.CanAirDash(DirectionEnum.Right))
            {
                if (!wasHighFive)
                {
                    hero.Airdash(true);
                }
                return false;
            }
            if (owner.left && hero.CanAirDash(DirectionEnum.Left))
            {
                if (!wasHighFive)
                {
                    hero.Airdash(true);
                }
                return false;
            }
            if (owner.down && hero.CanAirDash(DirectionEnum.Down))
            {
                if (!wasHighFive)
                {
                    hero.Airdash(true);
                }
                return false;
            }
            if (hero.AirdashTime > 0f)
            {
                return false;
            }
            forceHighFive = false;
            return base.HandlePressHighFiveMelee(ref forceHighFive);
        }

        /// <summary>On a `BroctorDeath`, `BroLee` or `TheBrode` bro, a fire press ends the airdash.</summary>
        public override bool HandleStartFiring()
        {
            if (owner is BrocSnipes)
            {
                hero.AirdashTime = 0f;
            }
            return base.HandleStartFiring();
        }

        /// <summary>On a `SnakeBroskin` bro an airdash's start closes the glider, and on a `SethBrondle` bro it ends the hover.</summary>
        public override bool HandleAirDashLeft()
        {
            CloseOwnerGliderOrHover();
            return base.HandleAirDashLeft();
        }

        /// <summary>Variant of `HandleAirDashLeft`.</summary>
        public override bool HandleAirDashRight()
        {
            CloseOwnerGliderOrHover();
            return base.HandleAirDashRight();
        }

        /// <summary>Variant of `HandleAirDashLeft`.</summary>
        public override bool HandleAirDashDown()
        {
            CloseOwnerGliderOrHover();
            return base.HandleAirDashDown();
        }

        /// <summary>Variant of `HandleAirDashLeft`.</summary>
        public override void HandleAfterAirDashUp()
        {
            CloseOwnerGliderOrHover();
        }

        private void CloseOwnerGliderOrHover()
        {
            if (owner is SnakeBroskin)
            {
                owner.CallMethod("DeactivateGlider");
            }
            else if (owner is BrondleFly)
            {
                Traverse.Create(owner).Property("IsHovering").SetValue(false);
            }
        }
    }
}
