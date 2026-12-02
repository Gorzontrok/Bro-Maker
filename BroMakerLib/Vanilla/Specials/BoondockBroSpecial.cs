using System;
using System.Reflection;
using System.Reflection.Emit;
using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Boondock Bros' companion-summoning special.</summary>
    [SpecialPreset("BoondockBros")]
    public class BoondockBroSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.BoondockBros;

        /// <summary>Seconds the owner stays enraged after losing a companion. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedDuration = 5.6f;

        /// <summary>Speed multiplier applied to the owner while enraged. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedSpeedMultiplier = 1.5f;

        /// <summary>Divisor applied to the owner's fire rate while enraged. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedFireRateDivisor = 4f;

        /// <summary>Invulnerability granted when the owner becomes enraged outside deathmatch. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedInvulnerableTime = 1f;

        /// <summary>Invulnerability granted when the owner becomes enraged in deathmatch. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedDeathMatchInvulnerableTime = 0.01f;

        /// <summary>
        /// Seconds at the start of the enraged state during which the owner shakes in place. No effect on a Boondock Bros bro, whose own class handles the rage.
        /// </summary>
        public float enragedShakeDuration = 0.6f;

        /// <summary>Radius of the enraged shake. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedShakeRadius = 1f;

        /// <summary>Tint applied to the owner while enraged, with a pulsing red channel. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public Color enragedTintColor = new Color(0.5f, 0.1f, 0.1f, 1f);

        /// <summary>Amount the enraged tint's red channel pulses by. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedTintPulseAmount = 0.33f;

        /// <summary>Speed of the enraged tint pulse. No effect on a Boondock Bros bro, whose own class handles the rage.</summary>
        public float enragedTintPulseRate = 25f;

        public Material avatar1;
        public Material avatar2;

        [JsonIgnore] private BoondockBro ownerAsBoondock;
        [JsonIgnore] internal bool ownerIsBoondock;
        [JsonIgnore] private BoondockBro localTrailingBro;
        [JsonIgnore] private BoondockBro localConnollyBro;
        [JsonIgnore] private BillyConnolly billyConnollyPrefab;
        [JsonIgnore] private float defaultFireRate;
        [JsonIgnore] private bool enraged;
        [JsonIgnore] private float enragedTimer;
        [JsonIgnore] private Vector3 enrageStartPos;
        [JsonIgnore] private bool spawnedStartingCompanion;
        [JsonIgnore] private bool switchedToTrailingBro;

        /// <summary>The summoned trailing bro, which on a `BoondockBro` owner is the owner's own `trailingBro`.</summary>
        [JsonIgnore]
        public BoondockBro TrailingBro
        {
            get { return ownerIsBoondock ? ownerAsBoondock.trailingBro : localTrailingBro; }
            set
            {
                if (ownerIsBoondock)
                {
                    ownerAsBoondock.trailingBro = value;
                }
                else
                {
                    localTrailingBro = value;
                }
            }
        }

        [JsonIgnore]
        internal BoondockBro ConnollyBro
        {
            get { return ownerIsBoondock ? ownerAsBoondock.connollyBro : localConnollyBro; }
            set
            {
                if (ownerIsBoondock)
                {
                    ownerAsBoondock.connollyBro = value;
                }
                else
                {
                    localConnollyBro = value;
                }
            }
        }

        private static readonly MethodInfo setupTrailingBro = AccessTools.Method(typeof(BoondockBro), "SetUpTrailingBro",
            new Type[] { typeof(BoondockBro), typeof(int), typeof(float), typeof(float), typeof(bool) });

        private static readonly MethodInfo setupConnollyBro = AccessTools.Method(typeof(BoondockBro), "SetUpConnollyBro",
            new Type[] { typeof(BoondockBro), typeof(BoondockBro), typeof(int) });

        private static readonly Action<BoondockBro, TestVanDammeAnim> _setLeadingBro;

        static BoondockBroSpecial()
        {
            DynamicMethod dm = new DynamicMethod("SetLeadingBro", null, new[] { typeof(BoondockBro), typeof(TestVanDammeAnim) }, typeof(BoondockBro).Module, true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            // Stores a TestVanDammeAnim into the BoondockBro-typed `leadingBro` field.
            il.Emit(OpCodes.Stfld, typeof(BoondockBro).GetField("leadingBro"));
            il.Emit(OpCodes.Ret);
            _setLeadingBro = (Action<BoondockBro, TestVanDammeAnim>)dm.CreateDelegate(typeof(Action<BoondockBro, TestVanDammeAnim>));
        }

        private void SetLeadingBroToPlayerCharacter(BoondockBro companion)
        {
            if (ownerIsBoondock)
            {
                return;
            }
            Player player = HeroController.players[PlayerNum];
            if (player != null && player.character != null)
            {
                _setLeadingBro(companion, player.character);
            }
        }

        internal static BoondockBroSpecial GetLeadBoondockSpecial(object leadingBro)
        {
            IAbilityOwner customHero = leadingBro as IAbilityOwner;
            return customHero == null ? null : customHero.SpecialAbility as BoondockBroSpecial;
        }

        public BoondockBroSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
            triggerFrame = 4;
        }

        public override void Initialize(BroBase owner)
        {
            bool avatar1FromJson = avatar1 != null;
            bool avatar2FromJson = avatar2 != null;
            base.Initialize(owner);
            ownerAsBoondock = owner as BoondockBro;
            ownerIsBoondock = ownerAsBoondock != null;
            if (ownerIsBoondock && avatar1FromJson)
            {
                ownerAsBoondock.avatar1 = avatar1;
            }
            if (ownerIsBoondock && avatar2FromJson)
            {
                ownerAsBoondock.avatar2 = avatar2;
            }
        }

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            BoondockBro sourceBro = HeroController.GetHeroPrefab(SourceBroType) as BoondockBro;
            if (sourceBro == null)
            {
                return;
            }

            if (billyConnollyPrefab == null)
            {
                billyConnollyPrefab = sourceBro.billyConnollyPrefab;
            }
            if (avatar1 == null)
            {
                avatar1 = sourceBro.avatar1;
            }
            if (avatar2 == null)
            {
                avatar2 = sourceBro.avatar2;
            }
        }

        public override void UseSpecial()
        {
            if ((!ownerIsBoondock || ownerAsBoondock.isLeadBro) && owner.SpecialAmmo > 0)
            {
                if (TrailingBro != null && ConnollyBro == null)
                {
                    if (billyConnollyPrefab == null)
                    {
                        return;
                    }
                    owner.SpecialAmmo--;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                    BillyConnolly connolly = Networking.Networking.InstantiateBuffered<BillyConnolly>(billyConnollyPrefab,
                        owner.transform.position, owner.transform.rotation, false);
                    ConnollyBro = connolly;
                    setupConnollyBro.Invoke(null, new object[] { connolly, ownerAsBoondock, PlayerNum });
                    SetLeadingBroToPlayerCharacter(connolly);
                    TrailingBro.connollyBro = connolly;
                }
                else if (TrailingBro == null)
                {
                    owner.SpecialAmmo--;
                    HeroController.SetSpecialAmmo(PlayerNum, owner.SpecialAmmo);
                    SpawnTrailingBro();
                }
            }
        }

        private void SpawnTrailingBro()
        {
            if (!owner.IsMine)
            {
                return;
            }
            if (ownerIsBoondock)
            {
                ownerAsBoondock.SetFieldValue("position", 0);
            }
            TestVanDammeAnim prefab = HeroController.GetHeroPrefab(SourceBroType);
            BoondockBro trailing =
                Networking.Networking.InstantiateBuffered<TestVanDammeAnim>(prefab, owner.transform.position, owner.transform.rotation, new object[0], false) as BoondockBro;
            TrailingBro = trailing;
            if (trailing != null)
            {
                float companionSpeed = ownerIsBoondock ? ownerAsBoondock.GetFieldValue<float>("defaultSpeed") : GetUnchangedOwnerSpeed();
                setupTrailingBro.Invoke(trailing, new object[] { ownerAsBoondock, PlayerNum, companionSpeed, defaultFireRate, !owner.usePrimaryAvatar });
                SetLeadingBroToPlayerCharacter(trailing);
                trailing.xI = owner.xI;
                trailing.yI = owner.yI;
                if (ConnollyBro != null)
                {
                    trailing.CallMethod("SetConnollyBro", ConnollyBro);
                }
            }
        }

        private void RecallCompanion(BoondockBro companion)
        {
            if (companion != null)
            {
                companion.RecallBro();
            }
        }

        private void DestroyCompanions()
        {
            BoondockBro connolly = ConnollyBro;
            if (connolly != null)
            {
                UnityEngine.Object.Destroy(connolly.gameObject);
                ConnollyBro = null;
            }
            BoondockBro trailing = TrailingBro;
            if (trailing != null)
            {
                UnityEngine.Object.Destroy(trailing.gameObject);
                TrailingBro = null;
            }
        }

        public void SetEnraged(bool value)
        {
            if (ownerIsBoondock)
            {
                ownerAsBoondock.SetEnraged(value);
                return;
            }

            enraged = value;
            InvulnerabilityFlash flash = owner.GetComponent<InvulnerabilityFlash>();
            if (value)
            {
                enragedTimer = enragedDuration;
                ChangeOwnerSpeed(enragedSpeedMultiplier);
                owner.fireRate = defaultFireRate / enragedFireRateDivisor;
                owner.invulnerable = true;
                hero.InvulnerableTime = GameModeController.IsDeathMatchMode ? enragedDeathMatchInvulnerableTime : enragedInvulnerableTime;
                enrageStartPos = owner.transform.position;
                if (flash != null)
                {
                    flash.enabled = false;
                }
            }
            else
            {
                RestoreOwnerSpeed();
                owner.fireRate = defaultFireRate;
                SetTint(Color.gray);
                if (flash != null)
                {
                    flash.enabled = true;
                }
            }
        }

        private void SetTint(Color color)
        {
            hero.Sprite.GetComponent<Renderer>().material.SetColor("_TintColor", color);
            owner.gunSprite.GetComponent<Renderer>().material.SetColor("_TintColor", color);
        }

        public override bool HandleUpdate()
        {
            if (!spawnedStartingCompanion)
            {
                spawnedStartingCompanion = true;
                defaultFireRate = owner.fireRate;
                if (!ownerIsBoondock)
                {
                    owner.usePrimaryAvatar = true;
                    SpawnTrailingBro();
                    if (PlayerNum < 4)
                    {
                        HeroController.players[PlayerNum].hud.GoToDoubleAvatarMode(avatar1, avatar2);
                    }
                    SetEnraged(false);
                }
            }

            if (!enraged)
            {
                return true;
            }

            enragedTimer -= hero.DeltaTime;
            if (!GameModeController.LevelFinished)
            {
                float red = enragedTintColor.r + (Mathf.Sin(Time.time * enragedTintPulseRate) * enragedTintPulseAmount);
                SetTint(new Color(red, enragedTintColor.g, enragedTintColor.b, enragedTintColor.a));
            }
            else
            {
                SetTint(Color.gray);
            }
            if (enragedTimer <= 0f)
            {
                SetEnraged(false);
            }
            if (enragedTimer > enragedDuration - enragedShakeDuration)
            {
                Vector3 vector = UnityEngine.Random.onUnitSphere * enragedShakeRadius;
                vector.z = 0f;
                owner.transform.position = enrageStartPos + vector;
                return false;
            }
            return true;
        }

        public override bool HandleReduceLives(bool destroyed)
        {
            if (ownerIsBoondock)
            {
                return base.HandleReduceLives(destroyed);
            }
            // The player went on as the trailing bro, so the body's later gib or fall costs no life.
            if (switchedToTrailingBro)
            {
                return false;
            }
            if (owner.GetFieldValue<bool>("_diedFromOOB"))
            {
                return base.HandleReduceLives(destroyed);
            }

            if (TrailingBro == null)
            {
                RecallCompanion(ConnollyBro);
                if (owner.IsMine)
                {
                    HeroController.SetAvatarDead(PlayerNum, owner.usePrimaryAvatar);
                }
                return base.HandleReduceLives(destroyed);
            }
            if (owner.IsMine)
            {
                BoondockBro trailing = TrailingBro;
                if (trailing.leadingBro == null || (object)trailing.leadingBro is BoondockBro)
                {
                    trailing.SwitchToLeadBro();
                }
                else
                {
                    // The old lead's isLeadBro is a BoondockBro field on a non-BoondockBro object, so it stays unwritten.
                    trailing.isLeadBro = true;
                    trailing.leadingBro = trailing;
                    trailing.SetEnraged(true);
                    if (trailing.connollyBro != null)
                    {
                        trailing.connollyBro.SetEnraged(true);
                        trailing.connollyBro.leadingBro = trailing;
                    }
                    Player player = HeroController.players[trailing.playerNum];
                    BoondockBro.SetPlayerCharacter(player, trailing);
                    if (!GameModeController.ShowStandardHUDS())
                    {
                        player.deathMatchHUD.transform.parent = trailing.transform;
                        player.deathMatchHUD.transform.localPosition = Vector3.zero;
                        player.deathMatchHUD.Setup(player.Lives, trailing.playerNum, trailing);
                    }
                }
                TrailingBro.SpecialAmmo = owner.SpecialAmmo;
                HeroController.SetAvatarDead(PlayerNum, owner.usePrimaryAvatar);
                // The companions now follow the trailing bro, so nothing done to this body reaches them.
                TrailingBro = null;
                ConnollyBro = null;
                switchedToTrailingBro = true;
            }
            return false;
        }

        /// <summary>Lets the owner's deaths cost a life again once it is revived.</summary>
        public override void HandleAfterRevive(int playerNum, bool isUnderPlayerControl, TestVanDammeAnim reviveSource, bool result)
        {
            if (result)
            {
                switchedToTrailingBro = false;
            }
        }

        public override bool HandleRecallBro()
        {
            if (ownerIsBoondock)
            {
                return base.HandleRecallBro();
            }
            RecallCompanion(TrailingBro);
            TrailingBro = null;
            RecallCompanion(ConnollyBro);
            return base.HandleRecallBro();
        }

        public override bool HandleStartPilotingUnit()
        {
            if (ownerIsBoondock)
            {
                return base.HandleStartPilotingUnit();
            }
            for (int i = 0; i < 2; i++)
            {
                BoondockBro companion = i == 0 ? TrailingBro : ConnollyBro;
                if (companion == null)
                {
                    continue;
                }
                companion.enabled = false;
                companion.GetComponent<Renderer>().enabled = false;
                companion.gunSprite.GetComponent<Renderer>().enabled = false;
                companion.gunSprite.enabled = false;
                companion.invulnerable = true;
                companion.health = 10000;
            }
            return base.HandleStartPilotingUnit();
        }

        public override void HandleAfterDischargePilotingUnit(float x, float y, float xI, float yI, bool stunPilot)
        {
            if (ownerIsBoondock)
            {
                return;
            }
            if (TrailingBro != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    BoondockBro companion = i == 0 ? TrailingBro : ConnollyBro;
                    if (companion == null)
                    {
                        continue;
                    }
                    companion.DischargePilotingUnit(x, y, xI, yI, stunPilot);
                    companion.GetComponent<Renderer>().enabled = true;
                }
            }
            if (TrailingBro != null || ConnollyBro != null)
            {
                owner.SetPosition();
            }
        }

        public override void HandleAfterDestroyUnit()
        {
            if (ownerIsBoondock)
            {
                return;
            }
            DestroyCompanions();
        }

        /// <summary>Removes a non-`BoondockBro` owner's companions when the owner is destroyed, as the game removes a `BoondockBro`'s when it changes the bro.</summary>
        public override bool HandleOnDestroy()
        {
            if (!ownerIsBoondock)
            {
                DestroyCompanions();
            }
            return base.HandleOnDestroy();
        }

        public override void Cleanup()
        {
            if (enraged && owner != null)
            {
                SetEnraged(false);
            }
            DestroyCompanions();
            base.Cleanup();
        }
    }
}
