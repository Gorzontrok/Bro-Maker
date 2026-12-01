using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Passives;
using HarmonyLib;
using Newtonsoft.Json;
using Rogueforce;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Broden's dashing skyward-throw. It dashes on press without an animation, so `animationRow`, `animationColumn`, `animationFrameCount`, `frameRate`, `triggerFrame`,
    /// `instantUse`, `blockMovement` and `deactivateGun` have no effect.
    /// </summary>
    [SpecialPreset("Broden")]
    public class BrodenSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Broden;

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
            if (owner is Broden)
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

        /// <summary>Longest the dash lasts in seconds, ending sooner when it hits terrain after its first 0.2 seconds.</summary>
        public float dashDuration = 0.5f;

        /// <summary>
        /// Minimum seconds from the start of one dash to the start of the next, so a value below `dashDuration` lets a press restart the dash before it ends.
        /// </summary>
        public float dashCooldown = 0.55f;

        /// <summary>Volume of the dash initiation sound.</summary>
        public float specialSoundVolume = 0.7f;

        /// <summary>Radius within which incoming projectiles are deflected during the dash.</summary>
        public float deflectRange = 16f;

        /// <summary>Damage dealt to terrain per dash tick.</summary>
        public int terrainDamage = 3;

        /// <summary>Damage dealt to terrain by the explosion at the end of the dash.</summary>
        public int explosiveEndDamage = 15;

        /// <summary>Diameter of the terrain the end-of-dash explosion damages, in world units.</summary>
        public float explosiveEndRange = 24f;

        /// <summary>Horizontal and vertical reach of the check for the next enemy to impale.</summary>
        public float impaleRange = 8f;

        /// <summary>How far ahead of the bro to probe for the next impale target.</summary>
        public float impaleSearchAhead = 12f;

        public float sliceVolume = 0.7f;
        public AudioClip[] special2Sounds;

        /// <summary>Horizontal push given to the bro when the dash ends, along its facing direction, so a negative value pushes it backward.</summary>
        public float postDashXIBlast = -170f;

        /// <summary>Duration of the upward spin-up phase after the dash ends.</summary>
        public float postDashSpinUpTime = 0.11f;

        /// <summary>Sprite sheet column of the dash frame and of the leftmost frame of the airborne spin after the dash.</summary>
        public int spinSpriteColumn = 11;

        /// <summary>Sprite sheet row of the dash frame.</summary>
        public int spinSpriteRow = 9;

        /// <summary>Sprite sheet row for the airborne spin animation after the dash.</summary>
        public int spinJumpSpriteRow = 10;

        /// <summary>Seconds per frame of the airborne spin animation.</summary>
        public float spinFrameRate = 0.025f;

        /// <summary>Number of frames in the airborne spin animation, which loops right to left, each loop ending on column `spinSpriteColumn`.</summary>
        public int spinFrameCount = 10;

        [JsonIgnore] private float dashTime;
        [JsonIgnore] private float dashStartTime;
        [JsonIgnore] private float dashHeight;
        [JsonIgnore] private float dashCounter;
        [JsonIgnore] private bool postDashSpinning;
        [JsonIgnore] private float postDashSpinningUpTime;
        [JsonIgnore] private List<Unit> impaledUnits = new List<Unit>();
        [JsonIgnore] private float hitClearCounter;
        [JsonIgnore] private bool assignedFaderSpritePrefab;
        [JsonIgnore] private List<Unit> alreadyHit;

        private static readonly AccessTools.FieldRef<Broden, bool> teleportingRef = AccessTools.FieldRefAccess<Broden, bool>("teleporting");

        public override void PressSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                ClearAlreadyHit();
                UnimpaleAll();
                UseSpecial();
                postDashSpinning = false;
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }

        public override void UseSpecial()
        {
            if (owner.hasBeenCoverInAcid || hero.UsingSpecial || owner.health <= 0 || hero.DoingMelee)
            {
                return;
            }
            if (owner.SpecialAmmo > 0 && Time.time - dashStartTime > dashCooldown)
            {
                owner.actionState = ActionState.Jumping;
                ClearAlreadyHit();
                hero.StopAirDashing();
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
                    ClearAlreadyHit();
                }
            }
            return base.HandleRunFiring();
        }

        private void ClearAlreadyHit()
        {
            if (alreadyHit != null)
            {
                alreadyHit.Clear();
            }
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

            dashTime -= hero.DeltaTime;
            if (owner.health > 0)
            {
                owner.invulnerable = true;
                hero.InvulnerableTime = 0.3f;
                owner.xI = dashSpeed * owner.transform.localScale.x;
                owner.yI = 0f;
                owner.Y = dashHeight;
                Map.DeflectProjectiles(owner, PlayerNum, deflectRange, X + (Mathf.Sign(owner.transform.localScale.x) * 1f), Y + 6f, Mathf.Sign(owner.transform.localScale.x) * 200f,
                    true);

                dashCounter += hero.DeltaTime;
                if (dashCounter > 0f)
                {
                    dashCounter -= 0.0333f;
                    bool flag;
                    Map.DamageDoodads(terrainDamage, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                    if (owner.IsMine && MapController.DamageGround(owner, terrainDamage, DamageType.Melee, ValueOrchestrator.GetModifiedDamage(12, PlayerNum),
                            X + (owner.transform.localScale.x * 4f), Y + 7f, null, false) && Time.time - dashStartTime > 0.2f)
                    {
                        dashTime = 0f;
                    }
                    Unit firstUnit = Map.GetFirstUnit(owner, PlayerNum, impaleRange, X + (owner.transform.localScale.x * impaleSearchAhead), Y + 4f, true, true, impaledUnits);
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
                    if (MapController.DamageGround(owner, ValueOrchestrator.GetModifiedDamage(explosiveEndDamage, PlayerNum), DamageType.Melee, explosiveEndRange,
                            X + (owner.transform.localScale.x * 6f), Y + 7f, null, false))
                    {
                        EffectsController.CreateWhiteFlashPopSmall(X + (owner.transform.localScale.x * 6f), Y + 7f);
                        SortOfFollow.Shake(1f);
                    }
                    if (impaledUnits.Count > 0)
                    {
                        SortOfFollow.Shake(0.6f);
                        sound.PlaySoundEffectAt(special2Sounds, sliceVolume * 2f, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    UnimpaleAll();
                    owner.yI = owner.jumpForce;
                    postDashSpinningUpTime = postDashSpinUpTime;
                    owner.xIBlast = owner.transform.localScale.x * postDashXIBlast;
                    owner.xI = 0f;
                    postDashSpinning = true;
                    hero.ChangeFrame();
                }

                Map.HurtWildLife(X + (owner.transform.localScale.x * 13f), Y + 5f, 16f);
            }
            return base.HandleRunMovement();
        }

        public override bool HandleChangeFrame()
        {
            if (dashTime > 0f)
            {
                BrodenPassive teleport = hero.GetPassive<BrodenPassive>();
                if ((teleport != null && teleport.Teleporting) || (owner is Broden && teleportingRef((Broden)owner)))
                {
                    return base.HandleChangeFrame();
                }
                hero.Sprite.SetLowerLeftPixel(spinSpriteColumn * hero.SpritePixelWidth, spinSpriteRow * hero.SpritePixelHeight);
                hero.DeactivateGun();
                return false;
            }
            return base.HandleChangeFrame();
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            return dashTime <= 0f;
        }

        public override bool HandleCalculateMovement(ref float xI, ref float yI)
        {
            postDashSpinningUpTime -= hero.DeltaTime;
            return base.HandleCalculateMovement(ref xI, ref yI);
        }

        public override void HandleAfterCalculateMovement()
        {
            if (dashTime <= 0f)
            {
                if (owner.Y + owner.headHeight > hero.CeilingHeight - 2f)
                {
                    postDashSpinningUpTime = 0f;
                }
                if (postDashSpinning && postDashSpinningUpTime > 0f)
                {
                    owner.yI = owner.jumpForce;
                }
            }
        }

        public override bool HandleIsOverLadder()
        {
            return dashTime <= 0f;
        }

        public override bool HandleWallDrag(bool value)
        {
            if (value)
            {
                postDashSpinning = false;
            }
            return base.HandleWallDrag(value);
        }

        public override bool HandleAnimateActualJumpingFrames()
        {
            if (postDashSpinning)
            {
                hero.FrameRate = spinFrameRate;
                int column = spinSpriteColumn + (spinFrameCount - 1 - (owner.frame % spinFrameCount));
                hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, spinJumpSpriteRow * hero.SpritePixelHeight);
                hero.DeactivateGun();
                return false;
            }
            return base.HandleAnimateActualJumpingFrames();
        }

        public override bool HandleStartFiring()
        {
            postDashSpinning = false;
            return base.HandleStartFiring();
        }

        public override void HandleAfterLand()
        {
            postDashSpinning = false;
        }

        private void UnimpaleAll()
        {
            for (int i = impaledUnits.Count - 1; i >= 0; i--)
            {
                if (impaledUnits[i] != null)
                {
                    int damage = 5 + (impaledUnits[i].IsHeavy() ? 10 : 0);
                    impaledUnits[i].Unimpale(damage, DamageType.Melee, 0f, Random.Range(250f, 500f), owner);
                    impaledUnits[i].Knock(DamageType.Normal, Random.Range(-100f, 100f) + (owner.xI / 10f), Random.Range(5000f, 10000f), true);
                    impaledUnits[i].yI += Random.Range(0f, 150f);
                    impaledUnits[i].SetFriendlyExplosion();
                }
                impaledUnits.RemoveAt(i);
            }
        }
    }
}
