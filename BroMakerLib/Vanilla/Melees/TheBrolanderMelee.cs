using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Specials;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// The Brolander's electric punch melee. `jumpingAnimationRow`, `jumpingAnimationColumn` and `attackOnFollowUpFrames` have no effect, and `damage`, `damageType`,
    /// `knockbackX` and `knockbackY` apply only while the bro holds fewer than two specials, `chargedDamage`, plasma damage, `chargedKnockbackX` and `chargedKnockbackY`
    /// replacing them from two on.
    /// </summary>
    [MeleePreset("TheBrolander")]
    public class TheBrolanderMelee : PunchMelee
    {
        protected override HeroType SourceBroType => HeroType.TheBrolander;

        /// <summary>
        /// Charge accumulated per second toward the electric punch threshold, multiplied by one plus 0.2 for each point of a kill count: a `TheBrolander` bro's own `enemiesSlain`,
        /// else an attached `TheBrolanderSpecial`'s count, else the melee's own count of the bro's kills, weighted as that special weighs them.
        /// </summary>
        public float electricPunchChargeRate = 1f;

        /// <summary>Charge level required to trigger the electric burst on punch.</summary>
        public float electricPunchChargeThreshold = 1.5f;

        /// <summary>Damage dealt by the electric burst to each unit hit.</summary>
        public int electricPunchDamage = 1;

        /// <summary>Horizontal range of the electric burst hit detection.</summary>
        public float electricPunchRangeX = 22f;

        /// <summary>Vertical range of the electric burst hit detection.</summary>
        public float electricPunchRangeY = 14f;

        /// <summary>Damage dealt by the punch when special ammo is 2 or more (charged state).</summary>
        public int chargedDamage = 15;

        /// <summary>Horizontal knockback applied to the target when punching in charged state.</summary>
        public float chargedKnockbackX = 250f;

        /// <summary>Vertical knockback applied to the target when punching in charged state.</summary>
        public float chargedKnockbackY = 250f;

        /// <summary>Horizontal offset from the bro, in the facing direction, where the punch burst, doodad damage, and zap originate.</summary>
        public float burstOffsetX = 8f;

        public TheBrolanderMelee()
        {
            damage = 5;
            knockbackX = 120f;
            knockbackY = 100f;
            hitRangeX = 14f;
            hitRangeY = 16f;
            hitOffsetX = 13f;
            hitOffsetY = 0f;
        }

        [JsonIgnore] private ElectricZap zapper;
        [JsonIgnore] private float electricPunchCharge = 1f;
        [JsonIgnore] private TheBrolander ownerAsBrolander;
        [JsonIgnore] private int enemiesSlain;

        private static readonly AccessTools.FieldRef<TheBrolander, int> enemiesSlainRef = AccessTools.FieldRefAccess<TheBrolander, int>("enemiesSlain");

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();

            TheBrolander sourceBro = HeroController.GetHeroPrefab(SourceBroType) as TheBrolander;
            if (sourceBro != null)
            {
                zapper = sourceBro.zapper;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerAsBrolander = owner as TheBrolander;
        }

        public override void Update()
        {
            TheBrolanderSpecial special = hero.SpecialAbility as TheBrolanderSpecial;
            int slain = ownerAsBrolander != null ? enemiesSlainRef(ownerAsBrolander) : special != null ? special.enemiesSlain : enemiesSlain;
            electricPunchCharge += hero.DeltaTime * electricPunchChargeRate * (1f + ((float)slain * 0.2f));
        }

        /// <summary>
        /// Counts the kills credited to the bro, weighted as The Brolander's sword weighs them, toward the charge rate of a bro that is neither The Brolander nor holding its
        /// special.
        /// </summary>
        public override void HandleAfterReceiveHeroKillReport(KillData killData)
        {
            enemiesSlain += TheBrolanderSpecial.KillReportWeight(killData, owner, hero);
        }

        protected override void PerformPunchAttack(bool shouldTryHitTerrain, bool playMissSound)
        {
            float num = burstOffsetX;
            Vector3 vector = new Vector3(owner.X + ((float)owner.Direction * num), owner.Y, 0f);
            bool flag;
            Map.DamageDoodads(3, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, owner.playerNum, out flag, null);
            hero.KickDoors(kickRange);
            int specialAmmo = hero.SpecialAmmoField;
            int num2 = specialAmmo < 2 ? damage : chargedDamage;
            DamageType damageType = specialAmmo < 2 ? parsedDamageType : DamageType.Plasma;
            float num3 = (float)(specialAmmo < 2 ? knockbackX : chargedKnockbackX);
            float kbY = specialAmmo < 2 ? knockbackY : chargedKnockbackY;
            if (Map.HitClosestUnit(owner, owner.playerNum, num2, damageType, hitRangeX, hitRangeY, owner.X + ((float)owner.Direction * hitOffsetX), owner.Y + hitOffsetY,
                    owner.transform.localScale.x * num3, kbY, true, false, owner.IsMine, false, true))
            {
                sound.PlaySoundEffectAt(alternateMeleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                hero.MeleeHasHit = true;
                EffectsController.CreateProjectilePopWhiteEffect(owner.X + ((owner.width + 4f) * owner.transform.localScale.x), owner.Y + owner.height + 4f);
            }
            else
            {
                if (playMissSound && !hero.HasPlayedMissSound)
                {
                    sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.HasPlayedMissSound = true;
            }
            if (electricPunchCharge > electricPunchChargeThreshold)
            {
                electricPunchCharge = 0f;
                FullScreenFlashEffect.FlashLightning(0.3f);
                if (!Map.HitAllLivingUnits(owner, owner.playerNum, electricPunchDamage, DamageType.Shock, electricPunchRangeX, electricPunchRangeY, vector.x, vector.y,
                        (float)(owner.Direction * 100), 50f, true, false))
                {
                    if (playMissSound && !hero.HasPlayedMissSound)
                    {
                        sound.PlaySoundEffectAt(missSounds, missSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                        hero.HasPlayedMissSound = true;
                    }
                }
                if (zapper != null)
                {
                    zapper.Create(vector + (Vector3.up * 10f), vector + new Vector3((float)(owner.Direction * 17), 4f, 0f),
                        new DamageObject(1, DamageType.Shock, 0f, 0f, owner.X, owner.Y, owner), null, null, -1, -1, 0);
                }
            }
            hero.MeleeChosenUnit = null;
            if (!hero.MeleeHasHit && hitTerrain && shouldTryHitTerrain && TryMeleeTerrain(0, terrainDamage))
            {
                hero.MeleeHasHit = true;
            }
        }
    }
}
