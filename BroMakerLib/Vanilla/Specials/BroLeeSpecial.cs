using System.Collections.Generic;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using HarmonyLib;
using Newtonsoft.Json;
using Rogueforce;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>
    /// Bro Lee's slow-motion martial-arts chain. Its strikes take their own sprite and frame-rate fields and always hide the gun, so `animationRow`, `animationColumn`,
    /// `animationFrameCount`, `frameRate`, `triggerFrame` and `deactivateGun` have no effect, and `instantUse` has none either. `blockMovement` stops the strikes' own jumps
    /// but not the forward strike's lunge or the homing toward the target.
    /// </summary>
    [SpecialPreset("BroLee")]
    public class BroLeeSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BroLee;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BroLee sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BroLee;
            if (sourceBro == null)
            {
                return;
            }
            if (special4Sounds == null)
            {
                special4Sounds = sourceBro.soundHolder.special4Sounds.CloneArray();
            }
            if (special2Sounds == null)
            {
                special2Sounds = sourceBro.soundHolder.special2Sounds.CloneArray();
            }
            if (attack3Sounds == null)
            {
                attack3Sounds = sourceBro.soundHolder.attack3Sounds.CloneArray();
            }
            if (attack2Sounds == null)
            {
                attack2Sounds = sourceBro.soundHolder.attack2Sounds.CloneArray();
            }
            if (sliceVolume < 0f)
            {
                sliceVolume = sourceBro.sliceVolume;
            }
            if (wallHitVolume < 0f)
            {
                wallHitVolume = sourceBro.wallHitVolume;
            }
            if (shrapnelSpark == null)
            {
                shrapnelSpark = sourceBro.shrapnelSpark;
            }
            if (hitPuff == null)
            {
                hitPuff = sourceBro.hitPuff;
            }
            originalFaderSpritePrefab = owner.faderSpritePrefab;
            if (owner.faderSpritePrefab == null)
            {
                faderSpritePrefabOverridden = true;
                owner.faderSpritePrefab = sourceBro.faderSpritePrefab;
            }
        }

        /// <summary>Number of strikes the chain makes at most, ending sooner when a strike misses.</summary>
        public int maxHits = 15;

        public int enemySwordDamage = 5;
        public int groundSwordDamage = 5;

        /// <summary>Volume of the special activation sound.</summary>
        public float specialSoundVolume = 0.7f;

        /// <summary>Volume of the special intro vocal sound.</summary>
        public float special4SoundVolume = 0.5f;

        /// <summary>Volume of the per-swing sword sounds and of the shout.</summary>
        public float attackSoundVolume = 0.6f;

        /// <summary>Volume of the slice impact sound, where a negative value takes `BroLee`'s prefab value.</summary>
        public float sliceVolume = -1f;

        /// <summary>Volume of the terrain hit sound, where a negative value takes `BroLee`'s prefab value.</summary>
        public float wallHitVolume = -1f;

        public AudioClip[] special4Sounds;
        public AudioClip[] special2Sounds;
        public AudioClip[] attack2Sounds;
        public AudioClip[] attack3Sounds;
        public int attackForwardsStrikeFrame = 2;
        public int attackUpwardsStrikeFrame = 2;
        public int attackDownwardsStrikeFrame = 3;

        /// <summary>First of the two sprite sheet rows the forward strike alternates between.</summary>
        public int attackForwardsRow = 8;

        /// <summary>Sprite sheet row of the upward strike.</summary>
        public int attackUpwardsRow = 10;

        /// <summary>Sprite sheet row of the downward strike.</summary>
        public int attackDownwardsRow = 11;

        /// <summary>Seconds per frame of each strike outside its wind-up and the downward strike's recovery.</summary>
        public float attackFrameRate = 0.045f;

        /// <summary>Seconds per frame before an upward or downward strike lands.</summary>
        public float attackWindUpFrameRate = 0.0667f;

        /// <summary>Seconds per frame of the downward strike's recovery.</summary>
        public float attackDownwardsRecoverFrameRate = 0.066f;

        /// <summary>Sprite sheet column of the first forward or upward strike frame during the special.</summary>
        public int specialAttackColumn = 0;

        /// <summary>Sprite sheet column of the first strike frame outside the special and of every downward strike.</summary>
        public int attackColumn = 24;

        /// <summary>
        /// Number of sprite sheet columns each strike steps through, holding the last for the rest of the strike, which lasts at most 8 frames forward, 10 upward and 9 downward,
        /// except that an upward strike ending the special's chain draws its ninth and tenth frames, when it reaches them, counting from `attackColumn` instead of
        /// `specialAttackColumn`.
        /// </summary>
        public int attackFrameCount = 8;

        /// <summary>Radius of the search for the enemy to home toward, centered that far ahead in the held or facing direction.</summary>
        public float targetRange = 64f;

        [JsonIgnore] private Shrapnel shrapnelSpark;
        [JsonIgnore] private FlickerFader hitPuff;

        [JsonIgnore] private int specialHitsLeft;
        [JsonIgnore] private Unit specialTargetUnit;
        [JsonIgnore] private bool attackForwards;
        [JsonIgnore] private bool attackUpwards;
        [JsonIgnore] private bool attackDownwards;
        [JsonIgnore] private bool hasAttackedForwards;
        [JsonIgnore] private bool hasAttackedUpwards;
        [JsonIgnore] private bool hasAttackedDownwards;
        [JsonIgnore] private int attackFrames;
        [JsonIgnore] private int attackSpriteRow;
        [JsonIgnore] private bool hasHitThisAttack;
        [JsonIgnore] private bool hasHitWithWall;
        [JsonIgnore] private bool hasHitWithSlice;
        [JsonIgnore] private bool attackHasHit;
        [JsonIgnore] private bool startNewAttack;
        [JsonIgnore] private float postAttackHitPauseTime;
        [JsonIgnore] private bool ignoreTimescale;
        [JsonIgnore] private float faderTrailDelay;
        [JsonIgnore] private float lastBroceLeeSoundTime;
        [JsonIgnore] private float lastAttackingTime;
        [JsonIgnore] private List<Unit> alreadyHit = new List<Unit>();
        [JsonIgnore] private SpriteSM originalFaderSpritePrefab;
        [JsonIgnore] private bool faderSpritePrefabOverridden;
        [JsonIgnore] private BrocSnipes brocSnipesOwner;
        [JsonIgnore] private bool ownerIsBroLee;
        [JsonIgnore] private bool ownAttackBoostRecorded;
        [JsonIgnore] private float ownAttackXIBoost;
        [JsonIgnore] private float ownAttackYIBoost;

        private bool HasAttackedForwards
        {
            get
            {
                return brocSnipesOwner != null ? brocSnipesOwner.hasAttackedForwards : hasAttackedForwards;
            }
            set
            {
                if (brocSnipesOwner != null)
                {
                    brocSnipesOwner.hasAttackedForwards = value;
                }
                else
                {
                    hasAttackedForwards = value;
                }
            }
        }

        private bool HasAttackedUpwards
        {
            get
            {
                return brocSnipesOwner != null ? brocSnipesOwner.hasAttackedUpwards : hasAttackedUpwards;
            }
            set
            {
                if (brocSnipesOwner != null)
                {
                    brocSnipesOwner.hasAttackedUpwards = value;
                }
                else
                {
                    hasAttackedUpwards = value;
                }
            }
        }

        private bool HasAttackedDownwards
        {
            get
            {
                return brocSnipesOwner != null ? brocSnipesOwner.hasAttackedDownwards : hasAttackedDownwards;
            }
            set
            {
                if (brocSnipesOwner != null)
                {
                    brocSnipesOwner.hasAttackedDownwards = value;
                }
                else
                {
                    hasAttackedDownwards = value;
                }
            }
        }

        private static AccessTools.FieldRef<BrocSnipes, bool> hasHitWithSliceRef;
        private static AccessTools.FieldRef<BrocSnipes, bool> hasHitWithWallRef;
        private static AccessTools.FieldRef<BrocSnipes, bool> attackHasHitRef;
        private static AccessTools.FieldRef<BroLee, int> attackSpriteRowRef;
        private static AccessTools.FieldRef<BroLee, float> lastBroceLeeSoundTimeRef;
        private static AccessTools.FieldRef<BroLee, float> postAttackHitPauseTimeRef;

        private bool HasHitWithSlice
        {
            get
            {
                return ownerIsBroLee ? hasHitWithSliceRef(brocSnipesOwner) : hasHitWithSlice;
            }
            set
            {
                if (ownerIsBroLee)
                {
                    hasHitWithSliceRef(brocSnipesOwner) = value;
                }
                else
                {
                    hasHitWithSlice = value;
                }
            }
        }

        private bool HasHitWithWall
        {
            get
            {
                return ownerIsBroLee ? hasHitWithWallRef(brocSnipesOwner) : hasHitWithWall;
            }
            set
            {
                if (ownerIsBroLee)
                {
                    hasHitWithWallRef(brocSnipesOwner) = value;
                }
                else
                {
                    hasHitWithWall = value;
                }
            }
        }

        private bool AttackHasHit
        {
            get
            {
                return ownerIsBroLee ? attackHasHitRef(brocSnipesOwner) : attackHasHit;
            }
            set
            {
                if (ownerIsBroLee)
                {
                    attackHasHitRef(brocSnipesOwner) = value;
                }
                else
                {
                    attackHasHit = value;
                }
            }
        }

        private int AttackSpriteRow
        {
            get
            {
                return ownerIsBroLee ? attackSpriteRowRef((BroLee)owner) : attackSpriteRow;
            }
            set
            {
                if (ownerIsBroLee)
                {
                    attackSpriteRowRef((BroLee)owner) = value;
                }
                else
                {
                    attackSpriteRow = value;
                }
            }
        }

        private float PostAttackHitPauseTime
        {
            get
            {
                return ownerIsBroLee ? postAttackHitPauseTimeRef((BroLee)owner) : postAttackHitPauseTime;
            }
            set
            {
                if (ownerIsBroLee)
                {
                    postAttackHitPauseTimeRef((BroLee)owner) = value;
                }
                else
                {
                    postAttackHitPauseTime = value;
                }
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            brocSnipesOwner = owner as BrocSnipes;
            ownerIsBroLee = owner is BroLee;
            if (ownerIsBroLee)
            {
                if (postAttackHitPauseTimeRef == null)
                {
                    hasHitWithSliceRef = AccessTools.FieldRefAccess<BrocSnipes, bool>("hasHitWithSlice");
                    hasHitWithWallRef = AccessTools.FieldRefAccess<BrocSnipes, bool>("hasHitWithWall");
                    attackHasHitRef = AccessTools.FieldRefAccess<BrocSnipes, bool>("attackHasHit");
                    attackSpriteRowRef = AccessTools.FieldRefAccess<BroLee, int>("attackSpriteRow");
                    lastBroceLeeSoundTimeRef = AccessTools.FieldRefAccess<BroLee, float>("lastBroceLeeSoundTime");
                    postAttackHitPauseTimeRef = AccessTools.FieldRefAccess<BroLee, float>("postAttackHitPauseTime");
                }
                alreadyHit = owner.GetFieldValue<List<Unit>>("alreadyHit");
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (faderSpritePrefabOverridden && owner != null)
            {
                owner.faderSpritePrefab = originalFaderSpritePrefab;
                faderSpritePrefabOverridden = false;
            }
            if (ownAttackBoostRecorded && owner != null)
            {
                owner.specialAttackXIBoost = ownAttackXIBoost;
                owner.specialAttackYIBoost = ownAttackYIBoost;
                ownAttackBoostRecorded = false;
            }
        }

        public override void PressSpecial()
        {
            if (!owner.hasBeenCoverInAcid && owner.health > 0 && owner.SpecialAmmo > 0 && !hero.UsingSpecial)
            {
                if (owner.actionState == ActionState.ClimbingLadder)
                {
                    owner.actionState = ActionState.Jumping;
                }
                if (!hero.DoingMelee)
                {
                    hero.UsingSpecial = true;
                    owner.frame = 0;
                    // Bro Lee's prefab lets him turn during his special, so no host locks the facing to the press.
                    hero.PressSpecialFacingDirection = 0;
                }
                specialHitsLeft = maxHits;
                owner.SpecialAmmo--;
                UseSpecial();
                Sound.GetInstance().PlaySoundEffectAt(special4Sounds, special4SoundVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                Sound.GetInstance().PlaySoundEffectAt(specialAttackSounds, specialSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
            }
        }

        public override void UseSpecial()
        {
            if (specialHitsLeft > 0)
            {
                if (!owner.up && !owner.down && !owner.left && !owner.right)
                {
                    if (owner.transform.localScale.x > 0f)
                    {
                        owner.right = true;
                    }
                    else
                    {
                        owner.left = true;
                    }
                }
                List<Unit> units;
                if (owner.up)
                {
                    units = Map.GetUnitsInRange((int)targetRange, X, Y + targetRange, false);
                }
                else if (owner.down)
                {
                    units = Map.GetUnitsInRange((int)targetRange, X, Y - targetRange, false);
                }
                else if (owner.right)
                {
                    units = Map.GetUnitsInRange((int)targetRange, X + targetRange, Y, false);
                }
                else
                {
                    units = Map.GetUnitsInRange((int)targetRange, X - targetRange, Y, false);
                }

                specialTargetUnit = null;
                float closestDist = float.MaxValue;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i].playerNum < 0)
                    {
                        float dist = Vector2.Distance(new Vector2(X, Y), new Vector2(units[i].X, units[i].Y));
                        if (dist < closestDist)
                        {
                            specialTargetUnit = units[i];
                            closestDist = dist;
                        }
                    }
                }
                attackForwards = false;
                attackUpwards = false;
                attackDownwards = false;
                if (brocSnipesOwner != null)
                {
                    brocSnipesOwner.attackForwards = false;
                    brocSnipesOwner.attackUpwards = false;
                    brocSnipesOwner.attackDownwards = false;
                }
                HasAttackedForwards = false;
                HasAttackedUpwards = false;
                HasAttackedDownwards = false;
                StartAttack();
                specialHitsLeft--;
            }
            else
            {
                hero.UsingSpecial = false;
            }
        }

        public override void HandleAfterIncreaseFrame()
        {
            if (attackUpwards || attackDownwards || attackForwards)
            {
                attackFrames++;
            }
        }

        public override bool HandleChangeFrame()
        {
            if (owner.health <= 0 || hero.ChimneyFlip)
            {
                return base.HandleChangeFrame();
            }
            if (attackUpwards)
            {
                AnimateAttackUpwards();
                return false;
            }
            if (attackDownwards)
            {
                AnimateAttackDownwards();
                return false;
            }
            if (attackForwards)
            {
                AnimateAttackForwards();
                return false;
            }
            return base.HandleChangeFrame();
        }

        public override void AnimateSpecial()
        {
            if (attackDownwards)
            {
                AnimateAttackDownwards();
            }
            else if (attackUpwards)
            {
                AnimateAttackUpwards();
            }
            else if (attackForwards)
            {
                AnimateAttackForwards();
            }
        }

        private void ClearCurrentAttackVariables()
        {
            alreadyHit.Clear();
            HasHitWithSlice = false;
            AttackHasHit = false;
            HasHitWithWall = false;
            if (brocSnipesOwner != null && !ownerIsBroLee)
            {
                brocSnipesOwner.CallMethod("ClearCurrentAttackVariables");
            }
        }

        private void ClearHasAttackedFlags()
        {
            HasAttackedDownwards = false;
            HasAttackedUpwards = false;
            HasAttackedForwards = false;
        }

        private void StartAttack()
        {
            startNewAttack = false;
            HasHitWithWall = false;
            HasHitWithSlice = false;
            if (brocSnipesOwner != null)
            {
                brocSnipesOwner.SetFieldValue("startNewAttack", false);
                brocSnipesOwner.SetFieldValue("hasPlayedAttackHitSound", false);
                if (!ownerIsBroLee)
                {
                    brocSnipesOwner.SetFieldValue("hasHitWithWall", false);
                    brocSnipesOwner.SetFieldValue("hasHitWithSlice", false);
                }
            }
            if (hero.UsingSpecial)
            {
                ignoreTimescale = true;
            }
            hero.AirdashTime = 0f;
            if (Y < owner.groundHeight + 1f)
            {
                hero.StopAirDashing();
                ClearHasAttackedFlags();
            }

            if (attackForwards || attackDownwards || attackUpwards)
            {
                startNewAttack = true;
            }
            else
            {
                bool strike = (owner.up && !HasAttackedUpwards) || (owner.down && !HasAttackedDownwards) || ((owner.left || owner.right) && !HasAttackedForwards);
                if (!strike)
                {
                    if (brocSnipesOwner != null)
                    {
                        brocSnipesOwner.groundSwordDamage = 2;
                    }
                    ClearCurrentAttackVariables();
                    hero.UseFire();
                }
                hero.AvatarGunFireTime = hero.UsingSpecial ? 0.5f : 0.1f;
                HeroController.SetAvatarFireFrame(PlayerNum, Random.Range(5, 8));
                if (owner.player != null)
                {
                    owner.player.CallMethod("SetRumble", owner.rumbleAmountPerShot);
                }
                if (strike)
                {
                    if (Time.time - (ownerIsBroLee ? lastBroceLeeSoundTimeRef((BroLee)owner) : lastBroceLeeSoundTime) > 0.3f || hero.UsingSpecial)
                    {
                        if (ownerIsBroLee)
                        {
                            lastBroceLeeSoundTimeRef((BroLee)owner) = Time.time;
                        }
                        else
                        {
                            lastBroceLeeSoundTime = Time.time;
                        }
                        Sound.GetInstance().PlaySoundEffectAt(attack3Sounds, attackSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                    }
                    if (owner.up && !HasAttackedUpwards)
                    {
                        if (owner.actionState == ActionState.ClimbingLadder)
                        {
                            owner.actionState = ActionState.Jumping;
                        }
                        StopAttack();
                        if (owner.yI > 50f)
                        {
                            owner.yI = 50f;
                        }
                        hero.JumpTime = 0f;
                        HasAttackedUpwards = true;
                        attackFrames = 0;
                        attackUpwards = true;
                        hero.ChangeFrame();
                        ClearCurrentAttackVariables();
                        hero.AirdashDirection = DirectionEnum.Up;
                    }
                    else if (owner.down && !HasAttackedDownwards)
                    {
                        owner.actionState = ActionState.Jumping;
                        StopAttack();
                        if (hero.UsingSpecial)
                        {
                            owner.yI = -100f;
                            owner.xI = 0f;
                        }
                        else
                        {
                            owner.yI = 150f;
                            owner.xI = owner.transform.localScale.x * 80f;
                        }
                        HasAttackedDownwards = true;
                        attackFrames = 0;
                        attackDownwards = true;
                        hero.JumpTime = 0f;
                        hero.ChangeFrame();
                        ClearCurrentAttackVariables();
                        hero.AirdashDirection = DirectionEnum.Down;
                    }
                    else if (owner.left && !HasAttackedForwards)
                    {
                        AttackSpriteRow = (AttackSpriteRow + 1) % 2;
                        if (owner.actionState == ActionState.ClimbingLadder)
                        {
                            owner.actionState = ActionState.Jumping;
                        }
                        StopAttack();
                        owner.xIAttackExtra = -200f;
                        PostAttackHitPauseTime = 0f;
                        HasAttackedForwards = true;
                        attackFrames = 0;
                        owner.yI = 0f;
                        attackForwards = true;
                        hero.JumpTime = 0f;
                        hero.ChangeFrame();
                        CreateFaderTrailInstance();
                        ClearCurrentAttackVariables();
                        hero.AirdashDirection = DirectionEnum.Left;
                    }
                    else
                    {
                        AttackSpriteRow = (AttackSpriteRow + 1) % 2;
                        if (owner.actionState == ActionState.ClimbingLadder)
                        {
                            owner.actionState = ActionState.Jumping;
                        }
                        StopAttack();
                        owner.xIAttackExtra = 200f;
                        HasAttackedForwards = true;
                        PostAttackHitPauseTime = 0f;
                        attackFrames = 0;
                        owner.yI = 0f;
                        attackForwards = true;
                        hero.JumpTime = 0f;
                        hero.ChangeFrame();
                        CreateFaderTrailInstance();
                        ClearCurrentAttackVariables();
                        hero.AirdashDirection = DirectionEnum.Right;
                    }
                }
            }
        }

        private void StopAttack()
        {
            hasHitThisAttack = false;
            bool wasUsing = hero.UsingSpecial;
            attackForwards = false;
            attackUpwards = false;
            attackDownwards = false;
            attackFrames = 0;
            if (brocSnipesOwner != null)
            {
                if (ownerIsBroLee)
                {
                    brocSnipesOwner.SetFieldValue("hasHitThisAttack", false);
                }
                brocSnipesOwner.attackForwards = false;
                brocSnipesOwner.attackUpwards = false;
                brocSnipesOwner.attackDownwards = false;
                brocSnipesOwner.SetFieldValue("attackFrames", 0);
            }
            owner.frame = 0;
            owner.xIAttackExtra = 0f;
            hero.UsingSpecial = false;
            if (Y > owner.groundHeight + 1f)
            {
                owner.actionState = ActionState.Jumping;
            }
            else if (owner.right || owner.left)
            {
                owner.actionState = ActionState.Running;
            }
            else
            {
                owner.actionState = ActionState.Idle;
            }
            if (startNewAttack)
            {
                startNewAttack = false;
                if (wasUsing || ownerIsBroLee)
                {
                    StartAttack();
                }
            }
            if (Y < owner.groundHeight + 1f)
            {
                hero.StopAirDashing();
                ClearHasAttackedFlags();
            }
            hero.UsingSpecial = wasUsing;
        }

        private void DeflectProjectiles()
        {
            if (Map.DeflectProjectiles(owner, PlayerNum, 10f, X + (Direction * 6f), Y + 6f, Direction * 200f, true))
            {
                if (!HasHitWithWall)
                {
                    PlayWallSound();
                }
                HasHitWithWall = true;
                AttackHasHit = true;
            }
        }

        private void PlayWallSound()
        {
            sound.PlaySoundEffectAt(attack2Sounds, wallHitVolume, owner.transform.position, 1f, true, false, false, 0f);
        }

        private void AnimateAttackForwards()
        {
            hero.DeactivateGun();
            hero.FrameRate = attackFrameRate;
            if (attackFrames < attackForwardsStrikeFrame + 1)
            {
                CreateFaderTrailInstance();
            }
            if (attackFrames == 8)
            {
                if (!hasHitThisAttack)
                {
                    hero.UsingSpecial = false;
                }
                if (hero.UsingSpecial)
                {
                    UseSpecial();
                }
                else if (startNewAttack)
                {
                    startNewAttack = false;
                    StartAttack();
                }
            }
            if (attackFrames == attackForwardsStrikeFrame)
            {
                FireWeaponGround(X + (Direction * 9f), Y + 6f, new Vector3(Direction, 0f, 0f), 8f, Direction * 180f, 80f);
                Sound.GetInstance().PlaySoundEffectAt(attackSounds, attackSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            if (attackFrames == attackForwardsStrikeFrame + 1)
            {
                owner.xIAttackExtra = 0f;
            }
            if (attackFrames >= 8)
            {
                StopAttack();
            }
            else
            {
                int col = (hero.UsingSpecial ? specialAttackColumn : attackColumn) + Mathf.Clamp(attackFrames, 0, attackFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, (attackForwardsRow + AttackSpriteRow) * hero.SpritePixelHeight);
            }
        }

        private void AnimateAttackUpwards()
        {
            hero.DeactivateGun();
            if (attackFrames < attackUpwardsStrikeFrame)
            {
                hero.FrameRate = attackWindUpFrameRate;
            }
            else
            {
                hero.FrameRate = attackFrameRate;
            }

            if (attackFrames == attackUpwardsStrikeFrame)
            {
                owner.xI = Direction * 50f;
                owner.yI = 240f;
                Sound.GetInstance().PlaySoundEffectAt(attackSounds, attackSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            if (attackFrames < attackUpwardsStrikeFrame + 2)
            {
                CreateFaderTrailInstance();
            }
            if (startNewAttack && attackFrames == attackUpwardsStrikeFrame + 1)
            {
                startNewAttack = false;
                StartAttack();
            }
            if (hasHitThisAttack && attackFrames == 6)
            {
                owner.xIAttackExtra = 0f;
                PostAttackHitPauseTime = 0.25f;
                owner.xI = 0f;
                owner.yI = 0f;
            }
            if (attackFrames == 8 && hero.UsingSpecial)
            {
                if (!hasHitThisAttack)
                {
                    hero.UsingSpecial = false;
                }
                if (hero.UsingSpecial)
                {
                    UseSpecial();
                }
            }
            if (attackFrames >= 10 || (attackFrames == 8 && startNewAttack))
            {
                StopAttack();
                hero.ChangeFrame();
            }
            else
            {
                int col = (hero.UsingSpecial ? specialAttackColumn : attackColumn) + Mathf.Clamp(attackFrames, 0, attackFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, attackUpwardsRow * hero.SpritePixelHeight);
            }
        }

        private void AnimateAttackDownwards()
        {
            hero.DeactivateGun();
            if (attackFrames < attackDownwardsStrikeFrame)
            {
                hero.FrameRate = attackWindUpFrameRate;
            }
            else if (attackFrames <= 5)
            {
                hero.FrameRate = attackFrameRate;
            }
            else
            {
                hero.FrameRate = attackDownwardsRecoverFrameRate;
            }

            if (attackFrames < attackDownwardsStrikeFrame + 2)
            {
                CreateFaderTrailInstance();
            }
            if (startNewAttack && attackFrames == attackDownwardsStrikeFrame + 1)
            {
                startNewAttack = false;
                StartAttack();
            }
            if (attackFrames == attackDownwardsStrikeFrame)
            {
                if (!hero.UsingSpecial || !hasHitThisAttack)
                {
                    owner.yI = -250f;
                }
                owner.xI = Direction * 60f;
                Sound.GetInstance().PlaySoundEffectAt(attackSounds, attackSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            if (attackFrames >= 9 || (attackFrames == 6 && startNewAttack))
            {
                StopAttack();
                hero.ChangeFrame();
            }
            else
            {
                int col = attackColumn + Mathf.Clamp(attackFrames, 0, attackFrameCount - 1);
                hero.Sprite.SetLowerLeftPixel(col * hero.SpritePixelWidth, attackDownwardsRow * hero.SpritePixelHeight);
            }
            if (attackFrames == 7 && hero.UsingSpecial)
            {
                if (!hasHitThisAttack)
                {
                    hero.UsingSpecial = false;
                }
                if (hero.UsingSpecial)
                {
                    UseSpecial();
                }
            }
        }

        private void FireWeaponGround(float x, float y, Vector3 dir, float distance, float xSpeed, float ySpeed)
        {
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(x, y, 0f), dir, out hit, distance, hero.GroundLayer))
            {
                if (!HasHitWithWall)
                {
                    SortOfFollow.Shake(0.15f);
                    EffectsController.CreateShrapnel(shrapnelSpark, hit.point.x + (hit.normal.x * 3f), hit.point.y + (hit.normal.y * 3f), 4f, 30f, 3f, hit.normal.x * 60f,
                        hit.normal.y * 30f);
                    EffectsController.CreateEffect(hitPuff, hit.point.x + (hit.normal.x * 3f), hit.point.y + (hit.normal.y * 3f));
                }
                MapController.Damage_Networked(owner, hit.collider.gameObject, groundSwordDamage, DamageType.Blade, owner.xI, 0f, hit.point.x, hit.point.y);
                HasHitWithWall = true;
                AttackHasHit = true;
                PlayWallSound();
            }
        }

        private void CreateFaderTrailInstance()
        {
            if (owner.faderSpritePrefab == null)
            {
                return;
            }
            FaderSprite component = owner.faderSpritePrefab.GetComponent<FaderSprite>();
            if (component == null)
            {
                return;
            }
            FaderSprite fader = EffectsController.InstantiateEffect(component, owner.transform.position, owner.transform.rotation) as FaderSprite;
            if (fader != null)
            {
                fader.transform.localScale = owner.transform.localScale;
                fader.SetMaterial(owner.GetComponent<Renderer>().material, hero.Sprite.lowerLeftPixel, hero.Sprite.pixelDimensions, hero.Sprite.offset);
                fader.fadeM = 0.15f;
                fader.maxLife = 0.15f;
                fader.moveForwards = true;
            }
        }

        public override bool HandleAirDashDown()
        {
            ClearHasAttackedFlags();
            return base.HandleAirDashDown();
        }

        public override void HandleAfterAirDashUp()
        {
            ClearHasAttackedFlags();
        }

        public override bool HandleAirDashLeft()
        {
            ClearHasAttackedFlags();
            return base.HandleAirDashLeft();
        }

        public override bool HandleAirDashRight()
        {
            ClearHasAttackedFlags();
            return base.HandleAirDashRight();
        }

        public override bool HandleRunFiring()
        {
            // Abilities initialize before the bro's afterAwake and Start JSON blocks apply, so its own values are read on the first frame.
            if (!ownerIsBroLee && !ownAttackBoostRecorded)
            {
                ownAttackXIBoost = owner.specialAttackXIBoost;
                ownAttackYIBoost = owner.specialAttackYIBoost;
                ownAttackBoostRecorded = true;
            }
            owner.specialAttackXIBoost = ownAttackXIBoost;
            owner.specialAttackYIBoost = ownAttackYIBoost;
            if (owner.fire)
            {
                hero.RollingFrames = 0;
            }
            if (!attackUpwards && !attackForwards && !attackDownwards)
            {
                return !hero.UsingSpecial && base.HandleRunFiring();
            }
            if (hero.UsingSpecial)
            {
                MapController.DamageGround(owner, ValueOrchestrator.GetModifiedDamage(10, PlayerNum), DamageType.Bullet, 8f, X, Y + 4f, null, false);
            }
            if (!AttackHasHit && hero.UsingSpecial && specialTargetUnit != null)
            {
                float dx = specialTargetUnit.X - X;
                float dy = specialTargetUnit.Y - Y;
                float xBoost = ownAttackXIBoost, yBoost = ownAttackYIBoost;
                if (dx > 8f)
                {
                    xBoost = 128f;
                }
                if (dx < -8f)
                {
                    xBoost = -128f;
                }
                if (dy > 8f)
                {
                    yBoost = 128f;
                }
                if (dy < -8f)
                {
                    yBoost = -128f;
                }
                owner.specialAttackXIBoost = xBoost;
                owner.specialAttackYIBoost = yBoost;
            }
            if (!AttackHasHit)
            {
                if ((attackForwards && attackFrames >= attackForwardsStrikeFrame - 1) || (attackUpwards && attackFrames >= attackUpwardsStrikeFrame - 1) ||
                    (attackDownwards && attackFrames >= attackDownwardsStrikeFrame - 1))
                {
                    DeflectProjectiles();
                }
            }
            bool bumpTime = false;
            bool somersaultHitUnits = false;
            bool playSliceSound = false;
            if (attackForwards && attackFrames >= attackForwardsStrikeFrame && attackFrames <= 5)
            {
                lastAttackingTime = Time.time;
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                if (Map.HitUnits(owner, PlayerNum, enemySwordDamage, 1, DamageType.Blade, 13f, X + (Direction * 7f), Y + 7f, Direction * 420f, 160f, true, true, true, alreadyHit,
                        false))
                {
                    if (!HasHitWithSlice)
                    {
                        playSliceSound = true;
                    }
                    HasHitWithSlice = true;
                    AttackHasHit = true;
                    HasAttackedDownwards = false;
                    HasAttackedUpwards = false;
                    HasAttackedForwards = false;
                    hasHitThisAttack = true;
                    bumpTime = true;
                    owner.xIAttackExtra = 0f;
                    PostAttackHitPauseTime = 0.2f;
                    if (hero.UsingSpecial)
                    {
                        HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
                    }
                    owner.xI = 0f;
                    owner.yI = 0f;
                    somersaultHitUnits = true;
                }
                if (!AttackHasHit)
                {
                    DeflectProjectiles();
                }
                if (!AttackHasHit)
                {
                    FireWeaponGround(X + (Direction * 3f), Y + 6f, new Vector3(Direction, 0f, 0f), 9f, Direction * 180f, 80f);
                    FireWeaponGround(X + (Direction * 3f), Y + 12f, new Vector3(Direction, 0f, 0f), 9f, Direction * 180f, 80f);
                }
            }
            if (attackUpwards && attackFrames >= attackUpwardsStrikeFrame && attackFrames <= 5)
            {
                lastAttackingTime = Time.time;
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                if (Map.HitUnits(owner, PlayerNum, enemySwordDamage, 1, DamageType.Blade, 13f, X + (Direction * 6f), Y + 12f, Direction * 80f, 1100f, true, true, true, alreadyHit,
                        false))
                {
                    if (!HasHitWithSlice)
                    {
                        playSliceSound = true;
                    }
                    HasHitWithSlice = true;
                    AttackHasHit = true;
                    HasAttackedDownwards = false;
                    HasAttackedForwards = false;
                    hasHitThisAttack = true;
                    bumpTime = true;
                    if (hero.UsingSpecial)
                    {
                        HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
                    }
                }
                if (!AttackHasHit)
                {
                    DeflectProjectiles();
                }
                if (!AttackHasHit)
                {
                    FireWeaponGround(X + (Direction * 3f), Y + 6f, new Vector3(Direction * 0.5f, 1f, 0f), 12f, Direction * 80f, 280f);
                    FireWeaponGround(X + (Direction * 3f), Y + 6f, new Vector3(Direction, 0.5f, 0f), 12f, Direction * 80f, 280f);
                }
            }
            if (attackDownwards && attackFrames >= attackDownwardsStrikeFrame && attackFrames <= 6)
            {
                lastAttackingTime = Time.time;
                bool flag;
                Map.DamageDoodads(3, DamageType.Knifed, X + (owner.Direction * 4f), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                if (Map.HitUnits(owner, PlayerNum, enemySwordDamage, 1, DamageType.Blade, 13f, X + (Direction * 6f), Y + 4f, Direction * 120f, 100f, true, true, true, alreadyHit,
                        false))
                {
                    if (!HasHitWithSlice)
                    {
                        playSliceSound = true;
                    }
                    HasHitWithSlice = true;
                    AttackHasHit = true;
                    HasAttackedForwards = false;
                    HasAttackedUpwards = false;
                    hasHitThisAttack = true;
                    owner.xIAttackExtra = 0f;
                    bumpTime = true;
                    PostAttackHitPauseTime = 0.25f;
                    owner.xI = 0f;
                    owner.yI = 0f;
                    if (hero.UsingSpecial)
                    {
                        HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
                    }
                }
                if (!AttackHasHit)
                {
                    DeflectProjectiles();
                }
                if (!AttackHasHit)
                {
                    FireWeaponGround(X + (Direction * 3f), Y + 6f, new Vector3(Direction * 0.4f, -1f, 0f), 14f, Direction * 80f, -180f);
                    FireWeaponGround(X + (Direction * 3f), Y + 6f, new Vector3(Direction * 0.8f, -0.2f, 0f), 12f, Direction * 80f, -180f);
                }
            }
            if (playSliceSound)
            {
                sound.PlaySoundEffectAt(special2Sounds, sliceVolume, owner.transform.position, 1f, true, false, false, 0f);
            }
            if (bumpTime)
            {
                if (hero.UsingSpecial)
                {
                    ignoreTimescale = false;
                    TimeController.StopTime(2f, 0.01f, 0f, false, false, true);
                }
                else
                {
                    TimeController.StopTime(0.025f, 0.1f, 0f, false, false, false);
                }
            }
            if (somersaultHitUnits)
            {
                for (int i = 0; i < alreadyHit.Count; i++)
                {
                    alreadyHit[i].BackSomersault(false);
                }
            }
            return false;
        }

        public override bool HandleApplyFallingGravity()
        {
            if (PostAttackHitPauseTime >= 0f || hero.UsingSpecial)
            {
                return false;
            }
            if (hero.ChimneyFlip || hero.IsInQuicksand)
            {
                return base.HandleApplyFallingGravity();
            }
            if (attackForwards && attackFrames <= attackForwardsStrikeFrame)
            {
                return false;
            }
            if (attackDownwards && attackFrames < attackDownwardsStrikeFrame)
            {
                owner.yI -= 1100f * hero.DeltaTime * 0.3f;
                return false;
            }
            if (attackUpwards && attackFrames >= attackUpwardsStrikeFrame)
            {
                owner.yI -= 1100f * hero.DeltaTime * 0.5f;
                return false;
            }
            return base.HandleApplyFallingGravity();
        }

        public override bool HandleJump(bool wallJump)
        {
            return !hero.UsingSpecial && !attackUpwards && attackFrames < attackUpwardsStrikeFrame && (!attackForwards || attackFrames > attackForwardsStrikeFrame);
        }

        public override bool HandleIsOverLadder()
        {
            return !attackDownwards && !attackForwards && !attackUpwards;
        }

        public override bool HandleRunMovement()
        {
            if (owner.health <= 0)
            {
                owner.xIAttackExtra = 0f;
            }
            return base.HandleRunMovement();
        }

        public override bool HandleStartFiring()
        {
            if (hero.UsingSpecial && !attackForwards && !attackUpwards && !attackDownwards)
            {
                StartAttack();
                return false;
            }
            startNewAttack = false;
            HasHitWithWall = false;
            HasHitWithSlice = false;
            if (hero.UsingSpecial)
            {
                ignoreTimescale = true;
            }
            if ((ownerIsBroLee || hero.UsingSpecial) && Y < owner.groundHeight + 1f)
            {
                hero.StopAirDashing();
                ClearHasAttackedFlags();
            }
            if ((attackForwards || attackUpwards || attackDownwards) && (ownerIsBroLee || hero.UsingSpecial))
            {
                hero.AirdashTime = 0f;
                if (ownerIsBroLee)
                {
                    brocSnipesOwner.SetFieldValue("hasPlayedAttackHitSound", false);
                }
                startNewAttack = true;
                return false;
            }
            return base.HandleStartFiring();
        }

        public override bool HandleDamage(int damage, DamageType damageType, float xI, float yI, int direction, MonoBehaviour damageSender, float hitX, float hitY)
        {
            bool comboAttacking = Time.time - lastAttackingTime < 0.0445f ||
                                  ((attackDownwards || attackForwards || attackUpwards) && attackFrames > 1 && attackFrames < attackForwardsStrikeFrame + 2);
            if ((damageType == DamageType.Drill || damageType == DamageType.Melee || damageType == DamageType.Knifed) && comboAttacking &&
                !(Mathf.Sign(owner.transform.localScale.x) == Mathf.Sign(xI) && damageType != DamageType.Drill))
            {
                return false;
            }
            return base.HandleDamage(damage, damageType, xI, yI, direction, damageSender, hitX, hitY);
        }

        public override bool HandleLand()
        {
            if (hero.UsingSpecial)
            {
                return false;
            }
            if (attackDownwards)
            {
                if (!AttackHasHit && attackFrames < 7)
                {
                    FireWeaponGround(X + (Direction * 16.5f), Y + 16.5f, Vector3.down, 18f + Mathf.Abs(owner.yI * hero.DeltaTime), Direction * 80f, 100f);
                }
                if (!AttackHasHit && attackFrames < 7)
                {
                    FireWeaponGround(X + (Direction * 5.5f), Y + 16.5f, Vector3.down, 18f + Mathf.Abs(owner.yI * hero.DeltaTime), Direction * 80f, 100f);
                }
                attackDownwards = false;
                attackFrames = 0;
            }
            return base.HandleLand();
        }

        public override bool HandleConstrainToFloor()
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleConstrainToWalls()
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleConstrainToCeiling()
        {
            return !hero.UsingSpecial;
        }

        public override bool HandleHitCeiling()
        {
            if (hero.UsingSpecial)
            {
                return false;
            }
            return base.HandleHitCeiling();
        }

        public override void HandleAfterHitCeiling()
        {
            if (hero.UsingSpecial)
            {
                return;
            }
            if (attackUpwards)
            {
                if (!AttackHasHit && attackFrames < 7)
                {
                    FireWeaponGround(X + (Direction * 16.5f), Y + 2f, Vector3.up, owner.headHeight + Mathf.Abs(owner.yI * hero.DeltaTime), Direction * 80f, 100f);
                }
                if (!AttackHasHit && attackFrames < 7)
                {
                    FireWeaponGround(X + (Direction * 4.5f), Y + 2f, Vector3.up, owner.headHeight + Mathf.Abs(owner.yI * hero.DeltaTime), Direction * 80f, 100f);
                }
                attackUpwards = false;
                attackFrames = 0;
            }
        }

        public override void Update()
        {
            if (!ownerIsBroLee)
            {
                postAttackHitPauseTime -= hero.DeltaTime;
            }
            if ((attackForwards || attackUpwards || attackDownwards) && owner.xIAttackExtra != 0f)
            {
                if (Time.timeScale > 0f)
                {
                    faderTrailDelay -= hero.DeltaTime / Time.timeScale;
                }
                if (faderTrailDelay < 0f)
                {
                    CreateFaderTrailInstance();
                    faderTrailDelay = 0.034f;
                }
            }
        }

        public override bool HandleSetDeltaTime()
        {
            if (hero.UsingSpecial)
            {
                SortOfFollow.instance.ignoreTimescale = false;
                hero.LastDeltaTime = hero.DeltaTime;
                if (!ignoreTimescale)
                {
                    SortOfFollow.instance.ignoreTimescale = true;
                }
                float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.0334f);
                // A mod's pause sets the time scale to 0 while bros still update.
                if (Time.timeScale <= 0f)
                {
                    hero.DeltaTime = 0f;
                }
                else if (!ignoreTimescale)
                {
                    hero.DeltaTime = ((dt / Time.timeScale) + dt) / 2f;
                }
                else
                {
                    hero.DeltaTime = dt / Time.timeScale;
                }
                return false;
            }
            return base.HandleSetDeltaTime();
        }

        private bool CanAddXSpeed()
        {
            return !attackDownwards && !attackUpwards && PostAttackHitPauseTime < 0f;
        }

        public override bool HandleAddSpeedLeft()
        {
            return CanAddXSpeed();
        }

        public override bool HandleAddSpeedRight()
        {
            return CanAddXSpeed();
        }

        public override void HandleAfterAddSpeedLeft()
        {
            if (attackForwards && attackFrames > 4 && owner.xI < -owner.speed * 0.5f)
            {
                owner.xI = -owner.speed * 0.5f;
            }
        }

        public override void HandleAfterAddSpeedRight()
        {
            if (attackForwards && attackFrames > 4 && owner.xI > owner.speed * 0.5f)
            {
                owner.xI = owner.speed * 0.5f;
            }
        }

        public override bool HandleRunAvatarFiring()
        {
            if (owner.health <= 0 || (!hero.UsingSpecial && !attackForwards && !attackUpwards && !attackDownwards))
            {
                return base.HandleRunAvatarFiring();
            }
            float avatarGunFireTime = hero.AvatarGunFireTime;
            float avatarAngryTime = hero.AvatarAngryTime;
            if (avatarGunFireTime > 0f)
            {
                avatarGunFireTime -= hero.DeltaTime * (hero.UsingSpecial ? Time.timeScale : 1f);
                hero.AvatarGunFireTime = avatarGunFireTime;
                if (avatarGunFireTime <= 0f)
                {
                    if (avatarAngryTime > 0f)
                    {
                        HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
                    }
                    else
                    {
                        HeroController.SetAvatarCalm(PlayerNum, owner.usePrimaryAvatar);
                    }
                }
            }
            if (owner.fire || hero.UsingSpecial)
            {
                if (!owner.wasFire && avatarGunFireTime <= 0f)
                {
                    HeroController.SetAvatarAngry(PlayerNum, owner.usePrimaryAvatar);
                }
                if (owner.fire)
                {
                    if (hero.GunFrame > 0 || attackFrames > 0)
                    {
                        hero.AvatarAngryTime = 0.1f;
                    }
                    else
                    {
                        hero.AvatarAngryTime = 0f;
                        HeroController.SetAvatarCalm(PlayerNum, owner.usePrimaryAvatar);
                    }
                }
            }
            else if (avatarAngryTime > 0f)
            {
                avatarAngryTime -= hero.DeltaTime;
                hero.AvatarAngryTime = avatarAngryTime;
                if (avatarAngryTime <= 0f)
                {
                    HeroController.SetAvatarCalm(PlayerNum, owner.usePrimaryAvatar);
                }
            }
            return false;
        }
    }
}
