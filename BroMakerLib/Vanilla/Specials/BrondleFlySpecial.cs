using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Extensions;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Seth Brondle's teleport-and-telefrag special. On the bro's own client, which alone runs the telefrag, a press with ammo outside the cooldown ends its animation on
    /// `triggerFrame`, while other players see the whole animation, so `animationFrameCount` bounds only the other presses and what other players see.
    /// </summary>
    [SpecialPreset("SethBrondle")]
    public class BrondleFlySpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BrondleFly;

        /// <summary>Minimum time in seconds between successive teleport uses.</summary>
        public float cooldownTime = 0.12f;

        /// <summary>
        /// Half-width of the square around the bro searched for an enemy to telefrag, and the distance along the held or facing direction that a teleport with no enemy targeted
        /// tries first.
        /// </summary>
        public float targetRange = 80f;

        /// <summary>Maximum angle in degrees from the input direction when targeting an enemy.</summary>
        public float maxTargetAngle = 50f;

        /// <summary>Half-width of the square the secondary enemy scan covers around the resolved target position.</summary>
        public float secondarySearchRange = 32f;

        /// <summary>Special ammo is used only by a teleport that moves the bro more than this distance along either axis.</summary>
        public float teleportMinDistance = 16f;

        /// <summary>Volume of the teleport sound effect.</summary>
        public float teleportSoundVolume = 0.5f;

        /// <summary>Speed at which the camera lerps from the pre-teleport position to the new position.</summary>
        public float camLerpSpeed = 2f;

        /// <summary>Damage dealt to the Satan miniboss on a telefrag (regular enemies are one-shot).</summary>
        public int satanDamage = 50;

        /// <summary>Vertical velocity applied when teleporting while holding up.</summary>
        public float jumpYI = 120f;

        [JsonIgnore] private float cooldownTimer;
        [JsonIgnore] private float camLerp = 1f;
        [JsonIgnore] private Vector3 teleportPos;
        [JsonIgnore] private SpriteSM teleportOutAnimation;
        [JsonIgnore] private SpriteSM teleportInAnimation;
        public AudioClip teleportSound;
        public Material coveredInBloodMaterial;
        [JsonIgnore] private Material normalMaterial;
        [JsonIgnore] private bool ownerIsBrondleFly;

        public BrondleFlySpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            ownerIsBrondleFly = owner is BrondleFly;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BrondleFly brondleFly = HeroController.GetHeroPrefab(SourceBroType) as BrondleFly;
            if (brondleFly == null)
            {
                return;
            }
            if (teleportOutAnimation == null)
            {
                teleportOutAnimation = brondleFly.teleportOutAnimation;
            }
            if (teleportInAnimation == null)
            {
                teleportInAnimation = brondleFly.teleportInAnimation;
            }
            if (teleportSound == null)
            {
                teleportSound = brondleFly.teleportSound;
            }
            if (coveredInBloodMaterial == null)
            {
                coveredInBloodMaterial = brondleFly.coveredInBloodMaterial;
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0 && !owner.hasBeenCoverInAcid)
            {
                if (cooldownTimer <= 0f)
                {
                    cooldownTimer = cooldownTime;
                    if (owner.IsMine)
                    {
                        teleportPos = owner.transform.position;
                        camLerp = 0f;

                        Vector3 direction = (owner.left ? Vector3.left : Vector3.zero) + (owner.right ? Vector3.right : Vector3.zero) + (owner.up ? Vector3.up : Vector3.zero) +
                                            (owner.down ? Vector3.down : Vector3.zero);
                        if (direction != Vector3.zero)
                        {
                            direction.Normalize();
                        }
                        else
                        {
                            direction = new Vector3(owner.transform.localScale.x, 0f, 0f);
                        }

                        Vector3 targetPos = owner.transform.position + (direction * targetRange);
                        List<Unit> units = Map.GetUnitsInRange(targetRange, targetRange, X, Y, false);
                        float bestAngle = maxTargetAngle;
                        Unit bestUnit = null;
                        foreach (Unit unit in units)
                        {
                            if (unit.IsEnemy && !(unit is Tank))
                            {
                                Vector3 toUnit = unit.transform.position - owner.transform.position;
                                float angle = Vector3.Angle(toUnit, direction);
                                if (angle < bestAngle)
                                {
                                    bestAngle = angle;
                                    bestUnit = unit;
                                }
                            }
                        }

                        bool canTeleport = false;
                        if (bestUnit == null)
                        {
                            Vector3 searchDirection = direction;
                            searchDirection.Normalize();
                            Vector3 original = targetPos;
                            bool found = false;
                            int i = 0;
                            while (i < 5 && !found)
                            {
                                if (!Map.IsWithinBounds(targetPos) || Physics.CheckSphere(targetPos, 2f, Map.groundLayer))
                                {
                                    targetPos += Vector3.up * 16f;
                                }
                                else
                                {
                                    found = true;
                                }
                                i++;
                            }
                            if (!found)
                            {
                                targetPos = original + (searchDirection * 16f) + (Vector3.up * 4f);
                                for (int j = 0; j < 6; j++)
                                {
                                    if (!Map.IsWithinBounds(targetPos) || Physics.CheckSphere(targetPos, 2f, Map.groundLayer))
                                    {
                                        targetPos -= searchDirection * 16f;
                                    }
                                    else
                                    {
                                        found = true;
                                    }
                                }
                            }
                            if (found)
                            {
                                RaycastHit hit;
                                if (Physics.Raycast(targetPos + Vector3.up, Vector3.down, out hit, 32f, Map.groundLayer))
                                {
                                    targetPos = hit.point;
                                }
                                canTeleport = true;
                            }
                            else
                            {
                                targetPos = original;
                                canTeleport = false;
                            }
                            units = Map.GetUnitsInRange(secondarySearchRange, secondarySearchRange, targetPos.x, targetPos.y, false);
                            if (units.Count > 0)
                            {
                                foreach (Unit unit in units)
                                {
                                    if (unit.IsEnemy && !(unit is Tank))
                                    {
                                        bestUnit = unit;
                                        canTeleport = true;
                                        break;
                                    }
                                }
                            }
                        }
                        else
                        {
                            canTeleport = true;
                        }

                        if (bestUnit != null)
                        {
                            targetPos = bestUnit.transform.position;
                            if (!(bestUnit is SatanMiniboss))
                            {
                                bestUnit.Damage(bestUnit.health, DamageType.Normal, 500f, 500f, (int)Direction, owner, bestUnit.X, bestUnit.Y);
                                bestUnit.GibNow(DamageType.Crush, 0f, 100f);
                            }
                            else
                            {
                                bestUnit.Damage(satanDamage, DamageType.Knock, 0f, 360f, (int)Direction, owner, bestUnit.X, bestUnit.Y - 2f);
                            }
                            if (coveredInBloodMaterial != null)
                            {
                                if (normalMaterial == null)
                                {
                                    normalMaterial = hero.DefaultMaterial;
                                }
                                hero.DefaultMaterial = coveredInBloodMaterial;
                                if (ownerIsBrondleFly)
                                {
                                    owner.SetFieldValue("isBloody", true);
                                }
                                hero.Sprite.SetMaterialAndRefresh(coveredInBloodMaterial);
                            }
                        }

                        if (teleportOutAnimation != null)
                        {
                            SpriteSM outEffect = Object.Instantiate(teleportOutAnimation);
                            outEffect.transform.position = owner.transform.position;
                        }

                        if (canTeleport)
                        {
                            if (Mathf.Abs(targetPos.x - X) > teleportMinDistance || Mathf.Abs(targetPos.y - Y) > teleportMinDistance)
                            {
                                owner.SpecialAmmo--;
                            }
                            hero.PressSpecialFacingDirection = 0;
                            owner.SetXY(targetPos.x, targetPos.y);
                            owner.SetPosition();
                        }

                        owner.xI = 0f;
                        if (owner.up)
                        {
                            hero.JumpTime = 0.1f;
                            owner.yI = jumpYI;
                        }
                        else
                        {
                            owner.yI = 0f;
                        }

                        if (teleportInAnimation != null)
                        {
                            SpriteSM inEffect = Object.Instantiate(teleportInAnimation);
                            inEffect.transform.parent = owner.transform;
                            inEffect.transform.localPosition = -Vector3.forward;
                        }

                        Sound.GetInstance().PlayAudioClip(teleportSound, owner.transform.position, teleportSoundVolume, Random.Range(0.8f, 1.2f), false, false, 0f, false, false);

                        hero.UsingSpecial = false;
                    }
                }
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }

        public override void Cleanup()
        {
            if (owner == null || normalMaterial == null)
            {
                return;
            }
            hero.DefaultMaterial = normalMaterial;
            if (ownerIsBrondleFly)
            {
                owner.SetFieldValue("isBloody", false);
            }
            hero.Sprite.SetMaterialAndRefresh(normalMaterial);
        }

        public override bool HandleUpdate()
        {
            if (camLerp < 1f)
            {
                camLerp += Time.deltaTime * camLerpSpeed;
                camLerp = Mathf.Clamp01(camLerp);
            }
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }
            return true;
        }

        public override bool HandleGetFollowPosition(ref Vector3 result)
        {
            if (camLerp < 1f)
            {
                Vector3 lerped = Vector3.Lerp(teleportPos, owner.transform.position, camLerp);
                result = new Vector3(lerped.x, lerped.y, 0f);
                return false;
            }
            return base.HandleGetFollowPosition(ref result);
        }
    }
}
