using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Lee Broxmas's knife melee.</summary>
    [MeleePreset("LeeBroxmas")]
    public class LeeBroxmasMelee : KnifeMelee
    {
        protected override HeroType SourceBroType => HeroType.LeeBroxmas;
    }
}
