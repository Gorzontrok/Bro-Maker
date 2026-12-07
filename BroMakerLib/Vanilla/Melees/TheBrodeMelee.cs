using BroMakerLib.Attributes;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// The Brode's throwing-knife melee. It deals no hit of its own, so `hitFrame` sets the frame the knife is thrown on and `damage`, `damageType`, `knockbackX`,
    /// `knockbackY`, `hitRangeX`, `hitRangeY`, `hitOffsetX`, `hitOffsetY`, `hitTerrain`, `terrainDamage`, `hitFrameCounterDelay`, `attackOnFollowUpFrames`,
    /// `jumpingAnimationRow` and `jumpingAnimationColumn` have no effect.
    /// </summary>
    [MeleePreset("TheBrode")]
    public class TheBrodeMelee : KnifeThrowMelee
    {
        protected override HeroType SourceBroType => HeroType.TheBrode;

        public TheBrodeMelee()
        {
            meleeType = BroBase.MeleeType.Custom;
            customStart = true;
            punchMovement = false;
            animationRow = 9;
            resetValuesOnFollowUp = false;
        }

        protected override Projectile GetKnifePrefab()
        {
            TheBrode sourceBro = HeroController.GetHeroPrefab(SourceBroType) as TheBrode;
            return sourceBro != null ? sourceBro.throwingKnife : null;
        }
    }
}
