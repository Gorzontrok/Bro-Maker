using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using BroMakerLib.CustomObjects;
using BroMakerLib.Extensions;
using BroMakerLib.Loggers;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Specials
{
    /// <summary>Controls which gadget type is selected when `SpecialAmmo` falls outside the 1-5 gadget range.</summary>
    public enum SpecialOverflowMode
    {
        /// <summary>Wraps ammo into the 1-5 range using modulo arithmetic.</summary>
        Wrap,

        /// <summary>Clamps to the highest gadget type (5).</summary>
        Clamp,

        /// <summary>Parses `overflowSpecialType` by name; falls back to `TearGas` if parsing fails.</summary>
        Fallback,

        /// <summary>
        /// Passes the raw ammo value through unchanged, so ammo above 5 selects no gadget but still spends one special ammo on `triggerFrame`, except at 100, which plays the
        /// balaclava removal.
        /// </summary>
        Skip
    }

    /// <summary>
    /// Double Bro Seven's rotating gadget special. `instantUse` has no effect, `animationRow`, `animationColumn`, `animationFrameCount`, `triggerFrame` and `deactivateGun`
    /// drive only the tear gas throw and a press that selects no gadget, and `frameRate` drives every gadget's animation.
    /// </summary>
    [SpecialPreset("DoubleBroSeven")]
    public class DoubleBroSevenSpecial : SpecialAbility
    {
        protected override HeroType SourceBroType => HeroType.DoubleBroSeven;

        private const int MaxGadgetType = 5;

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            TestVanDammeAnim sourceBro = HeroController.GetHeroPrefab(SourceBroType);
            if (sourceBro == null)
            {
                return;
            }
            sourcePrefab = sourceBro as DoubleBroSeven;
            if (special3Sounds == null)
            {
                special3Sounds = sourceBro.soundHolder.special3Sounds.CloneArray();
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
            if (attack4Sounds == null)
            {
                attack4Sounds = sourceBro.soundHolder.attack4Sounds.CloneArray();
            }
        }

        /// <summary>Sprite sheet row of the martini animation.</summary>
        public int martiniRow = 7;

        /// <summary>Sprite sheet row of the jetpack animation.</summary>
        public int jetpackRow = 8;

        /// <summary>Sprite sheet row of the laser wristwatch animation.</summary>
        public int laserRow = 8;

        /// <summary>Sprite sheet row of the balaclava animation.</summary>
        public int balaclavaRow = 8;

        /// <summary>Sprite sheet row of the balaclava removal animation.</summary>
        public int balaclavaRemoveRow = 8;

        /// <summary>First sprite sheet column of the martini animation.</summary>
        public int martiniColumn = 0;

        /// <summary>First sprite sheet column of the jetpack animation.</summary>
        public int jetpackSpriteColumn = 14;

        /// <summary>First sprite sheet column of the laser wristwatch animation.</summary>
        public int laserColumn = 0;

        /// <summary>First sprite sheet column of the balaclava and balaclava removal animations.</summary>
        public int balaclavaColumn = 26;

        /// <summary>Number of frames in the martini animation.</summary>
        public int martiniFrameCount = 11;

        /// <summary>Number of frames in the jetpack animation.</summary>
        public int jetpackFrameCount = 7;

        /// <summary>Number of frames in the laser wristwatch animation.</summary>
        public int laserFrameCount = 13;

        /// <summary>Number of frames in the balaclava and balaclava removal animations.</summary>
        public int balaclavaFrameCount = 6;

        /// <summary>Sprite sheet row of the drunken idle animation.</summary>
        public int drunkIdleRow = 7;

        /// <summary>First sprite sheet column of the drunken idle animation.</summary>
        public int drunkIdleStartColumn = 25;

        /// <summary>Number of frames in the drunken idle animation.</summary>
        public int drunkIdleFrameCount = 7;

        /// <summary>Seconds per animation tick of the drunken idle animation.</summary>
        public float drunkIdleFrameRate = 0.0333f;

        /// <summary>Seconds the martini sip frame is held.</summary>
        public float martiniSipFrameRate = 0.25f;

        /// <summary>Martini animation frame on which the bro sips and the martini count rises.</summary>
        public int martiniSipFrame = 5;

        /// <summary>Martini animation frame on which the glass is thrown.</summary>
        public int martiniTriggerFrame = 10;

        /// <summary>Martini animation frame on which the gadget ends.</summary>
        public int martiniEndFrame = 11;

        /// <summary>
        /// Jetpack animation frame on which the jetpack launches the bro, its thrust starting and gravity stopping once the bro's `frame` reaches it, usually one frame before it.
        /// </summary>
        public int jetpackTriggerFrame = 5;

        /// <summary>Laser wristwatch animation frame on which the laser starts firing.</summary>
        public int laserTriggerFrame = 9;

        /// <summary>Balaclava animation frame on which enemies forget the bro and the balaclava sheet goes on.</summary>
        public int balaclavaTriggerFrame = 5;

        /// <summary>Balaclava removal animation frame on which the removal ends.</summary>
        public int balaclavaRemoveEndFrame = 5;

        /// <summary>Animation ticks each drunken idle sprite frame is held.</summary>
        public int drunkIdleFrameDivisor = 4;

        /// <summary>Martinis drunk above which the drunken idle animation replaces the normal one.</summary>
        public int drunkIdleThreshold = 2;

        public DoubleBroSevenSpecialType forceSpecialType = DoubleBroSevenSpecialType.None;

        /// <summary>How to resolve the gadget type when `SpecialAmmo` is outside the 1-5 range.</summary>
        public SpecialOverflowMode overflowMode = SpecialOverflowMode.Skip;

        /// <summary>Name of the gadget used when `overflowMode` is `Fallback`, where a name that doesn't parse gives `TearGas`.</summary>
        public string overflowSpecialType = "TearGas";

        /// <summary>Duration in seconds of the balaclava stealth mode.</summary>
        public float balaclavaTimeDuration = 5f;

        /// <summary>Seconds of jetpack fuel, counted from the special press.</summary>
        public float jetPackFuelDuration = 0.8f;

        public float startLaserAngle = 265f;
        public float endLaserAngle = 120f;
        public float laserStepM = 0.33f;
        public float minSquareLaserDist = 5f;
        public float laserAngleSpeed = 120f;
        public float laserAngleAcceleration = 80f;
        public float laserVolume = 0.25f;

        /// <summary>Volume of the sound played when the laser wristwatch gadget is activated.</summary>
        public float laserActivationVolume = 0.5f;

        /// <summary>Martini glass grenade thrown by the martini gadget, which has no ducking branch, so the `duck*` fields have no effect.</summary>
        public GrenadeConfig martiniGrenade = new GrenadeConfig
        {
            name = "MartiniGlass",
            offsetX = 6f,
            offsetY = 10f,
            throwForceX = 100f,
            throwForceY = 110f
        };

        /// <summary>Tear gas grenade thrown by the tear gas gadget, which has no ducking branch, so the `duck*` fields have no effect.</summary>
        public GrenadeConfig tearGasGrenade = new GrenadeConfig
        {
            name = "TearGas",
            offsetX = 6f,
            offsetY = 10f,
            throwForceX = 200f,
            throwForceY = 150f
        };

        public AudioClip[] special3Sounds;
        public AudioClip[] special2Sounds;
        public AudioClip[] attack3Sounds;
        public AudioClip[] attack2Sounds;
        public AudioClip[] attack4Sounds;
        public Material balaclavaMaterial;
        [JsonIgnore] private DoubleBroSevenSpecialType currentSpecialType;
        [JsonIgnore] private int usingSpecialFrame;
        [JsonIgnore] private float balaclavaTime;
        [JsonIgnore] private float jetPackFuel;
        [JsonIgnore] private float laserAngle;
        [JsonIgnore] private float startAngleSpeed;
        [JsonIgnore] private float laserWidth = 2f;
        [JsonIgnore] private Vector3 lastLaserHitPos;
        [JsonIgnore] private Collider lastLaserCollider;
        [JsonIgnore] private int colliderLaserDamage;
        [JsonIgnore] private int martinisDrunk;
        [JsonIgnore] private bool jetpackActivated;
        [JsonIgnore] private LayerMask unitsLayer;
        [JsonIgnore] private DoubleBroSevenSpecialType parsedOverflowType;

        [JsonIgnore] private DoubleBroSeven sourcePrefab;
        [JsonIgnore] private FlameWallExplosion liftOffBlastFlameWall;
        [JsonIgnore] private Material normalMaterial;
        [JsonIgnore] private bool materialCaptured;
        [JsonIgnore] private bool ownerValuesCopied;
        [JsonIgnore] private LineRenderer laserLine;
        [JsonIgnore] private GameObject laserObject;
        [JsonIgnore] private AudioSource laserAudio;

        public DoubleBroSevenSpecial()
        {
            animationRow = 5;
            animationColumn = 17;
            animationFrameCount = 8;
            frameRate = 0.0334f;
        }

        public override void Initialize(BroBase owner)
        {
            base.Initialize(owner);
            unitsLayer = 1 << LayerMask.NameToLayer("Units");
            startAngleSpeed = laserAngleSpeed;
            if (overflowMode == SpecialOverflowMode.Fallback)
            {
                try
                {
                    parsedOverflowType = (DoubleBroSevenSpecialType)System.Enum.Parse(typeof(DoubleBroSevenSpecialType), overflowSpecialType, true);
                }
                catch (System.Exception ex)
                {
                    BMLogger.Warning($"Unknown overflowSpecialType '{overflowSpecialType}' in the 'special' ability config, using 'TearGas' instead", ex,
                        bro: (owner as ICustomHero)?.Info?.name);
                    parsedOverflowType = DoubleBroSevenSpecialType.TearGas;
                }
            }

            martiniGrenade.Initialize(owner);
            tearGasGrenade.Initialize(owner);

            // On a Double Bro Seven bro the game's own Update fades out and stops the bro's own laser every frame.
            LineRenderer source = sourcePrefab != null ? sourcePrefab.laserLine : null;
            laserObject = new GameObject("Laser");
            laserObject.transform.parent = owner.transform;
            if (source != null)
            {
                laserObject.layer = source.gameObject.layer;
                laserObject.transform.localPosition = source.transform.localPosition;
                laserObject.transform.localRotation = source.transform.localRotation;
                laserObject.transform.localScale = source.transform.localScale;
            }
            else
            {
                laserObject.transform.localPosition = Vector3.zero;
                laserObject.transform.localRotation = Quaternion.identity;
                laserObject.transform.localScale = Vector3.one;
            }

            laserLine = laserObject.AddComponent<LineRenderer>();
            if (source == null)
            {
                laserLine.positionCount = 2;
                laserLine.startWidth = 0f;
                laserLine.endWidth = 0f;
                laserLine.enabled = false;
            }
            else
            {
                laserLine.positionCount = source.positionCount;
                laserLine.sharedMaterial = source.sharedMaterial;
                laserLine.widthCurve = source.widthCurve;
                laserLine.widthMultiplier = source.widthMultiplier;
                laserLine.colorGradient = source.colorGradient;
                laserLine.useWorldSpace = source.useWorldSpace;
                laserLine.loop = source.loop;
                laserLine.alignment = source.alignment;
                laserLine.textureMode = source.textureMode;
                laserLine.numCapVertices = source.numCapVertices;
                laserLine.numCornerVertices = source.numCornerVertices;
                laserLine.generateLightingData = source.generateLightingData;
                laserLine.shadowCastingMode = source.shadowCastingMode;
                laserLine.receiveShadows = source.receiveShadows;
                laserLine.lightProbeUsage = source.lightProbeUsage;
                laserLine.reflectionProbeUsage = source.reflectionProbeUsage;
                laserLine.motionVectorGenerationMode = source.motionVectorGenerationMode;
                laserLine.sortingLayerID = source.sortingLayerID;
                laserLine.sortingOrder = source.sortingOrder;
                laserLine.enabled = source.enabled;
            }
            laserAudio = owner.gameObject.AddComponent<AudioSource>();
            AudioSource prefabLaserAudio = sourcePrefab != null ? sourcePrefab.laserAudio : null;
            if (prefabLaserAudio != null)
            {
                laserAudio.rolloffMode = prefabLaserAudio.rolloffMode;
                laserAudio.minDistance = prefabLaserAudio.minDistance;
                laserAudio.maxDistance = prefabLaserAudio.maxDistance;
                laserAudio.spatialBlend = prefabLaserAudio.spatialBlend;
                laserAudio.volume = prefabLaserAudio.volume;
                laserAudio.dopplerLevel = prefabLaserAudio.dopplerLevel;
                laserAudio.pitch = prefabLaserAudio.pitch;
                laserAudio.spread = prefabLaserAudio.spread;
                laserAudio.priority = prefabLaserAudio.priority;
                laserAudio.outputAudioMixerGroup = prefabLaserAudio.outputAudioMixerGroup;
                laserAudio.loop = prefabLaserAudio.loop;
                laserAudio.playOnAwake = prefabLaserAudio.playOnAwake;
                laserAudio.clip = prefabLaserAudio.clip;
            }
            else
            {
                laserAudio.rolloffMode = AudioRolloffMode.Linear;
                laserAudio.minDistance = 350f;
                laserAudio.maxDistance = 500f;
                laserAudio.spatialBlend = 1f;
                laserAudio.volume = 0f;
                laserAudio.dopplerLevel = 0f;
                laserAudio.loop = true;
                laserAudio.playOnAwake = false;
            }
        }

        public override void PressSpecial()
        {
            if (!materialCaptured)
            {
                normalMaterial = owner.GetFieldValue<Material>("defaultMaterial");
                materialCaptured = true;
            }
            if (!owner.hasBeenCoverInAcid && !hero.DoingMelee && !hero.UsingSpecial)
            {
                if (owner.SpecialAmmo > 0)
                {
                    hero.PressSpecialFacingDirection = (int)owner.transform.localScale.x;
                    DoubleBroSevenSpecialType specialType;
                    if (forceSpecialType != DoubleBroSevenSpecialType.None)
                    {
                        specialType = forceSpecialType;
                    }
                    else
                    {
                        int ammo = owner.SpecialAmmo;
                        specialType = (DoubleBroSevenSpecialType)ammo;
                        if (ammo < 1 || ammo > MaxGadgetType)
                        {
                            switch (overflowMode)
                            {
                                case SpecialOverflowMode.Wrap:
                                    specialType = (DoubleBroSevenSpecialType)(((ammo - 1) % MaxGadgetType) + 1);
                                    break;
                                case SpecialOverflowMode.Clamp:
                                    specialType = (DoubleBroSevenSpecialType)MaxGadgetType;
                                    break;
                                case SpecialOverflowMode.Fallback:
                                    specialType = parsedOverflowType;
                                    break;
                            }
                        }
                    }
                    hero.UsingSpecial = true;
                    owner.frame = 0;
                    usingSpecialFrame = 0;
                    hero.ChangeFrame();
                    owner.counter = 0f;
                    currentSpecialType = specialType;
                    if (hero.UsingSpecial)
                    {
                        if (currentSpecialType == DoubleBroSevenSpecialType.Jetpack)
                        {
                            jetPackFuel = jetPackFuelDuration;
                            Sound.GetInstance().PlaySoundEffectAt(special3Sounds, 0.25f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                        }
                        else if (currentSpecialType == DoubleBroSevenSpecialType.LaserWristWatch)
                        {
                            laserAngleSpeed = startAngleSpeed;
                            laserAngle = startLaserAngle;
                            lastLaserHitPos = -Vector3.one;
                            Sound.GetInstance().PlaySoundEffectAt(special2Sounds, laserActivationVolume, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false,
                                0f);
                        }
                        else if (currentSpecialType == DoubleBroSevenSpecialType.Balaclava)
                        {
                            if (attack4Sounds != null && attack4Sounds.Length > 0)
                            {
                                Sound.GetInstance().PlaySoundEffectAt(attack4Sounds[0], 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                            }
                            balaclavaTime = balaclavaTimeDuration;
                        }
                    }
                }
                else
                {
                    HeroController.FlashSpecialAmmo(PlayerNum);
                }
            }
        }

        public override void UseSpecial()
        {
            if (owner.SpecialAmmo > 0)
            {
                switch (currentSpecialType)
                {
                    case DoubleBroSevenSpecialType.Balaclava:
                        Map.ForgetPlayer(PlayerNum, true, false);
                        if (balaclavaMaterial != null)
                        {
                            hero.Sprite.SetMaterialAndRefresh(balaclavaMaterial);
                        }
                        break;
                    case DoubleBroSevenSpecialType.LaserWristWatch:
                        break;
                    case DoubleBroSevenSpecialType.Jetpack:
                        Sound.GetInstance().PlaySoundEffectAt(attack3Sounds, 0.5f, owner.transform.position, 0.9f + owner.pitchShiftAmount, true, false, false, 0f);
                        jetpackActivated = true;
                        if (owner.IsMine)
                        {
                            owner.yI = 250f;
                            if (liftOffBlastFlameWall != null)
                            {
                                FlameWallExplosion flame = Networking.Networking.Instantiate<FlameWallExplosion>(liftOffBlastFlameWall,
                                    new Vector3(X - (owner.transform.localScale.x * 5f), Y + 9f, 0f), Quaternion.identity, false);
                                flame.Setup(PlayerNum, owner, DirectionEnum.Any);
                            }
                        }
                        break;
                    case DoubleBroSevenSpecialType.Martini:
                        PlayThrowLightSound(0.4f);
                        if (owner.IsMine && martiniGrenade.basePrefab != null)
                        {
                            for (int i = 0; i < martiniGrenade.count; i++)
                            {
                                Vector2 force = martiniGrenade.GetThrowVector(Mathf.Sign(owner.transform.localScale.x) * martiniGrenade.throwForceX, martiniGrenade.throwForceY, i);
                                ProjectileController.SpawnGrenadeOverNetwork(martiniGrenade.basePrefab, owner,
                                    X + (Mathf.Sign(owner.transform.localScale.x) * martiniGrenade.offsetX), Y + martiniGrenade.offsetY, 0.001f, 0.011f, force.x, force.y,
                                    PlayerNum, 1f);
                            }
                        }
                        break;
                    case DoubleBroSevenSpecialType.TearGas:
                        PlayThrowLightSound(0.5f);
                        if (owner.IsMine && tearGasGrenade.basePrefab != null)
                        {
                            for (int i = 0; i < tearGasGrenade.count; i++)
                            {
                                Vector2 force = tearGasGrenade.GetThrowVector(Mathf.Sign(owner.transform.localScale.x) * tearGasGrenade.throwForceX, tearGasGrenade.throwForceY, i);
                                ProjectileController.SpawnGrenadeOverNetwork(tearGasGrenade.basePrefab, owner,
                                    X + (Mathf.Sign(owner.transform.localScale.x) * tearGasGrenade.offsetX), Y + tearGasGrenade.offsetY, 0.001f, 0.011f, force.x, force.y,
                                    PlayerNum, 1f);
                            }
                        }
                        break;
                    case DoubleBroSevenSpecialType.BalaclavaRemoval:
                        StopUsingSpecialInternal();
                        break;
                }
                owner.SpecialAmmo--;
            }
            else
            {
                HeroController.FlashSpecialAmmo(PlayerNum);
                hero.ActivateGun();
            }
        }

        public override void AnimateSpecial()
        {
            bool isWalking = Y < owner.groundHeight + 0.5f && owner.yI < 10f;
            switch (currentSpecialType)
            {
                case DoubleBroSevenSpecialType.Martini:
                    hero.SetSpriteOffset(0f, 0f);
                    hero.DeactivateGun();
                    hero.FrameRate = frameRate;
                    int martiniCol = martiniColumn + Mathf.Clamp(usingSpecialFrame, 0, martiniFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(martiniCol * hero.SpritePixelWidth, hero.SpritePixelHeight * martiniRow);
                    if (usingSpecialFrame < martiniTriggerFrame && isWalking)
                    {
                        ChangeOwnerSpeed(0f);
                    }
                    else
                    {
                        RestoreOwnerSpeed();
                    }
                    if (usingSpecialFrame == martiniSipFrame)
                    {
                        hero.FrameRate = martiniSipFrameRate;
                        Sound.GetInstance().PlaySoundEffectAt(attack2Sounds, 0.35f, owner.transform.position, 1f + owner.pitchShiftAmount, true, false, false, 0f);
                        martinisDrunk++;
                    }
                    if (usingSpecialFrame == martiniTriggerFrame)
                    {
                        UseSpecial();
                    }
                    if (usingSpecialFrame >= martiniEndFrame)
                    {
                        StopUsingSpecialInternal();
                    }
                    usingSpecialFrame++;
                    break;

                case DoubleBroSevenSpecialType.Jetpack:
                    hero.SetSpriteOffset(0f, 0f);
                    hero.DeactivateGun();
                    hero.FrameRate = frameRate;
                    int jetCol = jetpackSpriteColumn + Mathf.Clamp(usingSpecialFrame, 0, jetpackFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(jetCol * hero.SpritePixelWidth, hero.SpritePixelHeight * jetpackRow);
                    if (usingSpecialFrame < jetpackTriggerFrame && isWalking)
                    {
                        ChangeOwnerSpeed(0f);
                    }
                    else
                    {
                        RestoreOwnerSpeed();
                    }
                    if (usingSpecialFrame == jetpackTriggerFrame && !jetpackActivated)
                    {
                        UseSpecial();
                    }
                    usingSpecialFrame++;
                    break;

                case DoubleBroSevenSpecialType.LaserWristWatch:
                    hero.SetSpriteOffset(0f, 0f);
                    hero.DeactivateGun();
                    hero.FrameRate = frameRate;
                    int laserCol = laserColumn + Mathf.Clamp(usingSpecialFrame, 0, laserFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(laserCol * hero.SpritePixelWidth, hero.SpritePixelHeight * laserRow);
                    if (isWalking)
                    {
                        ChangeOwnerSpeed(0f);
                    }
                    if (usingSpecialFrame == laserTriggerFrame)
                    {
                        UseSpecial();
                    }
                    usingSpecialFrame++;
                    break;

                case DoubleBroSevenSpecialType.Balaclava:
                    hero.SetSpriteOffset(0f, 0f);
                    hero.DeactivateGun();
                    hero.FrameRate = frameRate;
                    int balaCol = balaclavaColumn + Mathf.Clamp(usingSpecialFrame, 0, balaclavaFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(balaCol * hero.SpritePixelWidth, hero.SpritePixelHeight * balaclavaRow);
                    if (isWalking)
                    {
                        ChangeOwnerSpeed(0f);
                    }
                    if (usingSpecialFrame == balaclavaTriggerFrame)
                    {
                        RestoreOwnerSpeed();
                        UseSpecial();
                        hero.UsingSpecial = false;
                        usingSpecialFrame = 0;
                    }
                    usingSpecialFrame++;
                    break;

                case DoubleBroSevenSpecialType.BalaclavaRemoval:
                    hero.SetSpriteOffset(0f, 0f);
                    hero.DeactivateGun();
                    hero.FrameRate = frameRate;
                    int removeCol = balaclavaColumn + Mathf.Clamp(balaclavaFrameCount - 1 - usingSpecialFrame, 0, balaclavaFrameCount - 1);
                    hero.Sprite.SetLowerLeftPixel(removeCol * hero.SpritePixelWidth, hero.SpritePixelHeight * balaclavaRemoveRow);
                    if (isWalking)
                    {
                        ChangeOwnerSpeed(0f);
                    }
                    if (usingSpecialFrame == balaclavaRemoveEndFrame)
                    {
                        StopUsingSpecialInternal();
                    }
                    usingSpecialFrame++;
                    break;

                default:
                    base.AnimateSpecial();
                    break;
            }
        }

        private void StopUsingSpecialInternal()
        {
            owner.frame = 0;
            usingSpecialFrame = 0;
            hero.UsingSpecial = false;
            currentSpecialType = DoubleBroSevenSpecialType.None;
            hero.ActivateGun();
            hero.ChangeFrame();
            RestoreOwnerSpeed();
            colliderLaserDamage = 0;
            lastLaserCollider = null;
            balaclavaTime = 0f;
            jetpackActivated = false;
            if (owner.GetComponent<Renderer>().sharedMaterial != normalMaterial && normalMaterial != null)
            {
                hero.Sprite.SetMaterialAndRefresh(normalMaterial);
            }
        }

        public override void Update()
        {
            if (owner.health <= 0)
            {
                return;
            }
            if (currentSpecialType != DoubleBroSevenSpecialType.LaserWristWatch && owner.width > 0f)
            {
                laserAudio.pitch = Mathf.Lerp(laserAudio.pitch, 0.3f, hero.DeltaTime * 8f);
                laserAudio.volume = laserWidth / 4f * laserVolume;
                laserWidth -= hero.DeltaTime * 24f;
                laserLine.startWidth = laserWidth;
                laserLine.endWidth = laserWidth;
                if (laserWidth <= 0f)
                {
                    laserLine.enabled = false;
                    laserAudio.Stop();
                }
            }
            if (currentSpecialType == DoubleBroSevenSpecialType.None)
            {
                return;
            }
            switch (currentSpecialType)
            {
                case DoubleBroSevenSpecialType.Balaclava:
                    balaclavaTime -= hero.DeltaTime;
                    if (balaclavaTime <= 0f)
                    {
                        hero.UsingSpecial = true;
                        currentSpecialType = DoubleBroSevenSpecialType.BalaclavaRemoval;
                        owner.frame = 0;
                        usingSpecialFrame = 0;
                        owner.counter = 0f;
                        hero.ChangeFrame();
                        if (attack4Sounds != null && attack4Sounds.Length > 1)
                        {
                            Sound.GetInstance().PlaySoundEffectAt(attack4Sounds[1], 0.3f, owner.transform.position, 1f, true, false, false, 0f);
                        }
                    }
                    break;
                case DoubleBroSevenSpecialType.LaserWristWatch:
                    if (owner.frame > laserTriggerFrame)
                    {
                        if (!laserAudio.isPlaying)
                        {
                            laserAudio.Play();
                        }
                        laserAudio.pitch = Mathf.Lerp(1f, 2f, laserAngleSpeed / startAngleSpeed);
                        laserAudio.volume = laserVolume;
                        laserAngleSpeed += laserAngleAcceleration * hero.DeltaTime;
                        if (laserAngle > endLaserAngle)
                        {
                            float targetAngle = laserAngle - (laserAngleSpeed * hero.DeltaTime);
                            if (!(targetAngle >= laserAngle))
                            {
                                Vector3 origin = new Vector3(owner.transform.position.x + (owner.transform.localScale.x * 4f), owner.transform.position.y + 11f, -4f);
                                bool hitSomething = false;
                                Vector3 hitPoint = lastLaserHitPos;
                                while (laserAngle > targetAngle)
                                {
                                    laserAngle -= laserStepM;
                                    Vector3 dir = Math.Point3OnCircle(laserAngle / 180f * Mathf.PI, 300f);
                                    dir.x = Mathf.Abs(dir.x) * owner.transform.localScale.x;
                                    float range = 350f;
                                    RaycastHit hit;
                                    if (Physics.Raycast(origin, dir, out hit, range, hero.GroundLayer))
                                    {
                                        if (hit.distance < range)
                                        {
                                            range = hit.distance;
                                        }
                                        if (range < 15f)
                                        {
                                            if (laserAngle > startLaserAngle - 45f)
                                            {
                                                laserAngle -= 4f;
                                                targetAngle = Mathf.Clamp(targetAngle - 4f, -1000f, laserAngle - laserStepM);
                                                continue;
                                            }
                                            lastLaserCollider = hit.collider;
                                            colliderLaserDamage = 5;
                                            DamageLastLaserCollider();
                                            lastLaserCollider = null;
                                        }
                                    }
                                    if (Physics.Raycast(origin, dir, out hit, range, unitsLayer) || Physics.Raycast(origin, dir, out hit, 350f, hero.GroundLayer))
                                    {
                                        hitSomething = true;
                                        hitPoint = hit.point;
                                        if ((lastLaserHitPos - hit.point).sqrMagnitude > minSquareLaserDist)
                                        {
                                            lastLaserHitPos = hit.point;
                                            EffectsController.CreateLaserParticle(lastLaserHitPos.x, lastLaserHitPos.y, hit.collider.gameObject);
                                            if (Random.value > 0.5f)
                                            {
                                                EffectsController.CreateSparkShower(lastLaserHitPos.x + (hit.normal.x * 2f), lastLaserHitPos.y + (hit.normal.y * 2f),
                                                    1 + Random.Range(0, 3), 2f, 70f, hit.normal.x * 45f, hit.normal.y * 45f, 0.5f, 0f);
                                            }
                                            if (hit.collider != lastLaserCollider || colliderLaserDamage > 5)
                                            {
                                                DamageLastLaserCollider();
                                                colliderLaserDamage = 0;
                                                lastLaserCollider = hit.collider;
                                            }
                                            else
                                            {
                                                colliderLaserDamage += 2;
                                            }
                                        }
                                    }
                                    else
                                    {
                                        DamageLastLaserCollider();
                                        lastLaserCollider = null;
                                        colliderLaserDamage = 0;
                                        hitSomething = false;
                                    }
                                }
                                laserLine.SetPosition(0, origin);
                                if (hitSomething)
                                {
                                    laserLine.SetPosition(1, hitPoint);
                                }
                                else
                                {
                                    Vector3 endDir = Math.Point3OnCircle(laserAngle / 180f * Mathf.PI, 300f);
                                    endDir.x = Mathf.Abs(endDir.x) * owner.transform.localScale.x;
                                    laserLine.SetPosition(1, origin + endDir);
                                }
                            }
                        }
                        if (laserAngle <= endLaserAngle)
                        {
                            DamageLastLaserCollider();
                            StopUsingSpecialInternal();
                        }
                        laserLine.enabled = true;
                        laserWidth = 4f;
                        laserLine.startWidth = laserWidth;
                        laserLine.endWidth = laserWidth;
                    }
                    break;
                case DoubleBroSevenSpecialType.Jetpack:
                    jetPackFuel -= hero.DeltaTime;
                    if (jetPackFuel <= 0f)
                    {
                        StopUsingSpecialInternal();
                    }
                    else if (owner.frame >= jetpackTriggerFrame)
                    {
                        owner.yI += 200f * hero.DeltaTime;
                        owner.yI *= 1f - (hero.DeltaTime * 3f);
                        EffectsController.CreatePlumeParticle(X - (owner.transform.localScale.x * 5f), Y + 5f, 7f, 4f, 0f, -20f, 0.6f, 1.3f);
                        EffectsController.CreatePlumeParticle(X + (owner.transform.localScale.x * 4f), Y + 5f, 7f, 4f, 0f, -20f, 0.6f, 1.3f);
                    }
                    break;
            }
        }

        private void DamageLastLaserCollider()
        {
            if (lastLaserCollider != null && owner.IsMine && SortOfFollow.IsItSortOfVisible(lastLaserCollider.transform.position, 48f, 48f))
            {
                Unit unit = lastLaserCollider.GetComponent<Unit>();
                if (unit != null)
                {
                    unit.Damage(colliderLaserDamage, DamageType.Fire, 0f, 0f, (int)owner.transform.localScale.x, owner, lastLaserHitPos.x, lastLaserHitPos.y);
                }
                else
                {
                    lastLaserCollider.SendMessage("Damage", new DamageObject(colliderLaserDamage, DamageType.Bullet, 0f, 0f, lastLaserHitPos.x, lastLaserHitPos.y, owner));
                }
            }
        }

        public override bool HandleUpdate()
        {
            if (!ownerValuesCopied)
            {
                ownerValuesCopied = true;
                DoubleBroSeven dbs = owner as DoubleBroSeven ?? sourcePrefab;
                if (dbs != null)
                {
                    liftOffBlastFlameWall = dbs.liftOffBlastFlameWall;
                    if (balaclavaMaterial == null)
                    {
                        balaclavaMaterial = dbs.balaclavaMaterial;
                    }
                    if (laserVolume == 0.25f)
                    {
                        laserVolume = dbs.laserVolume;
                    }
                    if (startLaserAngle == 265f)
                    {
                        startLaserAngle = dbs.startLaserAngle;
                    }
                    if (endLaserAngle == 120f)
                    {
                        endLaserAngle = dbs.endLaserAngle;
                    }
                    if (laserStepM == 0.33f)
                    {
                        laserStepM = dbs.GetFieldValue<float>("laserStepM");
                    }
                    if (minSquareLaserDist == 5f)
                    {
                        minSquareLaserDist = dbs.minSquareLaserDist;
                    }
                    if (laserAngleSpeed == 120f)
                    {
                        laserAngleSpeed = dbs.laserAngleSpeed;
                    }
                    if (laserAngleAcceleration == 80f)
                    {
                        laserAngleAcceleration = dbs.laserAngleAcceleration;
                    }
                    startAngleSpeed = laserAngleSpeed;
                }
            }
            return base.HandleUpdate();
        }

        public override bool HandleApplyFallingGravity()
        {
            if (hero.UsingSpecial && currentSpecialType == DoubleBroSevenSpecialType.Jetpack && owner.frame >= jetpackTriggerFrame)
            {
                return false;
            }
            return base.HandleApplyFallingGravity();
        }

        public override bool HandleCheckInput()
        {
            if (hero.UsingSpecial && currentSpecialType == DoubleBroSevenSpecialType.LaserWristWatch)
            {
                return false;
            }
            return base.HandleCheckInput();
        }

        public override bool HandleAnimateActualIdleFrames()
        {
            if (martinisDrunk <= drunkIdleThreshold || hero.GunFrame > 0 || owner.fire)
            {
                return base.HandleAnimateActualIdleFrames();
            }
            hero.SetSpriteOffset(0f, 0f);
            hero.DeactivateGun();
            hero.FrameRate = drunkIdleFrameRate;
            int column = drunkIdleStartColumn + (owner.frame / drunkIdleFrameDivisor % drunkIdleFrameCount);
            hero.Sprite.SetLowerLeftPixel(column * hero.SpritePixelWidth, hero.SpritePixelHeight * drunkIdleRow);
            return false;
        }

        public override bool HandleIsInStealthMode(ref bool result)
        {
            if (balaclavaTime > 0f)
            {
                result = true;
                return false;
            }
            return base.HandleIsInStealthMode(ref result);
        }

        public override bool HandleAlertNearbyMooks()
        {
            return balaclavaTime <= 0f;
        }

        public override bool HandleDeath(float xI, float yI, DamageObject damage)
        {
            if (laserLine != null)
            {
                laserLine.enabled = false;
            }
            if (laserAudio != null && laserAudio.isPlaying)
            {
                laserAudio.Stop();
            }
            return base.HandleDeath(xI, yI, damage);
        }

        public override bool HandleGib(DamageType damageType, float xI, float yI)
        {
            if (laserLine != null)
            {
                laserLine.enabled = false;
            }
            return base.HandleGib(damageType, xI, yI);
        }

        public override void Cleanup()
        {
            if (owner != null && (currentSpecialType == DoubleBroSevenSpecialType.Balaclava || currentSpecialType == DoubleBroSevenSpecialType.BalaclavaRemoval))
            {
                StopUsingSpecialInternal();
            }
            RestoreOwnerSpeed();
            if (laserObject != null)
            {
                Object.Destroy(laserObject);
            }
            if (laserAudio != null)
            {
                Object.Destroy(laserAudio);
            }
        }
    }
}
