using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Indiana Brones's pickaxe melee. It is drawn on the gun sheet, in the cells `animationRow`, `animationColumn` and `animationFrameCount` pick, and `meleeFrameRate`, not
    /// `frameRate`, times its frames. `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have no effect, and the pickaxe
    /// damages the ground ahead whatever `hitTerrain` is, `hitTerrain` and `terrainDamage` setting only an extra hit on top.
    /// </summary>
    [MeleePreset("IndianaBrones")]
    public class IndianaBronesMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.IndianaBrones;

        public float wallHitVolume = 0.2f;
        public float meleeFrameRate = 0.03334f;

        /// <summary>
        /// Body sheet shown while the melee animation plays, holding only the waist and legs in its standing, running and jumping cells, where the gun sprite draws the head, torso
        /// and arms. When unset, an Indiana Brones bro shows his own armless sheet and any other bro shows Indiana Brones's.
        /// </summary>
        public Material armlessMaterial;

        /// <summary>Gun sheet row the melee animation switches to after the pickaxe strikes a wall ahead.</summary>
        public int wallHitAnimationRow;

        public IndianaBronesMelee()
        {
            meleeType = BroBase.MeleeType.Knife;
            customStart = false;
            punchMovement = false;
            animationRow = 0;
            wallHitAnimationRow = 1;
            animationColumn = 17;
            animationFrameCount = 7;
            frameRate = 0.0333f;
            damage = 4;
            damageType = "Blade";
            hitRangeX = 14f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 170f;
            knockbackY = 300f;
            hitFrame = 3;
            restartFrame = 3;
            endFrame = 6;
        }

        /// <summary>
        /// The `SoundHolder`'s `special3Sounds`, which play when the pickaxe strikes a wall, taken from the `SourceBroType` prefab when JSON leaves it unset.
        /// </summary>
        public AudioClip[] wallHitSounds;

        public AudioClip[] specialAttackSounds;

        private static readonly AccessTools.FieldRef<IndianaBrones, bool> whippingAnimationRef = AccessTools.FieldRefAccess<IndianaBrones, bool>("whippingAnimation");

        [JsonIgnore] private int meleeFrame;
        [JsonIgnore] private float meleeCounter;
        [JsonIgnore] private bool wallHasHit;
        [JsonIgnore] private bool wallHasHitForward;
        [JsonIgnore] private Material normalMaterial;
        [JsonIgnore] private Material sourceArmlessMaterial;
        [JsonIgnore] private Material swappedArmlessMaterial;
        [JsonIgnore] private bool swinging;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }

            if (wallHitSounds == null)
            {
                wallHitSounds = sourceBro.soundHolder.special3Sounds.CloneArray();
            }
            if (specialAttackSounds == null)
            {
                specialAttackSounds = sourceBro.soundHolder.specialAttackSounds.CloneArray();
            }
            IndianaBrones indianaBrones = sourceBro as IndianaBrones;
            if (indianaBrones == null)
            {
                return;
            }
            sourceArmlessMaterial = indianaBrones.materialArmless;
        }

        public override void StartMelee()
        {
            hero.CancelMeleeOnChangeDirection = true;
            IndianaBrones indianaCheck = owner as IndianaBrones;
            bool whippingAnimation = indianaCheck != null && whippingAnimationRef(indianaCheck);
            if (hero.WallClimbing || whippingAnimation)
            {
                return;
            }
            hero.ShowHighFiveAfterMeleeTimer = 0f;
            hero.SetMeleeType();
            bool airborne = owner.actionState == ActionState.Jumping || Y > owner.groundHeight + 1f;
            hero.JumpingMelee = airborne;
            hero.DashingMelee = false;
            owner.SetFieldValue("standingMelee", !airborne);
            hero.MeleeHasHit = false;
            swinging = true;
            if (!hero.DoingMelee || meleeFrame > restartFrame)
            {
                hero.DoingMelee = true;
                meleeFrame = 0;
                meleeCounter = -0.033f;
                wallHasHit = false;
                wallHasHitForward = false;
                hero.ActivateGun();
                owner.gunSprite.transform.localPosition = new Vector3(0f, 0f, -0.001f);
                owner.gunSprite.transform.localScale = new Vector3(1f, 1f, 1f);
                Material armless = armlessMaterial != null ? armlessMaterial :
                    indianaCheck != null && indianaCheck.materialArmless != null ? indianaCheck.materialArmless : sourceArmlessMaterial;
                if (armless != null)
                {
                    if (indianaCheck != null)
                    {
                        indianaCheck.SetFieldValue("currentMaterial", armless);
                    }
                    else
                    {
                        Material current = owner.GetComponent<Renderer>().sharedMaterial;
                        if (!ShowsSheet(current, armless))
                        {
                            normalMaterial = current;
                        }
                        swappedArmlessMaterial = armless;
                    }
                    hero.Sprite.SetMaterialAndRefresh(armless);
                }
                owner.canDoIndependentMeleeAnimation = true;
                AnimateMelee();
            }
            else
            {
                hero.MeleeFollowUp = true;
                hero.DoingMelee = true;
            }
        }

        public override bool HandleSetGunPosition(ref float xOffset, ref float yOffset)
        {
            if (hero.DoingMelee)
            {
                xOffset = 0f;
                yOffset = 0f;
            }
            return base.HandleSetGunPosition(ref xOffset, ref yOffset);
        }

        public override bool HandleRunIndependentMeleeFrames()
        {
            IndianaBrones indiana = owner as IndianaBrones;
            bool whipping = indiana != null && whippingAnimationRef(indiana);
            if (owner.canDoIndependentMeleeAnimation && hero.DoingMelee && !whipping)
            {
                hero.ActivateGun();
                meleeCounter += hero.DeltaTime;
                if (meleeCounter >= meleeFrameRate)
                {
                    meleeCounter -= meleeFrameRate;
                    meleeFrame++;
                    AnimateMelee();
                }
            }
            return false;
        }

        public override void AnimateMelee()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.RollingFrames = 0;
            if (meleeFrame == 1)
            {
                meleeCounter -= 0.06667f;
            }
            if (meleeFrame <= 2)
            {
                wallHasHit = false;
            }
            if (meleeFrame >= endFrame - 1 && hero.MeleeFollowUp)
            {
                meleeCounter -= 0.033f;
                meleeFrame = 0;
                hero.MeleeFollowUp = false;
                wallHasHit = false;
                wallHasHitForward = false;
                hero.ResetMeleeValues();
            }
            if (meleeFrame <= 2 && hero.MeleeFollowUp)
            {
                hero.MeleeFollowUp = false;
            }
            hero.FrameRate = frameRate;
            if (meleeFrame == hitFrame)
            {
                int wallHit = 0;
                if (Map.HitClosestUnit(owner, PlayerNum, damage, parsedDamageType, hitRangeX, hitRangeY, X + (owner.transform.localScale.x * hitOffsetX), Y + hitOffsetY,
                        owner.transform.localScale.x * knockbackX, knockbackY, true, true, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(meleeHitSounds, 0.6f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                    if (!wallHasHit && MapController.DamageGround(owner, 8, DamageType.Crush, 8f, X + (owner.transform.localScale.x * 11f), Y + 11f, null, false))
                    {
                        wallHit = 1;
                    }
                }
                else if (!wallHasHit && MapController.DamageGround(owner, 8, DamageType.Crush, 8f, X + (owner.transform.localScale.x * 16f), Y + 11f, null, false))
                {
                    wallHit = 2;
                }
                else if (!wallHasHit && (MapController.DamageGround(owner, 8, DamageType.Crush, 8f, X + (owner.transform.localScale.x * 15f), Y + 4f, null, false) ||
                                         MapController.DamageGround(owner, 8, DamageType.Crush, 8f, X + (owner.transform.localScale.x * 9f), Y + 4f, null, false)))
                {
                    wallHit = 3;
                }
                else
                {
                    sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
                if (wallHit > 0)
                {
                    Sound wallSound = sound;
                    if (wallSound == null)
                    {
                        wallSound = Sound.GetInstance();
                    }
                    if (wallSound != null)
                    {
                        wallSound.PlaySoundEffectAt(wallHitSounds, wallHitVolume, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    wallHasHit = true;
                    if (wallHit == 1)
                    {
                        wallHasHitForward = true;
                        EffectsController.CreateSparkShower(X + (owner.transform.localScale.x * 13f), Y + 7f, 8, 5f, 150f, owner.transform.localScale.x * -110f, 100f, 0.4f, 0f);
                        EffectsController.CreateProjectilePopEffect(X + (owner.transform.localScale.x * 11f), Y + 7f);
                    }
                    else if (wallHit == 2)
                    {
                        wallHasHitForward = true;
                        EffectsController.CreateSparkShower(X + (owner.transform.localScale.x * 14f), Y + 7f, 8, 5f, 150f, owner.transform.localScale.x * -110f, 100f, 0.4f, 0f);
                        EffectsController.CreateProjectilePopEffect(X + (owner.transform.localScale.x * 14f), Y + 7f);
                    }
                    else
                    {
                        EffectsController.CreateSparkShower(X + (owner.transform.localScale.x * 11f), Y + 2f, 8, 5f, 150f, 0f, 150f, 0.4f, 0f);
                        EffectsController.CreateProjectilePopEffect(X + (owner.transform.localScale.x * 11f), Y + 2f);
                    }
                }
                hero.MeleeChosenUnit = null;
                if (hitTerrain && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
            }
            if (hero.WallClimbing)
            {
                hero.DoingMelee = false;
                meleeFrame = 0;
                return;
            }
            int num = animationColumn + Mathf.Clamp(meleeFrame, 0, animationFrameCount - 1);
            hero.SetGunSprite(num, wallHasHitForward ? wallHitAnimationRow : animationRow);
            if (meleeFrame == 4)
            {
                meleeCounter -= 0.0334f;
            }
            if (meleeFrame >= endFrame)
            {
                meleeFrame = 0;
                hero.CancelMelee();
                return;
            }
            Mook nearbyMook = hero.NearbyMook;
            if (meleeFrame == 2 && nearbyMook != null && nearbyMook.CanBeThrown() && hero.HighFive)
            {
                hero.CancelMelee();
                hero.ThrowBackMook(nearbyMook);
                Transform parentedToTransform = nearbyMook.GetParentedToTransform();
                if (parentedToTransform != null && parentedToTransform.name.IndexOf("BOSS", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Utility.AchievementManager.AwardAchievement(Utility.Achievement.noticket, PlayerNum);
                }
                hero.NearbyMook = null;
            }
            else if (meleeFrame == 2)
            {
                sound.PlaySoundEffectAt(specialAttackSounds, 0.2f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
            }
        }

        public override void HandleAfterCheckInput()
        {
            if (!hero.DoingMelee)
            {
                swinging = false;
            }
            else if (swinging)
            {
                owner.down = false;
            }
        }

        public override void CancelMelee()
        {
            swinging = false;
            RestoreNormalMaterial();
        }

        public override void HandleAfterRunGun()
        {
            if (!hero.DoingMelee)
            {
                RestoreNormalMaterial();
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            RestoreNormalMaterial();
            return base.HandleDeath(xI, yI, damage);
        }

        public override void Cleanup()
        {
            base.Cleanup();
            RestoreNormalMaterial();
        }

        private void RestoreNormalMaterial()
        {
            Material armless = swappedArmlessMaterial;
            if (armless == null)
            {
                return;
            }
            swappedArmlessMaterial = null;
            if (owner != null && normalMaterial != null && ShowsSheet(owner.GetComponent<Renderer>().sharedMaterial, armless))
            {
                hero.Sprite.SetMaterialAndRefresh(normalMaterial);
            }
        }
    }
}
