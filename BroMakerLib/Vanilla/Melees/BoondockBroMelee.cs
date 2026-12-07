using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Boondock Bros' pistol-whip melee. `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have no effect.
    /// </summary>
    [MeleePreset("BoondockBros")]
    public class BoondockBroMelee : PistolWhipMelee
    {
        protected override HeroType SourceBroType => HeroType.BoondockBros;
    }
}
