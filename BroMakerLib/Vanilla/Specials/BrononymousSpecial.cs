using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Bro In Black's neuralizer flash special. The flash plays `specialAttackSounds`.</summary>
    [SpecialPreset("BroInBlack")]
    public class BrononymousSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Brononymous;

        /// <summary>Volume of the neuralizer activation sound.</summary>
        public float specialSoundVolume = 0.3f;

        [JsonIgnore] protected Neuraliser neuraliserPrefab;

        public BrononymousSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Brononymous sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Brononymous;
            if (sourceBro == null)
            {
                return;
            }
            if (neuraliserPrefab == null)
            {
                neuraliserPrefab = sourceBro.neuraliserPrefab;
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                sound.PlaySoundEffectAt(specialAttackSounds, specialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                Neuraliser neuraliser = EffectsController.InstantiateEffect(neuraliserPrefab,
                    owner.transform.position + (Vector3.up * (owner.height + 3f)) + (Vector3.right * owner.transform.localScale.x * 4f), Quaternion.identity) as Neuraliser;
                neuraliser.direction = (int)owner.transform.localScale.x;
                neuraliser.playerNum = PlayerNum;
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
            hero.PressSpecialFacingDirection = 0;
        }
    }
}
