using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.Vanilla.Specials;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Melees
{
    /// <summary>
    /// Ash Brolliams's chainsaw melee. `animationFrameCount`, `jumpingAnimationColumn`, `restartFrame` and `attackOnFollowUpFrames` have no effect, `jumpingAnimationRow` draws
    /// only a jumping chainsaw, and `hitFrameCounterDelay` pauses only the grounded chainsaw, on `loopStartFrame` as well as `hitFrame`. `knockbackX` and `knockbackY` apply
    /// only to the extra hit of a jumping chainsaw, which deals `Melee` damage whatever `damageType` is, the chainsaw's own hits dealing no knockback.
    /// </summary>
    [MeleePreset("AshBrolliams")]
    public class AshBrolliamsMelee : MeleeAbility
    {
        protected override HeroType SourceBroType => HeroType.AshBrolliams;
        public AudioClip chainsawSpin;
        public AudioClip chainsawWindDown;

        [JsonIgnore] private AudioSource ownedChainsawAudio;
        [JsonIgnore] private int initialDirection;
        [JsonIgnore] private int chainSawMeleeLoopCounter;
        [JsonIgnore] private float lastChainSawMeleeDamageTimeStamp;
        [JsonIgnore] private Unit chainSawMeleedUnit;
        [JsonIgnore] private bool ownerIsAsh;

        /// <summary>Damage dealt to doodads by each chainsaw tick.</summary>
        public int doodadDamage = 3;

        /// <summary>Extra reach added to the terrain raycast on each chainsaw damage tick.</summary>
        public int terrainReachOffset = 8;

        /// <summary>Door kick range while the chainsaw is running.</summary>
        public float kickDoorRange = 25f;

        /// <summary>Volume of `alternateMeleeHitSounds` when the extra hit of a jumping chainsaw strikes a unit, terrain hits playing them at 0.3.</summary>
        public float hitSoundVolume = 0.5f;

        /// <summary>
        /// First frame of the chainsaw hold loop, which runs through `hitFrame`, and the frame from which a jumping chainsaw tries its extra hit until it lands.
        /// </summary>
        public int loopStartFrame = 4;

        /// <summary>Chainsaw loops, counted from the last melee press, past which the animation jumps to the frame before `endFrame`.</summary>
        public int maxLoopCount = 4;

        /// <summary>Extra time subtracted from the frame counter on `hitFrame` during a jumping melee.</summary>
        public float jumpingHitFrameCounterDelay = 0.166f;

        /// <summary>Horizontal reach of the jumping chainsaw's hit box, which reaches twice as far vertically and is centered this far ahead of the bro.</summary>
        public float jumpingHitRange = 12f;

        /// <summary>Y offset from owner position for the jumping hit detection center.</summary>
        public float jumpingHitOffsetY = -4f;

        public AshBrolliamsMelee()
        {
            meleeType = BroBase.MeleeType.ChainSaw;
            customStart = true;
            punchMovement = true;
            animationColumn = 24;
            animationRow = 9;
            animationFrameCount = 8;
            jumpingAnimationRow = 10;
            hitFrame = 5;
            endFrame = 8;
            hitFrameCounterDelay = 0.0334f;
            damage = 4;
            damageType = "ChainsawImpale";
            hitRangeX = 22f;
            hitRangeY = 16f;
            hitOffsetX = 8f;
            hitOffsetY = 0f;
            knockbackX = 250f;
            knockbackY = 250f;
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            AshBrolliams sourceBro = HeroController.GetHeroPrefab(SourceBroType) as AshBrolliams;
            if (sourceBro == null)
            {
                return;
            }
            if (chainsawSpin == null)
            {
                chainsawSpin = sourceBro.chainsawSpin;
            }
            if (chainsawWindDown == null)
            {
                chainsawWindDown = sourceBro.chainsawWindDown;
            }
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);

            ownerIsAsh = owner is AshBrolliams;
        }

        public override void Cleanup()
        {
            if (ownedChainsawAudio != null)
            {
                Object.Destroy(ownedChainsawAudio);
            }
        }

        private AudioSource ChainsawAudio
        {
            get
            {
                AshBrolliamsSpecial ashSpecial = hero != null ? hero.SpecialAbility as AshBrolliamsSpecial : null;
                if (ashSpecial != null && ashSpecial.chainsawAudio != null)
                {
                    if (ownedChainsawAudio != null)
                    {
                        Object.Destroy(ownedChainsawAudio);
                        ownedChainsawAudio = null;
                    }
                    return ashSpecial.chainsawAudio;
                }
                if (ownedChainsawAudio == null && owner != null)
                {
                    ownedChainsawAudio = owner.gameObject.AddComponent<AudioSource>();
                    ownedChainsawAudio.rolloffMode = AudioRolloffMode.Linear;
                    ownedChainsawAudio.dopplerLevel = 0.1f;
                    ownedChainsawAudio.minDistance = 500f;
                    ownedChainsawAudio.volume = 0.4f;
                }
                return ownedChainsawAudio;
            }
        }

        public override void StartMelee()
        {
            if (ownerIsAsh && owner.GetFieldValue<bool>("onRampage"))
            {
                return;
            }
            if (!hero.DoingMelee)
            {
                owner.frame = 0;
                owner.counter = -0.05f;
                AnimateMelee();
            }
            else
            {
                hero.MeleeFollowUp = true;
            }
            initialDirection = owner.Direction;
            hero.StartMeleeCommon();
            hero.CancelMeleeOnChangeDirection = true;
            AudioSource chainsawAudio = ChainsawAudio;
            if (chainsawAudio != null && (!chainsawAudio.isPlaying || chainsawAudio.clip != chainsawSpin))
            {
                chainsawAudio.loop = true;
                chainsawAudio.clip = chainsawSpin;
                chainsawAudio.Play();
                chainsawAudio.pitch = 0.8f;
            }
            chainSawMeleeLoopCounter = 0;
            owner.counter = Mathf.Clamp(owner.counter - 0.05f, -0.05f, 0f);
            AnimateMelee();
        }

        public override void AnimateMelee()
        {
            AudioSource chainsawAudio = ChainsawAudio;
            if (chainsawAudio != null)
            {
                chainsawAudio.pitch = Mathf.Lerp(chainsawAudio.pitch, 0.7f + (Random.value * 0.5f), Time.deltaTime * 8f);
            }
            AnimateMeleeCommonWithFrameRate();
            if (owner.frame > 1)
            {
                hero.KickDoors(kickDoorRange);
            }
            if (hero.JumpingMelee)
            {
                if (owner.frame == hitFrame)
                {
                    owner.counter -= jumpingHitFrameCounterDelay;
                }
            }
            else if (owner.frame >= loopStartFrame)
            {
                if (chainSawMeleeLoopCounter > maxLoopCount)
                {
                    if (owner.frame < endFrame - 1)
                    {
                        owner.frame = endFrame - 1;
                    }
                }
                else
                {
                    if (owner.frame > hitFrame)
                    {
                        owner.frame = loopStartFrame;
                        chainSawMeleeLoopCounter++;
                    }
                    if (owner.frame == loopStartFrame)
                    {
                        owner.counter -= hitFrameCounterDelay;
                    }
                    else if (owner.frame == hitFrame)
                    {
                        owner.counter -= hitFrameCounterDelay;
                    }
                }
            }
            int num = animationRow;
            if (hero.JumpingMelee)
            {
                num = jumpingAnimationRow;
            }
            int num2 = animationColumn + owner.frame;
            hero.Sprite.SetLowerLeftPixel((float)(num2 * hero.SpritePixelWidth), (float)(num * hero.SpritePixelHeight));
            if (owner.frame == hitFrame)
            {
                chainSawMeleedUnit = Map.GetNearestEnemyUnit(PlayerNum, (int)hitRangeX, (int)hitRangeY, X + ((float)owner.Direction * hitOffsetX), Y + hitOffsetY, true,
                    owner.Direction, owner);
                if (chainSawMeleedUnit == null)
                {
                    chainSawMeleedUnit = Map.GetNearestEnemyUnit(PlayerNum, (int)hitRangeX, (int)hitRangeY, X + ((float)owner.Direction * hitOffsetX), Y + hitOffsetY, true,
                        -owner.Direction, owner);
                }
                if (!(lastChainSawMeleeDamageTimeStamp + 0.1f > Time.time))
                {
                    lastChainSawMeleeDamageTimeStamp = Time.time;
                    if (chainSawMeleedUnit != null)
                    {
                        if (initialDirection > 0 && chainSawMeleedUnit.X < X + hitOffsetX)
                        {
                            chainSawMeleedUnit.X = X + hitOffsetX;
                            chainSawMeleedUnit.SetPosition();
                        }
                        if (initialDirection < 0 && chainSawMeleedUnit.X > X - hitOffsetX)
                        {
                            chainSawMeleedUnit.X = X - hitOffsetX;
                            chainSawMeleedUnit.SetPosition();
                        }
                        EffectsController.CreateBloodParticles(chainSawMeleedUnit.bloodColor, chainSawMeleedUnit.X, chainSawMeleedUnit.Y + 8f, 6, 8f, 8f, 60f,
                            (float)(((NetworkedUnit)owner).DirectionSynced * 5), 100f + (Random.value * 50f));
                    }
                    bool flag;
                    Map.DamageDoodads(doodadDamage, DamageType.Knifed, X + (float)(owner.Direction * 6), Y, 0f, 0f, 6f, PlayerNum, out flag, null);
                    if (chainSawMeleedUnit != null)
                    {
                        chainSawMeleedUnit.Damage(damage, parsedDamageType, 0f, 0f, owner.Direction, owner, X, Y);
                        Map.PanicUnits(X, Y, 80f, 24f, 2f, true, false);
                    }
                    if (hitTerrain)
                    {
                        TryMeleeTerrain(terrainReachOffset, terrainDamage);
                    }
                }
            }
            if (hero.JumpingMelee)
            {
                if (!owner.IsOnGround())
                {
                    if (hero.HighFive && owner.frame > hitFrame)
                    {
                        owner.frame = hitFrame;
                    }
                }
                else
                {
                    hero.CancelMelee();
                }
            }
            if (owner.frame >= endFrame)
            {
                owner.frame = endFrame - 1;
                hero.CancelMelee();
            }
        }

        public override void RunMeleeMovement()
        {
            owner.ForceFaceDirection(initialDirection);
            if (hero.JumpingMelee)
            {
                hero.ApplyFallingGravity();
                if (owner.yI < owner.maxFallSpeed)
                {
                    owner.yI = owner.maxFallSpeed;
                }
                if (owner.frame >= loopStartFrame && !hero.MeleeHasHit)
                {
                    Vector3 vector = new Vector3(X + ((float)owner.Direction * jumpingHitRange), Y + jumpingHitOffsetY, 0f);
                    bool flag;
                    Map.DamageDoodads(doodadDamage, DamageType.Melee, vector.x, vector.y, 0f, 0f, 6f, PlayerNum, out flag, null);
                    if (Map.HitClosestUnit(owner, PlayerNum, damage, DamageType.Melee, jumpingHitRange, jumpingHitRange * 2f, vector.x, vector.y,
                            owner.transform.localScale.x * knockbackX, knockbackY, true, false, owner.IsMine, false, true))
                    {
                        sound.PlaySoundEffectAt(alternateMeleeHitSounds, hitSoundVolume, owner.transform.position, 1f, true, false, false, 0f);
                        hero.MeleeHasHit = true;
                    }
                    hero.MeleeChosenUnit = null;
                    if (!hero.MeleeHasHit && hitTerrain && TryMeleeTerrain(0, terrainDamage))
                    {
                        hero.MeleeHasHit = true;
                    }
                }
                if (owner.IsOnGround() && owner.frame < hitFrame)
                {
                    owner.frame = hitFrame;
                    AnimateMelee();
                }
            }
            else if (hero.DashingMelee)
            {
                if (owner.frame < 2)
                {
                    owner.xI = 0f;
                    owner.yI = 0f;
                }
                else if (owner.frame <= 4)
                {
                    if (hero.MeleeChosenUnit != null)
                    {
                        float num = hero.MeleeChosenUnit.X - ((float)owner.Direction * 12f) - owner.X;
                        owner.xI = num / 0.1f;
                        owner.xI = Mathf.Clamp(owner.xI, -owner.speed * 1.7f, owner.speed * 1.7f);
                    }
                    else
                    {
                        owner.xI = 0f;
                        owner.yI = 0f;
                    }
                }
                else if (owner.frame <= 7)
                {
                    owner.xI = 0f;
                }
                else
                {
                    hero.ApplyFallingGravity();
                }
            }
            else
            {
                owner.xI = 0f;
                if (owner.Y > owner.groundHeight + 1f)
                {
                    hero.CancelMelee();
                }
            }
        }

        public override void CancelMelee()
        {
            StopChainsawAudio();
            if (chainSawMeleedUnit != null && chainSawMeleedUnit.canDisembowel)
            {
                chainSawMeleedUnit.GibNow(parsedDamageType, (float)(owner.Direction * 100), 100f);
            }
        }

        public override bool HandleStartPilotingUnit()
        {
            StopChainsawAudio();
            hero.DoingMelee = false;
            return base.HandleStartPilotingUnit();
        }

        private void StopChainsawAudio()
        {
            AudioSource chainsawAudio = ChainsawAudio;
            if (chainsawAudio != null && chainsawAudio.isPlaying && chainsawAudio.clip == chainsawSpin)
            {
                chainsawAudio.loop = false;
                chainsawAudio.clip = chainsawWindDown;
                chainsawAudio.Play();
            }
        }
    }
}
