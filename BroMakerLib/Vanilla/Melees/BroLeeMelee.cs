using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>Bro Lee's knife melee.</summary>
    [MeleePreset("BroLee")]
    public class BroLeeMelee : KnifeMelee
    {
        protected override HeroType SourceBroType => HeroType.BroLee;
    }
}
