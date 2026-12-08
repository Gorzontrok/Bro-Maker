using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using BroMakerLib.Vanilla.Passives;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Snake Broskin's hologram-grenade and teleport special. `animationRow`, `animationColumn` and `frameRate` drive a press that doesn't teleport and, on a teleport, only
    /// the frames after `triggerFrame` once the bro appears at the hologram, since the flip before it takes its own fields, and the gun is always hidden, so `deactivateGun`
    /// has no effect.
    /// </summary>
    [SpecialPreset("SnakeBroskin")]
    public class SnakeBroskinSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.SnakeBroSkin;

        public SnakeBroskinSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
            triggerFrame = 4;
            flipAnimationRow = 11;
            flipAnimationColumn = 25;
            flipAnimationFrameCount = 5;
            flipFrameRate = 0.075f;
            holoTrailRow = 11;
            holoTrailColumn = 28;
            holoTrailFadeM = 1.5f;
            holoTrailMaxLife = 1f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (special2Sounds == null)
            {
                special2Sounds = sourceBro.soundHolder.special2Sounds.CloneArray();
            }
            if (faderSpritePrefab == null)
            {
                faderSpritePrefab = sourceBro.faderSpritePrefab;
            }
            SnakeBroskin snakeBroskin = sourceBro as SnakeBroskin;
            if (hologramMaterial == null && snakeBroskin != null)
            {
                hologramMaterial = snakeBroskin.hologramMaterial;
            }
        }

        /// <summary>
        /// Grenade used as the hologram decoy, which is the teleport target, so exactly one is always thrown and `count` and `spread` have no effect. The hologram never explodes,
        /// so `damage` does nothing on it, while a `name` whose grenade isn't a hologram is thrown with no teleport to follow and deals `damage`.
        /// </summary>
        public GrenadeConfig grenade = new GrenadeConfig
        {
            name = "Hologram",
            offsetX = 8f,
            offsetY = 8f,
            throwForceX = 200f,
            throwForceY = 150f,
            duckOffsetX = 6f,
            duckOffsetY = 3f,
            duckThrowForceX = 30f,
            duckThrowForceY = 70f
        };

        /// <summary>Playback volume for the hologram throw sound.</summary>
        public float throwSoundVolume = 0.4f;

        /// <summary>Playback volume for the teleport arrival sound.</summary>
        public float teleportSoundVolume = 0.4f;

        /// <summary>Seconds the bro stays hidden before it appears at the hologram.</summary>
        public float fadeToHoloDuration = 0.75f;

        /// <summary>Damage dealt to nearby enemies on teleport arrival.</summary>
        public int teleportExplosionDamage = 20;

        /// <summary>Radius of the teleport arrival explosion, in world units.</summary>
        public float teleportExplosionRange = 16f;

        /// <summary>Sprite sheet row for the flip-off animation.</summary>
        public int flipAnimationRow;

        /// <summary>Starting sprite sheet column for the flip-off animation.</summary>
        public int flipAnimationColumn;

        /// <summary>
        /// Number of sprite sheet columns the flip-off steps through, holding the last until the animation ends, of which a teleport shows only those through `triggerFrame`, the
        /// frame it hides the bro on and the pose the bro reappears in at the hologram.
        /// </summary>
        public int flipAnimationFrameCount;

        /// <summary>Duration of each flip-off animation frame, in seconds.</summary>
        public float flipFrameRate;

        /// <summary>Row of the `hologramMaterial` sheet the teleport after-image is cut from.</summary>
        public int holoTrailRow;

        /// <summary>Column of the `hologramMaterial` sheet the teleport after-image is cut from.</summary>
        public int holoTrailColumn;

        /// <summary>Opacity multiplier of the teleport after-image, which fades from this value to 0 over `holoTrailMaxLife`.</summary>
        public float holoTrailFadeM;

        /// <summary>Lifetime of the teleport after-image, in seconds.</summary>
        public float holoTrailMaxLife;

        public AudioClip[] special2Sounds;

        public Material hologramMaterial;

        [JsonIgnore] private SpriteSM faderSpritePrefab;

        [JsonIgnore] private GrenadeHologram grenadeHologram;
        [JsonIgnore] private bool flippingOff;
        [JsonIgnore] private bool fadeToHolo;
        [JsonIgnore] private float fadeToHoloTimeLeft;

        private static readonly AccessTools.FieldRef<SnakeBroskin, bool> gliderActiveRef = AccessTools.FieldRefAccess<SnakeBroskin, bool>("gliderActive");

        /// <summary>The hologram thrown by a bro hosting this special, or null.</summary>
        internal static GrenadeHologram GetHologram(TestVanDammeAnim character)
        {
            SnakeBroskinSpecial special = (character as IAbilityOwner)?.SpecialAbility as SnakeBroskinSpecial;
            return special?.grenadeHologram;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            grenade.Initialize(owner);
        }

        public override void PressSpecial()
        {
            CloseGlider();
            if (grenadeHologram != null && grenadeHologram.hologramActive)
            {
                flippingOff = true;
                grenadeHologram.SetMinLife(1f);
            }
            base.PressSpecial();
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            if (flippingOff)
            {
                hero.FrameRate = flipFrameRate;
                int column = flipAnimationColumn + Mathf.Clamp(owner.frame, 0, flipAnimationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, flipAnimationRow * hero.SpritePixelHeight);
            }
            else
            {
                hero.FrameRate = frameRate;
                int column = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, animationRow * hero.SpritePixelHeight);
            }
            if (IsTriggerFrame(triggerFrame))
            {
                UseSpecial();
            }
            if (owner.frame >= animationFrameCount - 1)
            {
                owner.frame = 0;
                hero.UsingSpecial = false;
                hero.UsingPockettedSpecial = false;
                hero.ActivateGun();
                hero.ChangeFrame();
            }
        }

        public override void UseSpecial()
        {
            if (grenadeHologram != null)
            {
                if (grenadeHologram.hologramActive)
                {
                    StartTeleportToHologram();
                }
            }
            else if (owner.SpecialAmmo > 0)
            {
                PlayThrowLightSound(throwSoundVolume);
                owner.SpecialAmmo--;
                if (owner.IsMine)
                {
                    bool ducking = owner.down && owner.IsOnGround() && hero.Ducking;
                    float offsetX = ducking ? grenade.duckOffsetX : grenade.offsetX;
                    float offsetY = ducking ? grenade.duckOffsetY : grenade.offsetY;
                    float forceX = ducking ? grenade.duckThrowForceX : grenade.throwForceX;
                    float forceY = ducking ? grenade.duckThrowForceY : grenade.throwForceY;

                    Grenade thrown = ProjectileController.SpawnGrenadeOverNetwork(grenade.basePrefab, owner, X + (Mathf.Sign(owner.transform.localScale.x) * offsetX), Y + offsetY,
                        0.001f, 0.011f, Mathf.Sign(owner.transform.localScale.x) * forceX, forceY, PlayerNum, 1f);
                    grenadeHologram = thrown.GetComponent<GrenadeHologram>();
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
            hero.PressSpecialFacingDirection = 0;
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (grenadeHologram != null && grenadeHologram.hologramActive)
            {
                CloseGlider();
                if (!fadeToHolo)
                {
                    StartTeleportToHologram();
                }
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        private void CloseGlider()
        {
            SnakeBroskinPassive glider = hero.GetPassive<SnakeBroskinPassive>();
            if (glider != null)
            {
                glider.DeactivateGlider();
            }
            else if (owner is SnakeBroskin && gliderActiveRef((SnakeBroskin)owner))
            {
                owner.CallMethod("DeactivateGlider");
            }
        }

        public override bool HandleUpdate()
        {
            hero.DeltaTime = Mathf.Clamp(Time.deltaTime, 0f, 0.03334f);
            if (!fadeToHolo)
            {
                return base.HandleUpdate();
            }
            fadeToHoloTimeLeft -= hero.DeltaTime;
            if (fadeToHoloTimeLeft < 0f)
            {
                fadeToHolo = false;
                owner.GetComponent<Renderer>().enabled = true;
                owner.invulnerable = false;
                owner.SetXY(grenadeHologram.X, grenadeHologram.Y);
                owner.xIBlast = 0f;
                owner.yIBlast = 0f;
                owner.xI = 0f;
                owner.yI = 0f;
                Sound.GetInstance().PlaySoundEffectAt(special2Sounds, teleportSoundVolume, owner.transform.position, 1f);
                flippingOff = false;
                Map.ExplodeUnits(owner, teleportExplosionDamage, DamageType.Explosion, teleportExplosionRange, teleportExplosionRange, X, Y, 0f, 0f, PlayerNum, false, false,
                    false);
                if (grenadeHologram != null)
                {
                    grenadeHologram.Death();
                }
                grenadeHologram = null;
            }
            return false;
        }

        private void StartTeleportToHologram()
        {
            fadeToHolo = true;
            fadeToHoloTimeLeft = fadeToHoloDuration;
            grenadeHologram.SetMinLife(1f);
            if (faderSpritePrefab != null && hologramMaterial != null)
            {
                FaderSprite component = faderSpritePrefab.GetComponent<FaderSprite>();
                if (component != null)
                {
                    FaderSprite fader = EffectsController.InstantiateEffect(component, owner.transform.position, owner.transform.rotation) as FaderSprite;
                    if (fader != null)
                    {
                        fader.transform.localScale = owner.transform.localScale;
                        fader.SetMaterial(hologramMaterial, new Vector2(holoTrailColumn * hero.SpritePixelWidth, holoTrailRow * hero.SpritePixelHeight),
                            hero.Sprite.pixelDimensions, hero.Sprite.offset);
                        fader.fadeM = holoTrailFadeM;
                        fader.maxLife = holoTrailMaxLife;
                    }
                }
            }
            owner.GetComponent<Renderer>().enabled = false;
            owner.gunSprite.enabled = false;
            hero.DeactivateGun();
            owner.invulnerable = true;
            owner.xIBlast = 0f;
            owner.yIBlast = 0f;
            owner.xI = 0f;
            owner.yI = 0f;
        }
    }
}
