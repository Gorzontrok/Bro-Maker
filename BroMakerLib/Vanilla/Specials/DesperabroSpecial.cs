using System;
using System.Reflection.Emit;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Desperabro's mariachi-serenade then blinding shockwave special. The serenade outlasts the special animation and always hides the gun, so `blockMovement` and
    /// `deactivateGun` act only during that animation.
    /// </summary>
    [SpecialPreset("Desperabro")]
    public class DesperabroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Desperabro;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (special4Sounds == null)
            {
                special4Sounds = sourceBro.soundHolder.special4Sounds.CloneArray();
            }
        }

        /// <summary>
        /// Distance to either side of the bro and above and below it, plus each enemy's own size, within which enemies are blinded when the serenade ends.
        /// </summary>
        public float blindRange = 200f;

        /// <summary>Duration in seconds of the blindness applied to affected enemies.</summary>
        public float blindDuration = 9f;

        /// <summary>Distance the shockwave released at the end of the serenade travels along the ground.</summary>
        public float shockwaveRange = 64f;

        /// <summary>
        /// Horizontal radius within which enemies are forced to dance during the serenade. It can't make the dance smaller than the game's own near the two mariachi bros, or
        /// around a Desperabro bro.
        /// </summary>
        public float danceRange = 200f;

        /// <summary>
        /// Vertical radius within which enemies are forced to dance during the serenade. It can't make the dance smaller than the game's own near the two mariachi bros, or around
        /// a Desperabro bro.
        /// </summary>
        public float danceYRange = 64f;

        /// <summary>
        /// Duration of each forced dance burst applied to nearby enemies. Each burst replaces the enemy's current one. The game's own bursts of 0.2 seconds also reach enemies
        /// around a Desperabro bro for the whole serenade, and enemies near each mariachi bro until the serenade ends or the mariachi bro or the bro that summoned it dies.
        /// </summary>
        public float danceDuration = 0.2f;

        /// <summary>
        /// Time in seconds between successive dance pulses. It can't make the dance rarer than the game's own near the two mariachi bros, or around a Desperabro bro.
        /// </summary>
        public float danceInterval = 0.0334f;

        /// <summary>Time in seconds after which the serenade automatically triggers the shockwave if not manually ended.</summary>
        public float serenadeAutoFinishTime = 4.2f;

        /// <summary>
        /// Pixel step between guitar sprite cells horizontally, which picks the cell without changing the size of the cell drawn. No effect on a Desperabro bro, whose own class
        /// animates the guitar.
        /// </summary>
        public float guitarSpritePixelWidth;

        /// <summary>
        /// Pixel step between guitar sprite cells vertically, which picks the cell without changing the size of the cell drawn. No effect on a Desperabro bro, whose own class
        /// animates the guitar.
        /// </summary>
        public float guitarSpritePixelHeight;

        /// <summary>Sprite sheet row holding the guitar strum animation. No effect on a Desperabro bro, whose own class animates the guitar.</summary>
        public int guitarSpriteRow;

        /// <summary>Number of frames in the guitar strum animation. No effect on a Desperabro bro, whose own class animates the guitar.</summary>
        public int guitarAnimationFrameCount;

        /// <summary>Seconds between guitar strum animation frames. No effect on a Desperabro bro, whose own class animates the guitar.</summary>
        public float guitarFrameRate;

        public AudioClip[] special4Sounds;
        [JsonIgnore] private bool isSerenading;
        [JsonIgnore] private bool originalCanDuck;
        [JsonIgnore] private bool originalCanWallClimb;

        [JsonIgnore] private float serenadeTimer;
        [JsonIgnore] private float attractCounter;
        [JsonIgnore] private float guitarSpriteCounter;
        [JsonIgnore] private int guitarSpriteFrame;
        [JsonIgnore] private Desperabro campaBro;
        [JsonIgnore] private Desperabro quinoBro;
        [JsonIgnore] private Desperabro ownerAsDesperabro;
        [JsonIgnore] private AudioSource serenadeAudio;
        [JsonIgnore] private ParticleSystem musicParticles;
        [JsonIgnore] private SpriteSM guitarGunSprite;

        private static readonly Action<Desperabro, TestVanDammeAnim> _setMariachiSummoner;
        private static readonly Action<Desperabro, float> _setSerenadeTimer;

        static DesperabroSpecial()
        {
            DynamicMethod dm = new DynamicMethod("SetMariachiSummoner", null, new[] { typeof(Desperabro), typeof(TestVanDammeAnim) }, typeof(Desperabro).Module, true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            // Stores a TestVanDammeAnim into the Desperabro-typed `desperabro` field.
            il.Emit(OpCodes.Stfld, AccessTools.Field(typeof(Desperabro), "desperabro"));
            il.Emit(OpCodes.Ret);
            _setMariachiSummoner = (Action<Desperabro, TestVanDammeAnim>)dm.CreateDelegate(typeof(Action<Desperabro, TestVanDammeAnim>));

            DynamicMethod serenadeTimerSetter = new DynamicMethod("SetSerenadeTimer", null, new[] { typeof(Desperabro), typeof(float) }, typeof(Desperabro).Module, true);
            ILGenerator serenadeTimerIl = serenadeTimerSetter.GetILGenerator();
            serenadeTimerIl.Emit(OpCodes.Ldarg_0);
            serenadeTimerIl.Emit(OpCodes.Ldarg_1);
            serenadeTimerIl.Emit(OpCodes.Stfld, AccessTools.Field(typeof(Desperabro), "serenadeTimer"));
            serenadeTimerIl.Emit(OpCodes.Ret);
            _setSerenadeTimer = (Action<Desperabro, float>)serenadeTimerSetter.CreateDelegate(typeof(Action<Desperabro, float>));
        }

        public DesperabroSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
            triggerFrame = 4;
            guitarSpritePixelWidth = 32f;
            guitarSpritePixelHeight = 32f;
            guitarSpriteRow = 1;
            guitarAnimationFrameCount = 27;
            guitarFrameRate = 0.0334f;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            ownerAsDesperabro = owner as Desperabro;
            if (ownerAsDesperabro != null)
            {
                musicParticles = ownerAsDesperabro.musicParticles;
                guitarGunSprite = ownerAsDesperabro.guitarGunSprite;
            }
            else
            {
                Desperabro prefab = HeroController.GetHeroPrefab(HeroType.Desperabro) as Desperabro;
                if (prefab != null)
                {
                    if (prefab.musicParticles != null)
                    {
                        musicParticles = Object.Instantiate(prefab.musicParticles, owner.transform);
                        musicParticles.transform.localPosition = prefab.musicParticles.transform.localPosition;
                        musicParticles.Stop();
                    }
                    if (prefab.guitarGunSprite != null)
                    {
                        guitarGunSprite = Object.Instantiate(prefab.guitarGunSprite, owner.transform);
                        guitarGunSprite.transform.localPosition = prefab.guitarGunSprite.transform.localPosition;
                        guitarGunSprite.gameObject.SetActive(false);
                    }
                }
            }
        }

        public override void UseSpecial()
        {
            if (isSerenading)
            {
                FinishSerenadingAndUnleashHell();
                return;
            }
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                if (owner.IsMine)
                {
                    if (ownerAsDesperabro != null)
                    {
                        AudioSource idleAudio = ownerAsDesperabro.GetFieldValue<AudioSource>("idleSerenadeAudio");
                        if (idleAudio != null)
                        {
                            idleAudio.volume = 0f;
                        }
                    }
                    SyncSerenadingToOwner(true);
                    attractCounter = 0f;
                    serenadeTimer = 0f;
                    guitarSpriteCounter = 0f;
                    originalCanDuck = owner.canDuck;
                    // The game's elbow slam holds canWallClimb false and writes true itself when the slam ends.
                    originalCanWallClimb = owner.canWallClimb || owner.GetFieldValue<bool>("isElbowSlamming");
                    owner.canDuck = false;
                    owner.canWallClimb = false;
                    if (musicParticles != null)
                    {
                        musicParticles.Play();
                    }
                    hero.DeactivateGun();
                    if (guitarGunSprite != null)
                    {
                        guitarGunSprite.gameObject.SetActive(true);
                    }
                    Sound.GetInstance().StartDippingMusicVolume(0f);
                    if (campaBro != null)
                    {
                        campaBro.Death(0f, 0f, null);
                        campaBro = null;
                    }
                    if (quinoBro != null)
                    {
                        quinoBro.Death(0f, 0f, null);
                        quinoBro = null;
                    }
                    TestVanDammeAnim prefab = HeroController.GetHeroPrefab(HeroType.Desperabro);
                    float pushSpeed = owner.IsOnGround() ? 300f : 30f;
                    campaBro =
                        Networking.Networking.InstantiateBuffered<TestVanDammeAnim>(prefab, owner.transform.position, owner.transform.rotation, new object[0], false) as Desperabro;
                    quinoBro =
                        Networking.Networking.InstantiateBuffered<TestVanDammeAnim>(prefab, owner.transform.position, owner.transform.rotation, new object[0], false) as Desperabro;
                    if (campaBro != null)
                    {
                        campaBro.X = X;
                        campaBro.name = "[CAMPA] " + campaBro.name;
                        campaBro.xI = -pushSpeed;
                        campaBro.ForceFaceDirection(-1);
                        campaBro.SetFieldValue("desperabro", ownerAsDesperabro);
                    }
                    if (quinoBro != null)
                    {
                        quinoBro.X = X;
                        quinoBro.name = "[QUINO] " + quinoBro.name;
                        quinoBro.xI = pushSpeed;
                        if (campaBro != null)
                        {
                            campaBro.ForceFaceDirection(1);
                        }
                        quinoBro.SetFieldValue("desperabro", ownerAsDesperabro);
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        Desperabro mariachi = i == 0 ? campaBro : quinoBro;
                        if (mariachi == null)
                        {
                            continue;
                        }
                        mariachi.CallMethod("SetupMariachiBro", mariachi, PlayerNum, i == 0 ? 0.7f : 0.1f, i);
                        if (ownerAsDesperabro != null)
                        {
                            continue;
                        }
                        Player player = HeroController.players[PlayerNum];
                        if (player == null || player.character == null)
                        {
                            continue;
                        }
                        IAbilityOwner customHero = player.character as IAbilityOwner;
                        if (customHero != null && customHero.SpecialAbility is DesperabroSpecial)
                        {
                            _setMariachiSummoner(mariachi, player.character);
                        }
                    }
                    if (serenadeAudio != null)
                    {
                        serenadeAudio.Stop();
                        serenadeAudio = null;
                    }
                    serenadeAudio = sound.PlaySoundEffectAt(special4Sounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
            hero.PressSpecialFacingDirection = 0;
        }

        private void SyncSerenadingToOwner(bool serenading)
        {
            isSerenading = serenading;
            if (ownerAsDesperabro == null)
            {
                return;
            }
            if (serenading)
            {
                ownerAsDesperabro.SetFieldValue("attractCounter", 0f);
                _setSerenadeTimer(ownerAsDesperabro, 0f);
                ownerAsDesperabro.SetFieldValue("guitarSpriteCounter", 0f);
            }
            else
            {
                ownerAsDesperabro.SetFieldValue("finishSerenadeTime", Time.time);
            }
            ownerAsDesperabro.SetFieldValue("isSerenading", serenading);
        }

        private void FinishSerenadingAndUnleashHell()
        {
            Sound.GetInstance().StopDippingMusicVolume();
            StatisticsController.AddBrotality(2);
            StopSerenading();
            if (campaBro != null && campaBro.IsAlive())
            {
                campaBro.CallMethod("StopSerenading");
            }
            if (quinoBro != null && quinoBro.IsAlive())
            {
                quinoBro.CallMethod("StopSerenading");
            }
            Map.BlindUnits(PlayerNum, X, Y, blindRange, blindDuration);
            ExplosionGroundWave wave = EffectsController.CreateMusicalShockWave(X, Y + owner.headHeight, shockwaveRange);
            FullScreenFlashEffect.FlashHot(1f, owner.transform.position);
            wave.playerNum = PlayerNum;
            wave.avoidObject = owner;
            wave.origins = owner;
            if (owner.IsOnGround())
            {
                hero.Jump(false);
            }
        }

        private void StopSerenading()
        {
            if (isSerenading)
            {
                SyncSerenadingToOwner(false);
                hero.UsingSpecial = false;
                owner.canDuck = originalCanDuck;
                owner.canWallClimb = originalCanWallClimb;
                if (musicParticles != null)
                {
                    musicParticles.Stop();
                }
                if (guitarGunSprite != null)
                {
                    guitarGunSprite.gameObject.SetActive(false);
                }
                hero.ActivateGun();
                if (serenadeAudio != null)
                {
                    serenadeAudio.Stop();
                    serenadeAudio = null;
                }
            }
        }

        public override bool HandleUpdate()
        {
            if (isSerenading)
            {
                if (serenadeAudio != null && !serenadeAudio.isPlaying)
                {
                    serenadeAudio = sound.PlaySoundEffectAt(special4Sounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
                attractCounter += hero.DeltaTime;
                if (attractCounter >= danceInterval)
                {
                    attractCounter -= danceInterval;
                    Map.MakeMooksDance(X, Y, danceRange, danceYRange, danceDuration);
                }
                serenadeTimer += hero.DeltaTime;
                if (serenadeTimer >= serenadeAutoFinishTime)
                {
                    FinishSerenadingAndUnleashHell();
                }
                else if (ownerAsDesperabro != null)
                {
                    // Desperabro's own Update runs after this and would finish the serenade at its fixed time.
                    _setSerenadeTimer(ownerAsDesperabro, 0f);
                }
                hero.WallDrag = false;
                if (ownerAsDesperabro == null)
                {
                    if (guitarGunSprite != null)
                    {
                        guitarSpriteCounter += hero.DeltaTime;
                        if (guitarSpriteCounter > guitarFrameRate)
                        {
                            guitarSpriteCounter -= guitarFrameRate;
                            guitarSpriteFrame--;
                            guitarGunSprite.SetLowerLeftPixel(guitarSpritePixelWidth * guitarSpriteFrame, guitarSpritePixelHeight * guitarSpriteRow);
                            if (guitarSpriteFrame <= 0)
                            {
                                guitarSpriteFrame = guitarAnimationFrameCount;
                            }
                        }
                    }
                }
            }
            return base.HandleUpdate();
        }

        public override bool HandleJump(bool wallJump)
        {
            if (wallJump && isSerenading)
            {
                return false;
            }
            return base.HandleJump(wallJump);
        }

        public override bool HandleRollOnLand()
        {
            return !isSerenading;
        }

        public override bool HandleOnDestroy()
        {
            if (isSerenading)
            {
                Sound.GetInstance().StopDippingMusicVolume();
            }
            return base.HandleOnDestroy();
        }

        public override bool HandleStartMelee()
        {
            if (isSerenading)
            {
                FinishSerenadingAndUnleashHell();
                return false;
            }
            return base.HandleStartMelee();
        }

        public override bool HandleUseFire()
        {
            if (isSerenading)
            {
                FinishSerenadingAndUnleashHell();
                return false;
            }
            return base.HandleUseFire();
        }

        public override bool HandleActivateGun()
        {
            if (isSerenading)
            {
                return false;
            }
            if (guitarGunSprite != null)
            {
                guitarGunSprite.gameObject.SetActive(false);
            }
            return base.HandleActivateGun();
        }

        public override bool HandleAnimateWallAnticipation()
        {
            return !isSerenading;
        }

        public override bool HandleAnimateWallClimb()
        {
            return !isSerenading;
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (isSerenading)
            {
                Sound.GetInstance().StopDippingMusicVolume();
            }
            StopSerenading();
            if (guitarGunSprite != null)
            {
                guitarGunSprite.gameObject.SetActive(false);
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            if (isSerenading)
            {
                Sound.GetInstance().StopDippingMusicVolume();
            }
            return base.HandleGib(damageType, xI, yI);
        }

        public override void Cleanup()
        {
            if (isSerenading)
            {
                Sound soundInstance = Sound.GetInstance();
                if (soundInstance != null)
                {
                    soundInstance.StopDippingMusicVolume();
                }
                StopSerenading();
            }
            if (!(owner is Desperabro))
            {
                if (musicParticles != null)
                {
                    Object.Destroy(musicParticles.gameObject);
                }
                if (guitarGunSprite != null)
                {
                    Object.Destroy(guitarGunSprite.gameObject);
                }
            }
        }
    }
}
