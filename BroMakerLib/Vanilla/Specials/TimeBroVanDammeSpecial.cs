using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Time Bro Van Damme's bullet-time slow-motion special.</summary>
    [SpecialPreset("TimeBro")]
    public class TimeBroVanDammeSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.TimeBroVanDamme;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (special3Sounds == null)
            {
                special3Sounds = sourceBro.soundHolder.special3Sounds.CloneArray();
            }
        }

        /// <summary>Seconds of slowed game time the slow motion lasts, about this value divided by `timeScale` in real seconds.</summary>
        public float timeBoostDuration = 2f;

        /// <summary>
        /// How long the other players' bros keep their pace through the slow motion, counted at 1.4 times the slowed game time. The owner always keeps its pace, so it has no
        /// effect in deathmatch and Bro Down, where only the owner is boosted.
        /// </summary>
        public float heroBoostDuration = 2.3f;

        /// <summary>Seconds of slowed game time the color shift lasts, about this value divided by `timeScale` in real seconds.</summary>
        public float colorShiftDuration = 2.2f;

        /// <summary>Time scale applied to the game during bullet time.</summary>
        public float timeScale = 0.35f;

        /// <summary>Audio pitch applied during bullet time.</summary>
        public float soundPitch = 0.5f;

        /// <summary>Playback volume for the special activation sound.</summary>
        public float soundVolume = 0.7f;

        /// <summary>Remaining high-five boost time at which the "yeah" sound plays.</summary>
        public float yeahSoundThreshold = 6f;

        /// <summary>Playback volume for the "yeah" sound.</summary>
        public float yeahSoundVolume = 0.4f;

        public AudioClip[] special3Sounds;

        private const float vanillaTimeScale = 0.35f;

        private static readonly AccessTools.FieldRef<float> timeBoostTimeRef = AccessTools.StaticFieldRefAccess<float>(AccessTools.Field(typeof(HeroController), "timeBoostTime"));

        [JsonIgnore] private bool bulletTimeActive;

        public TimeBroVanDammeSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                Sound.GetInstance().PlaySoundEffect(special3Sounds, soundVolume, 1f);
                owner.SpecialAmmo--;
                if (owner.IsMine)
                {
                    timeBoostTimeRef() = timeBoostDuration;
                    Time.timeScale = timeScale;
                    Sound.SetPitch(soundPitch);
                    bulletTimeActive = true;
                    if (!GameModeController.IsDeathMatchMode && GameModeController.GameMode != GameMode.BroDown)
                    {
                        HeroController.TimeBroBoostHeroes(heroBoostDuration);
                    }
                    else
                    {
                        owner.TimeBroBoost(heroBoostDuration);
                    }
                    ColorShiftController.SlowTimeEffect(colorShiftDuration);
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override bool HandleSetDeltaTime()
        {
            hero.LastDeltaTime = hero.DeltaTime;
            if (Time.timeScale > 0f)
            {
                hero.DeltaTime = Mathf.Clamp(Time.deltaTime / Time.timeScale, 0f, 0.04f);
            }
            else
            {
                hero.DeltaTime = 0f;
            }
            return false;
        }

        public override bool HandleSetHighFiveBoostDeltaTime()
        {
            hero.SetDeltaTime();
            float highFiveBoostTime = hero.HighFiveBoostTime;
            if (highFiveBoostTime > yeahSoundThreshold)
            {
                highFiveBoostTime -= hero.DeltaTime;
                hero.HighFiveBoostTime = highFiveBoostTime;
                if (highFiveBoostTime <= yeahSoundThreshold)
                {
                    owner.PlayYeahSound(yeahSoundVolume);
                }
            }
            else
            {
                highFiveBoostTime -= hero.DeltaTime;
                hero.HighFiveBoostTime = highFiveBoostTime;
                if (highFiveBoostTime <= 0f)
                {
                    hero.HighFiveBoostActive = false;
                }
            }
            return false;
        }

        public override void Update()
        {
            base.Update();
            if (bulletTimeActive && timeBoostTimeRef() <= 0f)
            {
                bulletTimeActive = false;
            }
            // Jump cooldowns compare against Time.time, so while this special's bullet time runs slower than vanilla's, exit lerp included, they are rebased to elapse at vanilla's bullet-time rate.
            if (bulletTimeActive && timeScale > 0f && Time.timeScale >= timeScale && Time.timeScale < vanillaTimeScale)
            {
                float compensation = Time.deltaTime * (vanillaTimeScale - Time.timeScale) / Time.timeScale;
                hero.LastJumpTime -= compensation;
                hero.LastButtonJumpTime -= compensation;
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            HeroController.CancelTimeBroBoost();
            return base.HandleDeath(xI, yI, damage);
        }
    }
}
