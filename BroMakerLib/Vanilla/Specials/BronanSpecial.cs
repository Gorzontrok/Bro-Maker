using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bronan's leaping shockwave smash. `frameRate`, `blockMovement`, `deactivateGun` and `instantUse` have no effect, `triggerFrame` is the frame the leap's animation loops
    /// back from until the bro lands, where the shockwave fires, and `animationFrameCount` only caps the sprite column, as the special ends at `endFrame`.
    /// </summary>
    [SpecialPreset("Bronan")]
    public class BronanSpecial : ShockwaveSpecial
    {
        protected override bool OwnerIsSourceBro => owner is BronanTheBrobarian;

        public override bool HandleCheckForTraps()
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleRunGun()
        {
            // Bronan's own gun code skips itself on the bro's own special flag, not on an attached special's state.
            return !hero.UsingSpecial || !(owner is BronanTheBrobarian);
        }
    }
}
