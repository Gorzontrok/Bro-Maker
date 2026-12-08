using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bronnar Jensen's remote-controlled explosive car special. The throw animates the gun sprite and ends once the car spawns on `triggerFrame`, so `animationRow`,
    /// `animationColumn`, `deactivateGun` and `instantUse` have no effect, and `animationFrameCount`, `frameRate` and `blockMovement` act only on the frames before the car
    /// spawns.
    /// </summary>
    [SpecialPreset("BronnarJensen")]
    public class BronnarJensenSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BronnarJensen;

        /// <summary>Gun sprite frame the recoil counts down from, starting on the same press that starts the throw animation.</summary>
        public int pressGunFrame = 4;

        /// <summary>Gun sprite column the throw animation counts down from, one column per frame.</summary>
        public int throwGunColumn = 5;

        /// <summary>
        /// Gun sprite row used by the throw animation, and on a bro other than Bronnar Jensen by its recoil. Other art on this row shows during the throw, so a bro with its own
        /// gun art needs a row laid out for it.
        /// </summary>
        public int throwGunRow = 0;

        [JsonIgnore] private RemoteControlExplosiveCar remoteControlVehiclePrefab;
        [JsonIgnore] private RemoteControlExplosiveCar remoteVehicle;
        [JsonIgnore] private float projectileTime;
        [JsonIgnore] private float controllingRCVDelay;

        public BronnarJensenSpecial()
        {
            animationFrameCount = 6;
            triggerFrame = 0;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BronnarJensen bronnar = HeroController.GetHeroPrefab(SourceBroType) as BronnarJensen;
            if (bronnar == null)
            {
                return;
            }
            remoteControlVehiclePrefab = bronnar.remoteControlVehiclePrefab;
        }

        public override void PressSpecial()
        {
            if (!hero.DoingMelee && owner.SpecialAmmo > 0 && owner.health > 0)
            {
                hero.UsingSpecial = true;
                owner.frame = 0;
                ResetTriggerFrames();
                if (owner is BronnarJensen)
                {
                    hero.GunFrame = pressGunFrame;
                    hero.ChangeFrame();
                }
                else
                {
                    hero.ChangeFrame();
                    StartGunCountdown(pressGunFrame, throwGunRow);
                }
            }
        }

        public override void AnimateSpecial()
        {
            hero.SetSpriteOffset(0f, 0f);
            hero.ActivateGun();
            hero.FrameRate = frameRate;
            hero.SetGunSprite(throwGunColumn - owner.frame, throwGunRow);
            if (IsTriggerFrame(triggerFrame))
            {
                UseSpecial();
            }
            if (owner.frame >= animationFrameCount - 1)
            {
                if (owner is BronnarJensen)
                {
                    hero.GunFrame = 0;
                }
                else
                {
                    EndGunCountdown();
                }
                owner.frame = 0;
                hero.UsingSpecial = false;
            }
        }

        public override void UseSpecial()
        {
            if (owner.hasBeenCoverInAcid)
            {
                return;
            }

            if (owner.SpecialAmmo > 0 && remoteVehicle == null)
            {
                owner.SpecialAmmo--;
                if (owner.IsEnemy ? owner.IsLocalMook : owner.IsMine)
                {
                    projectileTime = Time.time;
                    remoteVehicle = Networking.Networking.Instantiate<RemoteControlExplosiveCar>(remoteControlVehiclePrefab, owner.transform.position, Quaternion.identity, false);
                    remoteVehicle.playerNum = PlayerNum;
                    remoteVehicle.Knock(DamageType.Bounce, owner.transform.localScale.x * 100f, 100f, false);
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override void HandleAfterCheckInput()
        {
            if (remoteVehicle != null && remoteVehicle.gameObject.activeInHierarchy)
            {
                remoteVehicle.wasUp = remoteVehicle.up;
                remoteVehicle.wasDown = remoteVehicle.down;
                remoteVehicle.wasLeft = remoteVehicle.left;
                remoteVehicle.wasRight = remoteVehicle.right;
                remoteVehicle.wasButtonJump = remoteVehicle.buttonJump;
                remoteVehicle.up = owner.up;
                remoteVehicle.down = owner.down;
                remoteVehicle.left = owner.left;
                remoteVehicle.right = owner.right;
                remoteVehicle.buttonJump = owner.buttonJump;
                owner.up = false;
                owner.left = false;
                owner.right = false;
                owner.down = false;
                owner.buttonJump = false;
                if (Time.time - projectileTime > 0.56f && ((owner.special && !owner.wasSpecial) || (owner.fire && !owner.wasFire)))
                {
                    hero.ControllingProjectile = false;
                    hero.UsingSpecial = false;
                    remoteVehicle.Explode();
                }
                hero.UsingSpecial = false;
                owner.fire = false;
                controllingRCVDelay = 0.25f;
            }
            else
            {
                if (controllingRCVDelay > 0f)
                {
                    controllingRCVDelay -= hero.DeltaTime;
                    owner.up = false;
                    owner.left = false;
                    owner.right = false;
                    owner.down = false;
                    hero.UsingSpecial = false;
                    owner.fire = false;
                }
                hero.ControllingProjectile = false;
            }
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (remoteVehicle != null)
            {
                remoteVehicle.Explode();
            }
            return base.HandleDeath(xI, yI, damage);
        }
    }
}
