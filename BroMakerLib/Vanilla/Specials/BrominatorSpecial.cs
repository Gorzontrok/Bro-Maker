using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using Newtonsoft.Json;
using UnityEngine;
using Utility;
using World.Generation.MapGenV4;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Brominator's metal-exoskeleton mode.</summary>
    [SpecialPreset("Brominator")]
    public class BrominatorSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Brominator;

        /// <summary>Duration of metal mode outside deathmatch and proc-gen levels.</summary>
        public float normalDuration = 5.5f;

        /// <summary>Duration of metal mode in deathmatch.</summary>
        public float deathMatchDuration = 4.5f;

        /// <summary>Duration of metal mode in proc-gen levels.</summary>
        public float procGenDuration = 2f;

        /// <summary>Speed multiplier applied while in metal mode.</summary>
        public float speedMultiplier = 0.7f;

        /// <summary>Fraction of a hit's knockback the bro still takes while in metal mode. It has no effect when the owner is Brominator.</summary>
        public float knockbackAbsorption = 0.1f;

        /// <summary>
        /// Fraction of the bro's speed that blast knockback against the direction the bro runs in is clamped to while in metal mode. It has no effect when the owner is Brominator.
        /// </summary>
        public float blastSpeedClamp = 0.12f;

        /// <summary>
        /// Duration of the invulnerability window granted when metal mode ends outside deathmatch. It is never less than half a second when the owner is Brominator.
        /// </summary>
        public float endInvulnerableTime = 0.5f;

        public Material metalBrominator;
        public Material metalGunBrominator;
        public Material brominatorRobotAvatar;

        /// <summary>Whether metal mode is active.</summary>
        [JsonIgnore]
        public bool BrominatorMode { get; private set; }

        [JsonIgnore] private float brominatorTime;
        [JsonIgnore] private Material normalMaterial;
        [JsonIgnore] private Material normalGunMaterial;
        [JsonIgnore] private Material normalAvatar;
        [JsonIgnore] private Brominator ownerAsBrominator;

        public BrominatorSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        private void SyncModeToOwner(bool mode)
        {
            BrominatorMode = mode;
            if (ownerAsBrominator != null)
            {
                ownerAsBrominator.brominatorMode = mode;
                ownerAsBrominator.SetFieldValue("brominatorTime", brominatorTime);
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerAsBrominator = owner as Brominator;

            if (ownerAsBrominator != null)
            {
                BrominatorMode = ownerAsBrominator.brominatorMode;
            }
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Brominator brominator = HeroController.GetHeroPrefab(SourceBroType) as Brominator;
            if (brominator == null)
            {
                return;
            }

            if (metalBrominator == null)
            {
                metalBrominator = brominator.metalBrominator;
            }
            if (metalGunBrominator == null)
            {
                metalGunBrominator = brominator.metalGunBrominator;
            }
            if (brominatorRobotAvatar == null)
            {
                brominatorRobotAvatar = brominator.brominatorRobotAvatar;
            }
        }

        public override void UseSpecial()
        {
            if (!BrominatorMode)
            {
                if (owner.SpecialAmmo > 0)
                {
                    owner.SpecialAmmo--;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                    if (ProcGenGameMode.UseProcGenRules)
                    {
                        brominatorTime = procGenDuration;
                    }
                    else if (!GameModeController.IsDeathMatchMode)
                    {
                        brominatorTime = normalDuration;
                    }
                    else
                    {
                        brominatorTime = deathMatchDuration;
                    }
                    SyncModeToOwner(true);
                    if (normalMaterial == null)
                    {
                        normalMaterial = owner.GetFieldValue<Material>("defaultMaterial");
                    }
                    if (normalGunMaterial == null)
                    {
                        normalGunMaterial = owner.GetFieldValue<Material>("gunMaterial");
                    }
                    if (normalAvatar == null && PlayerNum >= 0 && PlayerNum < HeroController.players.Length)
                    {
                        Player player = HeroController.players[PlayerNum];
                        if (player != null && player.hud != null && player.hud.avatar != null)
                        {
                            normalAvatar = player.hud.avatar.GetComponent<Renderer>().sharedMaterial;
                        }
                    }
                    if (metalBrominator != null)
                    {
                        hero.Sprite.SetMaterialAndRefresh(metalBrominator);
                    }
                    if (brominatorRobotAvatar != null)
                    {
                        HeroController.SetAvatarMaterial(PlayerNum, brominatorRobotAvatar);
                    }
                    if (metalGunBrominator != null)
                    {
                        owner.gunSprite.SetMaterialAndRefresh(metalGunBrominator);
                    }
                    ChangeOwnerSpeed(speedMultiplier);
                }
                else
                {
                    HeroController.FlashSpecialAmmo(PlayerNum);
                }
            }
        }

        public override bool HandleCanBeImpaledByGroundSpikes(ref bool result)
        {
            if (BrominatorMode)
            {
                result = false;
                return false;
            }
            return base.HandleCanBeImpaledByGroundSpikes(ref result);
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if (ownerAsBrominator != null)
            {
                return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
            }
            if (!BrominatorMode)
            {
                return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
            }

            Helicopter helicopter = damageSender as Helicopter;
            if (helicopter)
            {
                helicopter.Damage(new DamageObject(helicopter.health, DamageType.Explosion, 0f, 0f, X, Y, owner));
            }
            SawBlade sawBlade = damageSender as SawBlade;
            if (sawBlade != null)
            {
                sawBlade.Damage(new DamageObject(sawBlade.health, DamageType.Explosion, 0f, 0f, X, Y, owner));
            }
            MookDog mookDog = damageSender as MookDog;
            if (mookDog != null)
            {
                mookDog.Panic((int)Mathf.Sign(xI) * -1, 2f, true);
            }
            owner.xIBlast += (xI * knockbackAbsorption) + (damage * 0.03f);
            owner.yI += (yI * knockbackAbsorption) + (damage * 0.03f);
            return false;
        }

        public override void HandleAfterAddSpeedLeft()
        {
            if (ownerAsBrominator != null || !BrominatorMode)
            {
                return;
            }
            if (owner.xIBlast > owner.speed * blastSpeedClamp)
            {
                owner.xIBlast = owner.speed * blastSpeedClamp;
            }
        }

        public override void HandleAfterAddSpeedRight()
        {
            if (ownerAsBrominator != null || !BrominatorMode)
            {
                return;
            }
            if (owner.xIBlast < owner.speed * -blastSpeedClamp)
            {
                owner.xIBlast = owner.speed * -blastSpeedClamp;
            }
        }

        public override void Update()
        {
            if (BrominatorMode)
            {
                if (brominatorTime > 0f)
                {
                    brominatorTime -= hero.DeltaTime;
                }
                else
                {
                    EndBrominatorMode();
                    if (!GameModeController.IsDeathMatchMode)
                    {
                        hero.SetInvulnerable(endInvulnerableTime, true, false);
                    }
                }
            }
        }

        private void EndBrominatorMode()
        {
            SyncModeToOwner(false);
            if (normalMaterial != null)
            {
                hero.Sprite.SetMaterialAndRefresh(normalMaterial);
            }
            if (normalGunMaterial != null)
            {
                owner.gunSprite.SetMaterialAndRefresh(normalGunMaterial);
            }
            if (normalAvatar != null)
            {
                HeroController.SetAvatarMaterial(PlayerNum, normalAvatar);
            }
            RestoreOwnerSpeed();
        }

        public override void Cleanup()
        {
            if (owner != null && BrominatorMode)
            {
                EndBrominatorMode();
            }
            base.Cleanup();
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (ownerAsBrominator == null && BrominatorMode)
            {
                AchievementManager.AwardAchievement(Achievement.illbeback, PlayerNum);
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            if (ownerAsBrominator == null && BrominatorMode)
            {
                AchievementManager.AwardAchievement(Achievement.illbeback, PlayerNum);
            }
            return base.HandleGib(damageType, xI, yI);
        }
    }
}
