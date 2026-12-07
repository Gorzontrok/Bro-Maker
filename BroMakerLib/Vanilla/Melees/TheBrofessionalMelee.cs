using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// The Brofessional's teleport-stab melee. `frameRate` times only the teleport-in, the stab taking `knifeEarlyFrameRate` and `knifeLateFrameRate`, `hitFrame` applies only
    /// to a stab on the ground, and `restartFrame`, `jumpingAnimationRow`, `jumpingAnimationColumn`, `hitFrameCounterDelay` and `attackOnFollowUpFrames` have no effect. The
    /// stab hits without a knockback, so `knockbackX` and `knockbackY` give only its hit speed, which moves most units only when the stab kills them, and a mook that can be
    /// assassinated, killed on the ground with `SilencedBullet` damage, drops in place, `knockbackX` setting only which way it faces.
    /// </summary>
    [MeleePreset("TheBrofessional")]
    public class TheBrofessionalMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.TheBrofessional;
        [JsonIgnore] private bool teleporting;
        [JsonIgnore] private bool teleported;
        [JsonIgnore] private float _lastTeleportTime;
        [JsonIgnore] private int teleportFrame;
        [JsonIgnore] private int teleportDirection;
        [JsonIgnore] private int teleportHoldFrames;
        [JsonIgnore] private bool pressedDownAtStartOfTeleport;
        [JsonIgnore] private bool pressedUpAtStartOfTeleport;
        [JsonIgnore] private Unit teleportTargetEnemy;
        [JsonIgnore] private float meleeDelay;
        [JsonIgnore] private bool startingStab;

        /// <summary>Sprite sheet row of the teleport animations.</summary>
        public int teleportRow = 7;

        /// <summary>Starting column of the teleport-in animation.</summary>
        public int teleportInColumn = 23;

        /// <summary>Column the teleport-out animation starts at and counts down from.</summary>
        public int teleportOutColumn = 27;

        public int maxTeleportHoldFrames = 30;

        /// <summary>
        /// Number of sprite sheet columns the teleport-in steps through from `teleportInColumn`, holding the last until the teleport, which comes after 9 frames, or later while
        /// melee is held.
        /// </summary>
        public int teleportInFrameCount = 9;

        /// <summary>
        /// Number of sprite sheet columns the teleport-out steps through down from `teleportOutColumn`, holding the last, the teleport-out lasting 4 frames.
        /// </summary>
        public int teleportOutFrameCount = 7;

        /// <summary>Frame the stab lands on while airborne, replacing `hitFrame`.</summary>
        public int jumpingHitFrame = 1;

        /// <summary>Seconds per frame during the teleport-out animation, and of the first stab frame after a teleport to an enemy.</summary>
        public float teleportOutFrameRate = 0.033f;

        /// <summary>Seconds per frame for the opening frames of the stab animation.</summary>
        public float knifeEarlyFrameRate = 0.025f;

        /// <summary>Seconds per frame for the remaining frames of the stab animation.</summary>
        public float knifeLateFrameRate = 0.033f;

        public AudioClip[] attack2Sounds;
        public AudioClip[] attack3Sounds;

        public TheBrofessionalMelee()
        {
            meleeType = BroBase.MeleeType.TeleportStab;
            customStart = true;
            punchMovement = false;
            animationRow = 1;
            animationColumn = 21;
            animationFrameCount = 11;
            frameRate = 0.025f;
            damage = 8;
            damageType = "SilencedBullet";
            hitRangeX = 24f;
            hitRangeY = 24f;
            hitOffsetX = 8f;
            hitOffsetY = 8f;
            knockbackX = 200f;
            knockbackY = 0f;
            terrainDamage = 2;
            hitFrame = 4;
            restartFrame = 3;
            endFrame = 10;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro != null)
            {
                if (attack2Sounds == null)
                {
                    attack2Sounds = sourceBro.soundHolder.attack2Sounds.CloneArray();
                }
                if (attack3Sounds == null)
                {
                    attack3Sounds = sourceBro.soundHolder.attack3Sounds.CloneArray();
                }
            }
        }

        public override void Cleanup()
        {
            if (teleporting && owner != null)
            {
                owner.invulnerable = false;
            }
        }

        public override void Update()
        {
            meleeDelay -= hero.DeltaTime;
        }

        public override void StartMelee()
        {
            if (owner.skinnedMookOnMyBack != null)
            {
                hero.CancelMelee();
                hero.ThrowBackMook(owner.skinnedMookOnMyBack);
                hero.NearbyMook = null;
                return;
            }
            if (teleporting || (hero.DoingMelee && !hero.MeleeHasHit))
            {
                return;
            }
            if (!hero.DoingMelee)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
                owner.xI = 0f;
                owner.yI = 0f;
            }
            owner.dashing = false;
            hero.StartMeleeCommon();
            if (meleeDelay <= 0f || owner.IsOnGround())
            {
                teleportTargetEnemy = null;
                teleportHoldFrames = 0;
                teleportFrame = 0;
                pressedDownAtStartOfTeleport = owner.down;
                pressedUpAtStartOfTeleport = owner.up;
                if (pressedUpAtStartOfTeleport)
                {
                    teleportTargetEnemy = Map.GetNearbyMookVertical(40f, 96f, owner.X, owner.Y, 1, false);
                }
                else if (pressedDownAtStartOfTeleport)
                {
                    teleportTargetEnemy = Map.GetNearbyMookVertical(40f, 96f, owner.X, owner.Y, -1, false);
                }
                int num;
                if (owner.left)
                {
                    num = -1;
                }
                else if (owner.right)
                {
                    num = 1;
                }
                else
                {
                    num = (int)owner.transform.localScale.x;
                }
                if (teleportTargetEnemy == null && !pressedUpAtStartOfTeleport && !pressedDownAtStartOfTeleport)
                {
                    teleportTargetEnemy = Map.GetNearbyMook(160f, 12f, owner.X, owner.Y, num, false);
                }
                if (teleportTargetEnemy == null && !pressedUpAtStartOfTeleport && !pressedDownAtStartOfTeleport)
                {
                    teleportTargetEnemy = Map.GetNearbyMook(15f, 12f, owner.X, owner.Y, -num, false);
                }
                if (teleportTargetEnemy == null && owner.actionState == ActionState.Jumping)
                {
                    if (owner.yI > 20f)
                    {
                        teleportTargetEnemy = Map.GetNearbyMook(100f, 24f, owner.X, owner.Y + 12f, num, false);
                    }
                    else if (owner.yI < -20f)
                    {
                        teleportTargetEnemy = Map.GetNearbyMook(100f, 24f, owner.X, owner.Y - 12f, num, false);
                    }
                    else
                    {
                        teleportTargetEnemy = Map.GetNearbyMook(100f, 24f, owner.X, owner.Y, num, false);
                    }
                }
                if (teleportTargetEnemy == null || Mathf.Abs(teleportTargetEnemy.X - owner.X) > 12f || Mathf.Abs(teleportTargetEnemy.Y - owner.Y) > 12f)
                {
                    sound.PlaySoundEffectAt(attack2Sounds, 0.14f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                    teleporting = true;
                    teleported = false;
                    teleportDirection = (int)owner.transform.localScale.x;
                    owner.invulnerable = true;
                    owner.xI = 0f;
                    EffectsController.CreateNinjaSmokeEffect(owner.X, owner.Y, 0f, 0f);
                    hero.ChangeFrame();
                    owner.counter = 0f;
                }
            }
        }

        public override void AnimateMelee()
        {
            bool teleportStab = teleporting;
            if (teleporting && !teleported)
            {
                hero.DeactivateGun();
                hero.SetSpriteOffset(0f, 0f);
                hero.RollingFrames = 0;
                hero.FrameRate = frameRate;
                if (teleportFrame == 2)
                {
                    owner.invulnerable = true;
                }
                if (hero.HighFive && teleportFrame == 9)
                {
                    teleportHoldFrames++;
                    if (teleportHoldFrames < maxTeleportHoldFrames)
                    {
                        teleportFrame--;
                        owner.xI = 0f;
                        owner.yI = 0f;
                        if (teleportHoldFrames < 15)
                        {
                            pressedUpAtStartOfTeleport = owner.up;
                            pressedDownAtStartOfTeleport = owner.down;
                        }
                    }
                }
                if (teleportFrame == 9)
                {
                    owner.xI = 0f;
                    owner.xIBlast = 0f;
                    owner.yI = 0f;
                    hero.JumpTime = 0f;
                    owner.xIBlast = 0f;
                    if (teleportTargetEnemy != null && Mathf.Abs(teleportTargetEnemy.Y - owner.Y) < 20f)
                    {
                        bool canTeleport = true;
                        int collumn = Map.GetCollumn(teleportTargetEnemy.X);
                        int num = Map.GetCollumn(owner.X);
                        int num2 = 0;
                        int row = owner.row;
                        if (collumn < num)
                        {
                            int num3 = 0;
                            while (num > collumn && num3 < 40)
                            {
                                num--;
                                if (Map.IsBlockSolid(num, row))
                                {
                                    num2++;
                                }
                                if (num2 >= 4)
                                {
                                    canTeleport = false;
                                    break;
                                }
                                num3++;
                            }
                        }
                        else
                        {
                            if (collumn > num)
                            {
                                int num4 = 0;
                                while (num < collumn && num4 < 40)
                                {
                                    num++;
                                    if (Map.IsBlockSolid(num, row))
                                    {
                                        num2++;
                                    }
                                    if (num2 >= 4)
                                    {
                                        canTeleport = false;
                                        break;
                                    }
                                    num4++;
                                }
                            }
                        }
                        if (!canTeleport)
                        {
                            teleportTargetEnemy = null;
                        }
                    }
                    if (teleportTargetEnemy == null)
                    {
                        meleeDelay = 0.5f;
                    }
                    float headHeight = owner.headHeight;
                    float halfWidth = hero.HalfWidth;
                    LayerMask groundLayer = hero.GroundLayer;

                    if (teleportTargetEnemy != null)
                    {
                        RaycastHit raycastHit;
                        if ((pressedDownAtStartOfTeleport || pressedUpAtStartOfTeleport) && Mathf.Abs(teleportTargetEnemy.Y - owner.Y) > 8f)
                        {
                            teleportDirection = (int)Mathf.Sign(teleportTargetEnemy.Y - owner.Y);
                            if (Map.IsBlockSolid(teleportTargetEnemy.Y + (float)(teleportDirection * 13), teleportTargetEnemy.Y))
                            {
                                teleportDirection *= -1;
                            }
                            if (Map.IsBlockSolid(teleportTargetEnemy.Y + (float)(teleportDirection * 13), teleportTargetEnemy.Y))
                            {
                                teleportDirection = 0;
                            }
                        }
                        else if (Physics.Raycast(new Vector3(owner.X, owner.Y + headHeight - 2f, 0f), new Vector3((float)teleportDirection, 0f, 0f), out raycastHit,
                                     Mathf.Abs(owner.X - teleportTargetEnemy.X) + halfWidth + 15f, groundLayer))
                        {
                            if (!Map.IsBlockSolid(teleportTargetEnemy.X - (float)(teleportDirection * 15), owner.Y + 2f))
                            {
                                teleportDirection *= -1;
                            }
                            else if (!Map.IsBlockSolid(teleportTargetEnemy.X + (float)(teleportDirection * 15), owner.Y + 2f))
                            {
                                teleportDirection = 0;
                            }
                        }
                        else if (!Physics.Raycast(new Vector3(teleportTargetEnemy.X + (float)(teleportDirection * 15), teleportTargetEnemy.Y + 2f, 0f), new Vector3(0f, -1f, 0f),
                                     out raycastHit, 8f, groundLayer))
                        {
                            if (Physics.Raycast(new Vector3(teleportTargetEnemy.X - (float)(teleportDirection * 15), teleportTargetEnemy.Y + 2f, 0f), new Vector3(0f, -1f, 0f),
                                    out raycastHit, 8f, groundLayer))
                            {
                                teleportDirection *= -1;
                            }
                            else
                            {
                                teleportDirection = 0;
                            }
                        }
                        owner.SetXY(teleportTargetEnemy.X + (float)(teleportDirection * 15), teleportTargetEnemy.Y);
                        owner.xI = (float)(-(float)teleportDirection * 50);
                        if (teleportDirection != 0)
                        {
                            owner.ForceFaceDirection(-teleportDirection);
                        }
                    }
                    else
                    {
                        RaycastHit raycastHit2;
                        if (pressedUpAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y + 36f))
                        {
                            owner.Y += 36f;
                            owner.yI = 125f;
                        }
                        else if (pressedUpAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y + 48f))
                        {
                            owner.Y += 48f;
                            owner.yI = 125f;
                        }
                        else if (pressedUpAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y + 64f))
                        {
                            owner.Y += 64f;
                            owner.yI = 160f;
                        }
                        else if (pressedUpAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y + 72f))
                        {
                            owner.Y += 72f;
                            owner.yI = 160f;
                        }
                        else if (pressedDownAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y - 32f))
                        {
                            owner.Y -= 32f;
                        }
                        else if (pressedDownAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y - 48f))
                        {
                            owner.Y -= 48f;
                        }
                        else if (pressedDownAtStartOfTeleport && !Map.IsBlockSolid(owner.X, owner.Y - 63f))
                        {
                            owner.Y -= 63f;
                        }
                        else if (Physics.Raycast(new Vector3(owner.X, owner.Y + headHeight - 2f, 0f), new Vector3((float)teleportDirection, 0f, 0f), out raycastHit2,
                                     32f + halfWidth, groundLayer) || Physics.Raycast(new Vector3(owner.X, owner.Y + 2f, 0f), new Vector3((float)teleportDirection, 0f, 0f),
                                     out raycastHit2, 32f + halfWidth, groundLayer))
                        {
                            if (!Map.IsBlockSolid(owner.X + (float)(teleportDirection * 48), owner.Y + 2f))
                            {
                                owner.X += (float)(teleportDirection * 48);
                            }
                            else if (!Map.IsBlockSolid(owner.X + (float)(teleportDirection * 32), owner.Y + 2f))
                            {
                                owner.X += (float)(teleportDirection * 32);
                            }
                            else
                            {
                                owner.X = raycastHit2.point.x - ((float)teleportDirection * halfWidth);
                            }
                        }
                        else
                        {
                            owner.X += (float)(teleportDirection * 32);
                        }
                        owner.xI = 0f;
                    }
                    teleported = true;
                    _lastTeleportTime = Time.time;
                    owner.dashing = false;
                    sound.PlaySoundEffectAt(attack3Sounds, 0.14f, owner.transform.position, 0.9f + owner.pitchShiftAmount, true, false, false, 0f);
                    if (teleportTargetEnemy != null)
                    {
                        owner.SetFieldValue("holdStillTime", 0.2f);
                    }
                    teleportFrame = 1;
                    AnimateMelee();
                }
                else
                {
                    int num = teleportInColumn + Mathf.Clamp(teleportFrame, 0, teleportInFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel((float)(num * hero.SpritePixelWidth), (float)(teleportRow * hero.SpritePixelHeight));
                }
                return;
            }
            if (teleporting)
            {
                hero.DeactivateGun();
                hero.SetSpriteOffset(0f, 0f);
                hero.RollingFrames = 0;
                hero.FrameRate = teleportOutFrameRate;
                if (teleportFrame != 5)
                {
                    int num2 = teleportOutColumn - Mathf.Clamp(teleportFrame - 1, 0, teleportOutFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel((float)(num2 * hero.SpritePixelWidth), (float)(teleportRow * hero.SpritePixelHeight));
                    return;
                }
                if (teleportTargetEnemy == null)
                {
                    hero.DoingMelee = false;
                    hero.WasHighFive = true;
                    teleporting = false;
                    owner.invulnerable = false;
                    return;
                }
                owner.ForceFaceDirection(-teleportDirection);
                owner.right = false;
                owner.left = false;
                hero.MeleeChosenUnit = null;
                hero.ShowHighFiveAfterMeleeTimer = 0f;
                hero.JumpTime = 0f;
                hero.DeactivateGun();
                hero.SetMeleeType();
                hero.MeleeHasHit = false;
                // The game's teleport-out recurses without end when the stab starts or is canceled with the melee flag clear, so it starts once.
                if (!startingStab && (!hero.DoingMelee || owner.frame > 3))
                {
                    owner.frame = 0;
                    owner.counter = -0.05f;
                    startingStab = true;
                    AnimateMelee();
                    startingStab = false;
                }
                else if (hero.DoingMelee)
                {
                    hero.MeleeFollowUp = true;
                }
                hero.ClaimMelee();
                hero.DoingMelee = true;
                hero.MeleeFollowUp = false;
                hero.DashingMelee = false;
                owner.SetFieldValue("standingMelee", true);
                owner.SetFieldValue("holdStillTime", 0.24f);
                owner.frame = 2;
                owner.xI = (float)(-(float)teleportDirection * 50);
            }
            hero.AnimateMeleeCommon();
            int knifeColumn = animationColumn + Mathf.Clamp(owner.frame, 0, animationFrameCount - 1);
            if (owner.frame < 4)
            {
                hero.FrameRate = knifeEarlyFrameRate;
            }
            else
            {
                hero.FrameRate = knifeLateFrameRate;
            }
            hero.Sprite.SetLowerLeftPixel((float)(knifeColumn * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
            if (owner.frame == 3)
            {
                owner.counter -= 0.045f;
            }
            int stabHitFrame = hitFrame;
            if (owner.actionState == ActionState.Jumping)
            {
                stabHitFrame = jumpingHitFrame;
            }
            bool onHitFrame = owner.frame == stabHitFrame;
            if (onHitFrame || (owner.frame > stabHitFrame && !hero.MeleeHasHit))
            {
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, owner.X + (float)(owner.Direction * 4), owner.Y, 0f, 0f, 6f, owner.playerNum, out flag, null);
                hero.KickDoors(24f);
                if (Map.HitClosestUnit(owner, owner.playerNum, damage, parsedDamageType, hitRangeX, hitRangeY, owner.X + (owner.transform.localScale.x * hitOffsetX),
                        owner.Y + hitOffsetY, owner.transform.localScale.x * knockbackX, knockbackY, false, false, owner.IsMine, false, true))
                {
                    sound.PlaySoundEffectAt(meleeHitSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                    hero.MeleeHasHit = true;
                }
                else if (onHitFrame)
                {
                    sound.PlaySoundEffectAt(missSounds, 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                }
                hero.MeleeChosenUnit = null;
                if (hitTerrain && onHitFrame && TryMeleeTerrain(0, terrainDamage))
                {
                    hero.MeleeHasHit = true;
                }
            }
            if (owner.frame == 8)
            {
                owner.counter -= 0.033f;
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = 0;
                hero.CancelMelee();
            }
            if (teleportStab)
            {
                owner.counter = 0f;
                hero.FrameRate = teleportOutFrameRate;
                teleporting = false;
                owner.invulnerable = false;
                teleportTargetEnemy = null;
            }
        }

        public override void RunMeleeMovement()
        {
            if (!teleporting || teleported)
            {
                hero.ApplyFallingGravity();
            }
            if (owner.yI < owner.maxFallSpeed)
            {
                owner.yI = owner.maxFallSpeed;
            }
            owner.xI *= 1f - (hero.DeltaTime * 25f);
        }

        public override bool HandleChangeFrame()
        {
            if (owner.health > 0 && teleporting && !startingStab)
            {
                AnimateMelee();
                return false;
            }
            return base.HandleChangeFrame();
        }

        public override void HandleAfterIncreaseFrame()
        {
            if (teleporting)
            {
                teleportFrame++;
            }
        }

        public override bool HandlePressHighFiveMelee(ref bool forceHighFive)
        {
            return meleeDelay <= 0f || owner.IsOnGround();
        }

        public override bool HandleFindNearbyMook()
        {
            return false;
        }

        public override void HandleAfterDeath(float xI, float yI, DamageObject damage)
        {
            teleporting = false;
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            if ((damageType == DamageType.Melee || damageType == DamageType.Knifed) && IsAttacking())
            {
                return false;
            }
            if (Time.time - _lastTeleportTime < 0.25f)
            {
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleIsInStealthMode(ref bool result)
        {
            if (teleporting)
            {
                result = true;
                return false;
            }
            return base.HandleIsInStealthMode(ref result);
        }

        public override void HandleAfterLand()
        {
            if (meleeDelay > 0f)
            {
                meleeDelay = 0f;
            }
        }

        public override bool HandleCanInseminate(ref bool result)
        {
            if (IsAttacking())
            {
                result = false;
                return false;
            }
            return base.HandleCanInseminate(ref result);
        }

        public override bool HandleApplyFallingGravity()
        {
            if (teleporting && !teleported)
            {
                return false;
            }
            return base.HandleApplyFallingGravity();
        }

        private bool IsAttacking()
        {
            return teleporting || (hero.DoingMelee && owner.frame < 6);
        }
    }
}
