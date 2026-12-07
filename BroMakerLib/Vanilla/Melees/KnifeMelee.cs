using BroMakerLib.Abilities;
using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Shared base for knife melee. Used by: Rambro, Brommando, Brononymous, Nebro, EllenRipbro, BroneyRoss, BronnarJensen, BroCeasar, TrentBroser, BrocSnipes, TollBroad,
    /// Predabro, BrondleFly, ScorpionBro, DemolitionBro. Extended by: BroLeeMelee, LeeBroxmasMelee.
    /// </summary>
    [MeleePreset("KnifeMelee")]
    public class KnifeMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.Rambro;
    }
}
