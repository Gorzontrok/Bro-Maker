using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Broc Snipes's impaling dash. `animationRow`, `animationColumn` and `animationFrameCount` drive the body frames the dash loops through, `blockMovement` acts only before
    /// the dash starts, and `frameRate`, `triggerFrame` and `deactivateGun` have no effect.
    /// </summary>
    [SpecialPreset("BroctorDeath")]
    public class BrocSnipesSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Broc;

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
            if (owner.faderSpritePrefab == null)
            {
                owner.faderSpritePrefab = sourceBro.faderSpritePrefab;
                assignedFaderSpritePrefab = true;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            brocSnipes = owner as BrocSnipes;
            if (brocSnipes != null)
            {
                alreadyHit = brocSnipes.GetFieldValue<List<Unit>>("alreadyHit");
            }
            ownerClearsAttackVariables = Traverse.Create(owner).Method("ClearCurrentAttackVariables").MethodExists();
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

        /// <summary>Radius within which incoming projectiles are deflected during the dash.</summary>
        public float deflectRange = 16f;

        /// <summary>Damage dealt to terrain per dash tick.</summary>
        public int terrainDamage = 3;

        /// <summary>Damage dealt to each impaled unit when unimpaled at the end of the dash.</summary>
        public float impaleDamage = 5;

        public float sliceVolume = 0.7f;
        public AudioClip[] special2Sounds;
        public int chimneyFlipFrames = 11;

        /// <summary>Sprite sheet column for the gun sprite during the dash.</summary>
        public int dashGunColumn = 11;

        /// <summary>Gun sprite sheet row for the gun sprite during the dash.</summary>
        public int dashGunRow = 0;

        public BrocSnipesSpecial()
        {
            animationRow = 1;
            animationColumn = 23;
            animationFrameCount = 2;
        }

        [JsonIgnore] private float dashTime;
        [JsonIgnore] private float dashStartTime;
        [JsonIgnore] private float dashHeight;
        [JsonIgnore] private float dashCounter;
        [JsonIgnore] private List<Unit> impaledUnits = new List<Unit>();
        [JsonIgnore] private BrocSnipes brocSnipes;
        [JsonIgnore] private List<Unit> alreadyHit;
        [JsonIgnore] private float hitClearCounter;
        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private bool ownerClearsAttackVariables;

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
                if (ownerClearsAttackVariables)
                {
                    owner.CallMethod("ClearCurrentAttackVariables");
                }
                if (owner.attachedToZipline != null)
                {
                    owner.attachedToZipline.DetachUnit(owner);
                }
                hero.StopAirDashing();
                Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, specialSoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                owner.SpecialAmmo--;
                HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                hero.UsingSpecial = false;
                dashTime = dashDuration;
                dashStartTime = Time.time;
                dashHeight = Y;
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
            if (owner.health <= 0)
            {
                owner.xIAttackExtra = 0f;
            }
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
                bool flag;
                Map.DamageDoodads(terrainDamage, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                if (owner.IsMine)
                {
                    MapController.DamageGround(owner, terrainDamage, DamageType.Melee, 8f, X + (owner.transform.localScale.x * 16f), Y + 7f, null, false);
                }
                Unit firstUnit = Map.GetFirstUnit(owner, PlayerNum, 16f, X + (owner.transform.localScale.x * 24f), Y + 4f, false, true, impaledUnits);
                if (firstUnit != null)
                {
                    impaledUnits.Add(firstUnit);
                    firstUnit.Impale(owner.transform, Vector3.right * Mathf.Sign(owner.xI), 0, owner.xI, owner.yI, owner.transform.localScale.x * 8f, 0f);
                }
                hero.CreateFaderTrailInstance();
            }

            if (dashTime <= 0f)
            {
                hero.SetGunSprite(0, 0);
                owner.actionState = ActionState.Jumping;
                if (impaledUnits.Count > 0)
                {
                    SortOfFollow.Shake(0.6f);
                    sound.PlaySoundEffectAt(special2Sounds, sliceVolume * 2f, owner.transform.position, 1f, true, false, false, 0f);
                }
                for (int i = impaledUnits.Count - 1; i >= 0; i--)
                {
                    if (impaledUnits[i] != null)
                    {
                        impaledUnits[i].Unimpale((int)impaleDamage, DamageType.Melee, 0f, Random.Range(250f, 500f), owner);
                        impaledUnits[i].Knock(DamageType.Normal, Random.Range(-100f, 100f) + (owner.xI / 10f), Random.Range(5000f, 10000f), true);
                        impaledUnits[i].yI += Random.Range(0f, 150f);
                    }
                    impaledUnits.RemoveAt(i);
                }
                owner.yI = owner.jumpForce;
                owner.xI = 0f;
                hero.ChimneyFlip = true;
                owner.SetFieldValue("chimneyFlipFrames", chimneyFlipFrames);
                owner.SetFieldValue("chimneyFlipDirection", 0);
                owner.CallMethod("AnimateChimneyFlip");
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
            if (owner.health <= 0 || hero.ChimneyFlip)
            {
                return base.HandleChangeFrame();
            }
            if (brocSnipes != null && (brocSnipes.attackUpwards || brocSnipes.attackDownwards || brocSnipes.attackForwards))
            {
                return base.HandleChangeFrame();
            }

            owner.gunSprite.gameObject.SetActive(true);
            owner.actionState = ActionState.Jumping;
            int column = animationColumn + (owner.frame % animationFrameCount);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, animationRow * hero.SpritePixelHeight);
            return false;
        }

        public override bool HandleRunGun()
        {
            // Broc Snipes's gun code, which The Brode inherits and Bro Lee copies, skips itself on its own dash timer, which this special doesn't set.
            if (dashTime <= 0f || brocSnipes == null)
            {
                return base.HandleRunGun();
            }

            owner.gunSprite.SetLowerLeftPixel(dashGunColumn * hero.GunSpritePixelWidth, hero.GunSpritePixelHeight * (1 + dashGunRow));
            return false;
        }

        public override void HandleAfterRunGun()
        {
            if (dashTime > 0f)
            {
                owner.gunSprite.SetLowerLeftPixel(dashGunColumn * hero.GunSpritePixelWidth, hero.GunSpritePixelHeight * (1 + dashGunRow));
            }
        }
    }
}
