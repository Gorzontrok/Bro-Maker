using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using Rogueforce;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Blade's horizontal slashing dash. `animationRow`, `animationColumn`, `animationFrameCount` and `frameRate` drive the body frames the dash loops through, `blockMovement`
    /// acts only before the dash starts, and `triggerFrame` and `deactivateGun` have no effect.
    /// </summary>
    [SpecialPreset("Brade")]
    public class BladeSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Blade;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            if (owner.faderSpritePrefab == null)
            {
                owner.faderSpritePrefab = sourceBro.faderSpritePrefab;
                assignedFaderSpritePrefab = true;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            if (owner is Blade)
            {
                alreadyHit = owner.GetFieldValue<List<Unit>>("alreadyHit");
            }
        }

        public override void Cleanup()
        {
            if (owner != null && assignedFaderSpritePrefab)
            {
                owner.faderSpritePrefab = null;
                assignedFaderSpritePrefab = false;
            }
        }

        /// <summary>Horizontal speed during the dash.</summary>
        public float dashSpeed = 240f;

        /// <summary>How long the dash lasts in seconds.</summary>
        public float dashDuration = 0.5f;

        /// <summary>Minimum seconds from the start of one dash to the start of the next.</summary>
        public float dashCooldown = 0.55f;

        /// <summary>Volume of the dash initiation sound.</summary>
        public float specialSoundVolume = 0.7f;

        /// <summary>Melee damage dealt to units hit during the dash.</summary>
        public int dashDamage = 5;

        /// <summary>Radius within which incoming projectiles are deflected during the dash.</summary>
        public float deflectRange = 16f;

        /// <summary>Radius used when checking for unit hits each dash tick.</summary>
        public float hitRange = 10f;

        /// <summary>Diameter of the terrain damaged each dash tick, in world units.</summary>
        public float terrainDamageRange = 24f;

        /// <summary>Damage dealt to terrain per dash tick.</summary>
        public int terrainDamage = 3;

        /// <summary>First of the `dashGunFrameCount` gun sprite sheet columns the gun cycles through during the dash.</summary>
        public int dashGunColumn = 11;

        /// <summary>Gun sprite sheet row for the gun sprite during the dash.</summary>
        public int dashGunRow = 0;

        /// <summary>Number of frames in the gun sprite's dash cycle.</summary>
        public int dashGunFrameCount = 8;

        public BladeSpecial()
        {
            animationRow = 1;
            animationColumn = 23;
            animationFrameCount = 2;
            frameRate = 0.025f;
        }

        [JsonIgnore] private float dashTime;
        [JsonIgnore] private float dashStartTime;
        [JsonIgnore] private float dashHeight;
        [JsonIgnore] private float dashCounter;
        [JsonIgnore] private bool showSlashEffect;
        [JsonIgnore] private float hitClearCounter;
        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private List<Unit> alreadyHit;

        public override void AnimateSpecial()
        {
            if (owner.frame >= 0)
            {
                UseSpecial();
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0 && Time.time - dashStartTime > dashCooldown)
            {
                if (owner.attachedToZipline != null)
                {
                    owner.attachedToZipline.DetachUnit(owner);
                }
                Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, specialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                hero.UsingSpecial = false;
                dashTime = dashDuration;
                dashStartTime = Time.time;
                dashHeight = Y;
                hero.FrameRate = frameRate;
                hero.ChangeFrame();
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                owner.gunSprite.gameObject.SetActive(true);
                hero.UsingSpecial = false;
            }
        }

        public override bool HandleRunFiring()
        {
            if (dashTime > 0f)
            {
                hitClearCounter += hero.DeltaTime;
                if (hitClearCounter >= 0.03f)
                {
                    hitClearCounter -= 0.03f;
                    if (alreadyHit != null)
                    {
                        alreadyHit.Clear();
                    }
                }
            }
            return base.HandleRunFiring();
        }

        public override bool HandleRunMovement()
        {
            if (dashTime <= 0f)
            {
                return base.HandleRunMovement();
            }

            owner.invulnerable = true;
            hero.InvulnerableTime = 0.3f;
            dashTime -= hero.DeltaTime;
            owner.xI = dashSpeed * owner.transform.localScale.x;
            owner.yI = 0f;
            owner.Y = dashHeight;

            Map.DeflectProjectiles(owner, PlayerNum, deflectRange, X + (Mathf.Sign(owner.transform.localScale.x) * 6f), Y + 6f, Mathf.Sign(owner.transform.localScale.x) * 200f,
                true);

            dashCounter += hero.DeltaTime;
            if (dashCounter > 0f)
            {
                dashCounter -= 0.0333f;
                bool hitUnit = Map.HitUnits(owner, owner, PlayerNum, dashDamage, DamageType.Melee, hitRange, X, Y, owner.transform.localScale.x * 420f, 360f, true, true);
                bool flag2;
                Map.DamageDoodads(terrainDamage, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag2, null);
                if (owner.IsMine)
                {
                    hitUnit = MapController.DamageGround(owner, ValueOrchestrator.GetModifiedDamage(terrainDamage, PlayerNum), DamageType.Melee, terrainDamageRange,
                        X + (owner.transform.localScale.x * 16f), Y + 7f, null, false) || hitUnit;
                }
                if (hitUnit)
                {
                    showSlashEffect = true;
                }
                hero.CreateFaderTrailInstance();
            }

            if (dashTime <= 0f)
            {
                hero.SetGunSprite(0, 0);
                owner.actionState = ActionState.Jumping;
                hero.ChangeFrame();
            }

            Map.HurtWildLife(X + (owner.transform.localScale.x * 13f), Y + 5f, 16f);
            return base.HandleRunMovement();
        }

        public override bool HandleChangeFrame()
        {
            if (dashTime <= 0f)
            {
                return base.HandleChangeFrame();
            }

            hero.FrameRate = frameRate;
            if (owner.frame % 4 == 0)
            {
                sound.PlaySoundEffectAt(attackSounds, 0.3f, owner.transform.position, 1.5f, true, false, false, 0f);
                if (showSlashEffect)
                {
                    EffectsController.CreateMeleeStrikeLargeEffect(X + (Mathf.Sign(owner.xI) * 22f), Y + 8f, -owner.xI * 0.2f, 0f);
                    showSlashEffect = false;
                }
            }
            owner.gunSprite.gameObject.SetActive(true);
            owner.actionState = ActionState.Jumping;
            int column = animationColumn + (owner.frame % animationFrameCount);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, animationRow * hero.SpritePixelHeight);
            return false;
        }

        public override bool HandleRunGun()
        {
            // Blade's own gun code skips itself on his own dash timer, which this special doesn't set. The bros derived from him do other work in theirs.
            if (dashTime <= 0f || !(owner is Blade) || owner is Nebro || owner is TheBrolander || owner is BronanTheBrobarian)
            {
                return base.HandleRunGun();
            }

            SetDashGunSprite();
            return false;
        }

        public override void HandleAfterRunGun()
        {
            if (dashTime > 0f)
            {
                SetDashGunSprite();
            }
        }

        private void SetDashGunSprite()
        {
            owner.gunSprite.SetLowerLeftPixel((dashGunColumn * hero.GunSpritePixelWidth) + (owner.frame % dashGunFrameCount * hero.GunSpritePixelWidth),
                hero.GunSpritePixelHeight * (1 + dashGunRow));
        }
    }
}
