using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Effects;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>`BroveHeart`'s freedom-cry hero-boost special.</summary>
    [SpecialPreset("BroHeart")]
    public class BroveHeartSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroveHeart;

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
            if (attack4Sounds == null)
            {
                attack4Sounds = sourceBro.soundHolder.attack4Sounds.CloneArray();
            }
            faderSpritePrefab = sourceBro.faderSpritePrefab;
            BroveHeart broveHeart = sourceBro as BroveHeart;
            if (broveHeart == null)
            {
                return;
            }
            freedomBubblePrefab = broveHeart.freedomBubble;
        }

        /// <summary>Length of the boost given to every living player's bro, counted at 1.2 times game time, or 1.4 times during slow motion.</summary>
        public float heroBoostDuration = 5f;

        /// <summary>
        /// Length of the freedom cry, counted in the bro's own time, which runs at 1.2 times game time while its own boost lasts, or 1.4 times during slow motion.
        /// </summary>
        public float specialDuration = 6.7f;

        /// <summary>Starting radius of the enemy panic wave.</summary>
        public float initialScareRadius = 24f;

        /// <summary>Radius at which the panic wave stops growing, passed by less than `scareRadiusGrowth` when the growth steps don't land on it.</summary>
        public float maxScareRadius = 96f;

        /// <summary>Time in seconds between successive panic pulses.</summary>
        public float scareInterval = 0.0667f;

        /// <summary>Radius the panic wave grows by per pulse while expanding, and shrinks by while winding down.</summary>
        public float scareRadiusGrowth = 4f;

        /// <summary>Remaining special time at which the panic radius starts shrinking instead of growing.</summary>
        public float scareRadiusShrinkThreshold = 2f;

        /// <summary>Target radius the panic wave shrinks toward during the wind-down phase.</summary>
        public float shrinkRadius = 32f;

        /// <summary>Time in seconds between each freedom-bubble trail effect instance.</summary>
        public float trailInterval = 0.1f;

        /// <summary>Volume of the freedom cry.</summary>
        public float audioVolume = 0.45f;

        /// <summary>Pitch of the freedom cry at normal time scale.</summary>
        public float audioPitch = 0.87f;

        /// <summary>Volume of the wind-down sound played `attack4SoundTime` before the freedom cry ends.</summary>
        public float attack4SoundVolume = 0.33f;

        /// <summary>Pitch of the wind-down sound played `attack4SoundTime` before the freedom cry ends.</summary>
        public float attack4SoundPitch = 0.9f;

        /// <summary>Time before the end of the special at which the wind-down sound plays.</summary>
        public float attack4SoundTime = 1.7f;

        /// <summary>Lifetime in seconds of the freedom bubble.</summary>
        public float bubbleLife = 4f;

        public AudioClip[] attack4Sounds;
        public AudioClip[] special3Sounds;
        private static readonly AccessTools.FieldRef<BroveHeart, float> broveHeartSpecialTimeRef = AccessTools.FieldRefAccess<BroveHeart, float>("broveheartSpecialTime");

        private static readonly System.Action<int, int> setAvatarFrame =
            AccessTools.MethodDelegate<System.Action<int, int>>(AccessTools.Method(typeof(HeroController), "SetAvatarFrame", new[] { typeof(int), typeof(int) }));

        [JsonIgnore] private BroveHeart ownerAsBroveHeart;
        [JsonIgnore] private float broveheartSpecialTime;
        [JsonIgnore] private float specialScareDelay;
        [JsonIgnore] private float specialScareRadius;
        [JsonIgnore] private float trailDelay;
        [JsonIgnore] private int trailCount;
        [JsonIgnore] private float avatarAnimDelay = 0.05f;
        [JsonIgnore] private int avatarFrame;
        [JsonIgnore] private AudioSource freedomCryAudio;
        [JsonIgnore] private ReactionBubble freedomBubble;
        [JsonIgnore] private ReactionBubble freedomBubblePrefab;
        [JsonIgnore] private bool resolvedBubble;
        [JsonIgnore] private SpriteSM faderSpritePrefab;
        [JsonIgnore] private List<IPoolableEffect> bubbleFaderEffects = new List<IPoolableEffect>();

        public BroveHeartSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerAsBroveHeart = owner as BroveHeart;
            freedomCryAudio = owner.gameObject.AddComponent<AudioSource>();
            freedomCryAudio.rolloffMode = AudioRolloffMode.Linear;
            freedomCryAudio.minDistance = 550f;
            freedomCryAudio.maxDistance = 600f;
            freedomCryAudio.spatialBlend = 1f;
            freedomCryAudio.volume = audioVolume;
            freedomCryAudio.dopplerLevel = 0f;
            freedomCryAudio.pitch = audioPitch;
            if (special3Sounds != null && special3Sounds.Length > 0)
            {
                freedomCryAudio.clip = special3Sounds[Random.Range(0, special3Sounds.Length)];
            }
            freedomCryAudio.loop = false;
            freedomCryAudio.playOnAwake = false;
            freedomCryAudio.Stop();
        }

        private ReactionBubble GetFreedomBubble()
        {
            if (!resolvedBubble)
            {
                resolvedBubble = true;
                BroveHeart broveHeart = owner as BroveHeart;
                if (broveHeart != null)
                {
                    freedomBubble = broveHeart.freedomBubble;
                }
                else
                {
                    if (freedomBubblePrefab != null)
                    {
                        freedomBubble = Object.Instantiate(freedomBubblePrefab, owner.transform);
                        freedomBubble.transform.localPosition = freedomBubblePrefab.transform.localPosition;
                        freedomBubble.RefreshYStart();
                        freedomBubble.gameObject.SetActive(false);
                    }
                }
            }
            return freedomBubble;
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                freedomCryAudio.time = 0f;
                freedomCryAudio.Play();
                owner.SpecialAmmo--;
                specialScareDelay = 0.15f;
                HeroController.BoostHeroes(heroBoostDuration);
                ReturnBubbleFaderEffects();
                broveheartSpecialTime = specialDuration;
                specialScareRadius = initialScareRadius;
                ReactionBubble bubble = GetFreedomBubble();
                if (bubble != null)
                {
                    bubble.ShowBubble();
                    bubble.life = bubbleLife;
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override void Update()
        {
            if (owner.health > 0 && broveheartSpecialTime > 0f)
            {
                freedomCryAudio.pitch = 0.42f + (audioPitch - 0.87f) + (0.45f * Time.timeScale);
                broveheartSpecialTime -= hero.DeltaTime;
                if (broveheartSpecialTime <= 0f)
                {
                    ReturnBubbleFaderEffects();
                    HeroController.SetAvatarCalm(PlayerNum, true);
                }
                specialScareDelay -= hero.DeltaTime;
                trailDelay -= hero.DeltaTime;
                if (broveheartSpecialTime < attack4SoundTime && broveheartSpecialTime + hero.DeltaTime >= attack4SoundTime)
                {
                    Sound.GetInstance().PlaySoundEffectAt(attack4Sounds, attack4SoundVolume, owner.transform.position, attack4SoundPitch + owner.pitchShiftAmount);
                }
                if (trailDelay < 0f && broveheartSpecialTime > 0.6f)
                {
                    ReactionBubble bubble = GetFreedomBubble();
                    if (faderSpritePrefab != null && bubble != null)
                    {
                        trailCount++;
                        FaderSpriteBroveHeart component = faderSpritePrefab.GetComponent<FaderSpriteBroveHeart>();
                        if (component != null)
                        {
                            FaderSpriteBroveHeart fader =
                                EffectsController.InstantiateEffect(component, bubble.transform.position + (Vector3.forward * 3f), owner.transform.rotation) as
                                    FaderSpriteBroveHeart;
                            if (fader != null)
                            {
                                bubbleFaderEffects.Add(fader);
                                fader.SetMaterial(bubble.GetComponent<Renderer>().material, bubble.GetComponent<SpriteSM>().lowerLeftPixel,
                                    bubble.GetComponent<SpriteSM>().pixelDimensions, bubble.GetComponent<SpriteSM>().offset);
                                fader.growToSize = 1.4f;
                                fader.transform.parent = bubble.transform;
                                int num = trailCount % 3;
                                if (num == 0)
                                {
                                    fader.SetColor(Color.red);
                                }
                                else if (num == 1)
                                {
                                    fader.SetColor(Color.white);
                                }
                                else if (num == 2)
                                {
                                    fader.SetColor(Color.blue);
                                }
                            }
                        }
                    }
                    trailDelay = trailInterval;
                }
                if (specialScareDelay < 0f)
                {
                    SortOfFollow.Shake(0.15f);
                    specialScareDelay = scareInterval;
                    for (int i = 0; i < 4; i++)
                    {
                        if (HeroController.IsPlaying(i) && HeroController.players[i] != null && HeroController.players[i].character != null && HeroController.players[i].IsAlive())
                        {
                            Map.PanicUnits(HeroController.players[i].character.X, HeroController.players[i].character.Y, specialScareRadius, 1f, false, false);
                            i = 5;
                            if (broveheartSpecialTime > scareRadiusShrinkThreshold)
                            {
                                if (specialScareRadius < maxScareRadius)
                                {
                                    specialScareRadius += scareRadiusGrowth;
                                }
                            }
                            else if (specialScareRadius > shrinkRadius)
                            {
                                specialScareRadius -= scareRadiusGrowth;
                            }
                        }
                    }
                    if (GameModeController.IsDeathMatchMode || GameModeController.GameMode == GameMode.BroDown)
                    {
                        Map.StunUnits(PlayerNum, X, Y, specialScareRadius, 0.4f);
                    }
                }
            }
        }

        public override bool HandleRunAvatarFiring()
        {
            if (broveheartSpecialTime <= 0f || owner.health <= 0)
            {
                return base.HandleRunAvatarFiring();
            }
            avatarAnimDelay -= hero.DeltaTime;
            if (avatarAnimDelay < 0f)
            {
                avatarAnimDelay = 0.05f;
                avatarFrame = (avatarFrame + 1) % 4;
            }
            setAvatarFrame(PlayerNum, 4 + avatarFrame);
            return false;
        }

        public override bool HandleRunGun()
        {
            if (ownerAsBroveHeart != null)
            {
                // Set only across RunGun so BroveHeart's sword speed-up reads it without its own Update re-arming the special.
                broveHeartSpecialTimeRef(ownerAsBroveHeart) = broveheartSpecialTime;
            }
            return base.HandleRunGun();
        }

        public override void HandleAfterRunGun()
        {
            if (ownerAsBroveHeart != null)
            {
                broveHeartSpecialTimeRef(ownerAsBroveHeart) = 0f;
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            ReturnBubbleFaderEffects();
            return base.HandleDeath(xI, yI, damage);
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            freedomCryAudio.Stop();
        }

        private void ReturnBubbleFaderEffects()
        {
            for (int i = 0; i < bubbleFaderEffects.Count; i++)
            {
                bubbleFaderEffects[i].EffectDie();
            }
            bubbleFaderEffects.Clear();
        }

        public override void Cleanup()
        {
            if (freedomCryAudio != null)
            {
                Object.Destroy(freedomCryAudio);
            }
            if (freedomBubble != null && !(owner is BroveHeart))
            {
                Object.Destroy(freedomBubble.gameObject);
            }
        }
    }
}
