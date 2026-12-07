using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Broniversal Soldier's split-kick melee. `animationFrameCount`, `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect, `hitFrameCounterDelay` pauses only a
    /// jumping kick in the air, and the kick force is `knockbackX` plus the bro's horizontal speed, which the game works out instead on a Time Bro, Broniversal Soldier or Van
    /// Damme bro. On a jumping kick made while falling that isn't a split kick, `knockbackY` pushes down instead of up.
    /// </summary>
    [MeleePreset("BroniversalSoldier")]
    public class BroniversalSoldierMelee : SplitKickMelee
    {
        protected override HeroType SourceBroType => HeroType.BroniversalSoldier;
    }
}
