using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Dirty Brory's punch melee. `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect.</summary>
    [MeleePreset("DirtyBrory")]
    public class DirtyHarryMelee : PunchMelee
    {
        protected override HeroType SourceBroType => HeroType.DirtyHarry;
    }
}
