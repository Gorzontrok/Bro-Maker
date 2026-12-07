using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Xebro's chakram throw special.</summary>
    [SpecialPreset("Xebro")]
    public class XebroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.Xebro;

        /// <summary>Playback volume for the throw sound.</summary>
        public float throwSoundVolume = 0.5f;

        /// <summary>
        /// Projectile thrown by the special, one per use; a chakram refunds a special ammo when caught and carries its own flight speed, so `speed` and `speedY` apply only to
        /// other projectiles, and `count` and `spread` have no effect.
        /// </summary>
        public ProjectileConfig projectile = new ProjectileConfig
        {
            speed = 240f,
            offsetX = 6.5f,
            offsetY = 6.5f
        };

        [JsonIgnore] internal List<Chakram> thrownChakram = new List<Chakram>();
        [JsonIgnore] internal BroBase.MeleeType meleeTypeBeforeThrow = BroBase.MeleeType.Punch;
        [JsonIgnore] internal bool meleeTypeOverridden;
        [JsonIgnore] private bool ownerIsXebro;
        [JsonIgnore] private XebroDisableListener disableListener;

        public XebroSpecial()
        {
            animationColumn = 17;
            animationRow = 5;
            animationFrameCount = 8;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerIsXebro = owner is Xebro;
            Xebro xebro = HeroController.GetHeroPrefab(SourceBroType) as Xebro;
            projectile.Initialize(owner, xebro != null ? xebro.chakramPrefab : null);
            RemoveDisableListener();
            disableListener = owner.gameObject.AddComponent<XebroDisableListener>();
            disableListener.owner = owner;
            disableListener.onDisable = KillThrownChakrams;
            disableListener.ownerWasEnabled = this.owner.enabled;
        }

        public override void Cleanup()
        {
            RemoveDisableListener();
            KillThrownChakrams();
            base.Cleanup();
        }

        private void RemoveDisableListener()
        {
            if (disableListener == null)
            {
                return;
            }
            // Destroying the component sends it OnDisable, which must not kill the chakrams.
            disableListener.onDisable = null;
            Object.Destroy(disableListener);
            disableListener = null;
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                owner.SpecialAmmo--;
                if (owner.IsMine)
                {
                    bool isChakram = projectile.basePrefab is Chakram;
                    Vector3 velocity = isChakram ? new Vector3(owner.transform.localScale.x, -1f).normalized : new Vector3(Direction * projectile.speed, projectile.speedY);
                    Projectile thrown = ProjectileController.SpawnProjectileOverNetwork(projectile.basePrefab, owner, X + (Direction * projectile.offsetX), Y + projectile.offsetY,
                        velocity.x, velocity.y, true, PlayerNum, false, false, 0f);
                    if (isChakram)
                    {
                        thrownChakram.Add(thrown as Chakram);
                    }
                    Sound.GetInstance().PlaySoundEffectAt(throwSounds, throwSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    if (isChakram && ownerIsXebro)
                    {
                        if (!meleeTypeOverridden)
                        {
                            meleeTypeBeforeThrow = owner.meleeType;
                            meleeTypeOverridden = true;
                        }
                        owner.meleeType = BroBase.MeleeType.Custom;
                    }
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            KillThrownChakrams();
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleStartPilotingUnit()
        {
            KillThrownChakrams();
            return base.HandleStartPilotingUnit();
        }

        public override bool HandleAttachToHeli()
        {
            KillThrownChakrams();
            return base.HandleAttachToHeli();
        }

        private void KillThrownChakrams()
        {
            for (int i = 0; i < thrownChakram.Count; i++)
            {
                if (thrownChakram[i] != null)
                {
                    thrownChakram[i].Death();
                }
            }
            thrownChakram.Clear();
        }
    }

    /// <summary>Runs `onDisable` when its owner's object or script is disabled.</summary>
    internal class XebroDisableListener : MonoBehaviour
    {
        internal Behaviour owner;
        internal System.Action onDisable;
        internal bool ownerWasEnabled;

        private void LateUpdate()
        {
            if (onDisable == null || owner == null)
            {
                return;
            }
            bool ownerEnabled = owner.enabled;
            if (ownerWasEnabled && !ownerEnabled)
            {
                onDisable();
            }
            ownerWasEnabled = ownerEnabled;
        }

        private void OnDisable()
        {
            onDisable?.Invoke();
        }
    }
}
