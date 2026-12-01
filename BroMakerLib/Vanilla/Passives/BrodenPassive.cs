using BroMakerLib.Abilities;
using BroMakerLib.Attributes;
using Newtonsoft.Json;
using UnityEngine;

namespace BroMakerLib.Vanilla.Passives
{
    /// <summary>
    /// Broden's double-tap-down teleport. Its forward half starts at `animationColumn`, which its reverse half ignores, and `animationFrameCount` is the step the teleport ends
    /// on, no earlier than the midpoint, counting the steps `midAnimationFrameSkip` skips.
    /// </summary>
    [PassivePreset("Broden")]
    [ConflictsWithPreset("SnakeBroskin")]
    public class BrodenPassive : PassiveAbility
    {
        protected override HeroType SourceBroType => HeroType.Broden;

        protected override bool IsOwnerRedundant(BroBase owner) => owner is Broden;

        /// <summary>Maximum time between two down-presses that counts as a double-tap, in seconds.</summary>
        public float doubleTapWindow = 0.2f;

        /// <summary>Upward speed the bro is set to at the midpoint of the teleport.</summary>
        public float teleportYBoost = 160f;

        /// <summary>Column the reverse half of the teleport counts down from, its first `midAnimationFrameSkip` frames skipped.</summary>
        public int reverseAnimationColumn;

        /// <summary>Number of frames in the forward half of the teleport animation.</summary>
        public int forwardFrameCount;

        /// <summary>Frames skipped at the midpoint of the teleport animation.</summary>
        public int midAnimationFrameSkip;

        /// <summary>
        /// Reach ahead of the bro, and up or down, of the close-range search for a mook to teleport to, in world units from a point 7 units ahead of the bro. A mook is also
        /// skipped when its distance ahead plus its distance up or down reaches this value plus 1, so the farther ahead a mook is, the closer to the bro's height it must be.
        /// </summary>
        public float searchRangeNear = 32f;

        /// <summary>
        /// Reach ahead of the bro of the far-range search for a mook to teleport to, in world units from a point 7 units ahead of the bro. A mook is also skipped when its distance
        /// ahead plus its distance up or down reaches 1 more than the larger of this and `searchRangeFarY`.
        /// </summary>
        public float searchRangeFarX = 90f;

        /// <summary>
        /// Reach up or down of the far-range search for a mook to teleport to, in world units from the bro's height. A mook is also skipped when its distance up or down plus its
        /// distance ahead of a point 7 units ahead of the bro reaches 1 more than the larger of this and `searchRangeFarX`, so raising this value doesn't move that cutoff while it
        /// stays at or below `searchRangeFarX`.
        /// </summary>
        public float searchRangeFarY = 44f;

        /// <summary>Duration after teleport during which nearby mooks are not alerted, in seconds.</summary>
        public float alertSuppressionTime = 0.5f;

        /// <summary>Sounds played at teleport start and end.</summary>
        public AudioClip[] teleportSounds;

        public BrodenPassive()
        {
            animationRow = 13;
            animationColumn = 1;
            animationFrameCount = 25;
            reverseAnimationColumn = 12;
            forwardFrameCount = 12;
            midAnimationFrameSkip = 5;
            frameRate = 0.025f;
        }

        /// <summary>True while the teleport animation is playing.</summary>
        public bool Teleporting => teleporting;

        [JsonIgnore] private bool teleporting;
        [JsonIgnore] private int teleportFrame;
        [JsonIgnore] private float lastDownPressTime;

        private static readonly Vector2[] teleportStepOffsets =
        {
            new Vector2(60f, 0f), new Vector2(60f, 16f), new Vector2(60f, -16f),
            new Vector2(44f, 0f), new Vector2(44f, 16f), new Vector2(44f, -16f),
            new Vector2(72f, 0f), new Vector2(72f, 16f), new Vector2(72f, -16f),
            new Vector2(88f, 0f), new Vector2(28f, 0f), new Vector2(12f, 0f), new Vector2(6f, 0f)
        };

        protected override void CacheSoundsFromPrefab()
        {
            base.CacheSoundsFromPrefab();
            Broden sourceBro = HeroController.GetHeroPrefab(SourceBroType) as Broden;
            if (sourceBro == null)
            {
                return;
            }
            if (teleportSounds == null)
            {
                teleportSounds = sourceBro.soundHolder.attackSounds.CloneArray();
            }
        }

        public override void HandleAfterCheckInput()
        {
            if (owner.down && !owner.wasDown && owner.actionState != ActionState.ClimbingLadder)
            {
                if (Time.realtimeSinceStartup - lastDownPressTime < doubleTapWindow)
                {
                    teleporting = true;
                    teleportFrame = 0;
                    owner.invulnerable = true;
                    hero.FrameRate = frameRate;
                    hero.ChangeFrame();
                    sound.PlaySoundEffectAt(teleportSounds, 0.3f, owner.transform.position, 0.5f, true, false, false, 0f);
                }
                lastDownPressTime = Time.realtimeSinceStartup;
            }
        }

        public override bool HandleChangeFrame()
        {
            if (!teleporting)
            {
                return base.HandleChangeFrame();
            }

            hero.FrameRate = frameRate;
            hero.DeactivateGun();
            teleportFrame++;
            int midpointFrame = Mathf.Max(forwardFrameCount, 1);
            if (teleportFrame <= forwardFrameCount)
            {
                hero.Sprite.SetLowerLeftPixel((float)((animationColumn + teleportFrame - 1) * hero.SpritePixelWidth), (float)(animationRow * hero.SpritePixelHeight));
            }
            else if (teleportFrame <= animationFrameCount)
            {
                hero.Sprite.SetLowerLeftPixel((float)((reverseAnimationColumn - (teleportFrame - midpointFrame - 1)) * hero.SpritePixelWidth),
                    (float)(animationRow * hero.SpritePixelHeight));
            }

            if (teleportFrame == midpointFrame)
            {
                teleportFrame += Mathf.Max(midAnimationFrameSkip, 0);
                owner.yI = teleportYBoost;
                float sign = owner.transform.localScale.x;
                Mook mook = Map.GetNearbyMook(searchRangeNear, searchRangeNear, X + (sign * 7f), Y, (int)sign, false);
                if (mook == null)
                {
                    mook = Map.GetNearbyMook(searchRangeFarX, searchRangeFarY, X + (sign * 7f), Y, (int)sign, false);
                }

                if (mook != null)
                {
                    Map.ForgetPlayer(PlayerNum, X, Y, 48f, true, false);
                    if (!Map.IsBlockSolid(mook.X + (sign * 24f), mook.Y + 1f) && Map.IsBlockSolid(mook.X + (sign * 22f), mook.Y - 8f))
                    {
                        owner.X = mook.X + (sign * 24f);
                        owner.Y = mook.Y;
                    }
                    else if (!Map.IsBlockSolid(mook.X + (sign * 14f), mook.Y + 1f) && Map.IsBlockSolid(mook.X + (sign * 13f), mook.Y - 8f))
                    {
                        owner.X = mook.X + (sign * 14f);
                        owner.Y = mook.Y;
                    }
                    else
                    {
                        owner.X = mook.X + (sign * 8f);
                        owner.Y = mook.Y;
                    }
                    owner.xI = sign * -0.01f;
                    owner.xIBlast = 0f;
                    owner.CallMethod("CheckFacingDirection");
                }
                else
                {
                    for (int i = 0; i < teleportStepOffsets.Length; i++)
                    {
                        Vector2 step = teleportStepOffsets[i];
                        if (Map.IsBlockEmpty(Map.GetCollumn(X + step.x), Map.GetRow(Y + step.y)))
                        {
                            owner.X += sign * step.x;
                            owner.Y += step.y;
                            break;
                        }
                    }
                }
            }

            if (teleportFrame >= Mathf.Max(animationFrameCount, midpointFrame))
            {
                owner.invulnerable = false;
                teleporting = false;
                lastDownPressTime = 0f;
                owner.SetFieldValue("lastAlertTime", Time.time + alertSuppressionTime);
                sound.PlaySoundEffectAt(teleportSounds, 0.1f, owner.transform.position, 0.66f, true, false, false, 0f);
                hero.ActivateGun();
            }
            return false;
        }

        public override void Cleanup()
        {
            if (!teleporting)
            {
                return;
            }
            teleporting = false;
            if (owner == null)
            {
                return;
            }
            owner.invulnerable = false;
            hero.ActivateGun();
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
    }
}
