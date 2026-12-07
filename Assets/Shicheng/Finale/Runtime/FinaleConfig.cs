using System;
using System.Collections.Generic;
using KuriSubtitle;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.InputSystem;

namespace FarmSide.Finale
{
    /// <summary>Finale chase difficulty preset (Normal uses the Inspector fields; Demo/Hard override select pacing values).</summary>
    public enum FinaleDifficulty { Demo, Normal, Hard }

    /// <summary>Whether the tutorial robot wakes on leaving the safe zone (Batch 4).</summary>
    public enum TutorialRobotMode { None, FirstRoundOnly, EveryRound }

    /// <summary>Resolved pacing values for the active <see cref="FinaleDifficulty"/> preset.</summary>
    public struct FinaleEffectivePacing
    {
        public float CreepMaxMultiplier;
        public int MaxChasing;
        public float RespawnIntervalMin;
        public float RespawnIntervalMax;
        public float ReachSeconds;
        public TutorialRobotMode TutorialMode;
    }

    /// <summary>
    /// Every tunable number and text of the finale (room layout, props, doors, darkness, flashlight, chasers, flow,
    /// clues). Asset: Assets/Shicheng/Finale/Data/FinaleConfig.asset (created by the FarmSide/Finale menus when missing).
    /// Room layout coordinates are local to Generated: X -width/2..width/2, Z 0 (entrance wall)..length (exit wall), floor y = 0.
    /// F1.5 note: fields whose default changed were renamed (darkFog*, characterNames, ...) so an F1 asset picks up the
    /// new defaults instead of keeping the old serialized values.
    /// </summary>
    [CreateAssetMenu(fileName = "FinaleConfig", menuName = "FarmSide/Finale Config")]
    public class FinaleConfig : ScriptableObject
    {
        [Header("Ending B presentation")]
        public GameObject endingBSet;
        public AudioClip sealDoorClose, sealHammer, sealTape, sealFinalHit;
        [Tooltip("Session E: full-screen Ending B credits (FarmSide/Tools/Build/Finale/Setup Ending B Credits Rig).")]
        public EndingBCreditsRig endingBCreditsRig;
        [Tooltip("Session E: seconds the sealed door stays in view after the last sealing sound, before the cut to black.")]
        [Min(0f)] public float endingBSealHold = 1f;

        /// <summary>Hard limit of robots alive at once (Finale.md M7.3 totalCap = 12).</summary>
        public const int RobotLimit = 12;
        /// <summary>UV notes are signed by this many names: #1-#3, then the deaths before the Finale (cycled). M7.4 (P3) replaces it.</summary>
        public const int UVSignerCount = 4;
        public const int LastWordsLimit = 6;
        public const int UVNoteCount = 6;
        public const string ReturnedName = "Sora";

        /// <summary>One prop prefab instance placed by Build Finale Scene (prefab = file name under Finale/Props).</summary>
        [Serializable]
        public struct PropPlacement
        {
            public string prefab;
            [Tooltip("Room layout coordinates. y = height of the prefab pivot (0 = on the floor; ceiling props use the mount height).")]
            public Vector3 position;
            public Vector3 euler;
            public float scale;

            public PropPlacement(string p, float x, float y, float z, float yaw, float s = 1f, float pitch = 0f, float roll = 0f)
            {
                prefab = p;
                position = new Vector3(x, y, z);
                euler = new Vector3(pitch, yaw, roll);
                scale = s;
            }
        }

        /// <summary>A painted message (ordinary paint: visible under white light). Rendered as "text —signer".</summary>
        [Serializable]
        public struct WallMessage
        {
            [TextArea] public string text;
            public string signer;
            [Tooltip("Left end of the line in room layout coordinates.")]
            public Vector3 position;
            [Tooltip("Text faces along its rotated -Z (it is read from the side its forward points away from).")]
            public Vector3 euler;
            public float fontSize;

            public WallMessage(string t, string s, Vector3 p, Vector3 e, float size)
            {
                text = t;
                signer = s;
                position = p;
                euler = e;
                fontSize = size;
            }
        }

        [Serializable]
        public struct UVNotePlacement
        {
            [TextArea] public string text;
            [Min(0)] public int signerIndex;
            [Tooltip("Centre in room layout coordinates. The rotated -Z axis faces the reader.")]
            public Vector3 position;
            public Vector3 euler;
            [Min(0.01f)] public float width;

            public UVNotePlacement(string text, int signerIndex, Vector3 position, Vector3 euler, float width)
            {
                this.text = text;
                this.signerIndex = signerIndex;
                this.position = position;
                this.euler = euler;
                this.width = width;
            }
        }

        // ================================================================== room (Build Finale Scene)

        [Header("Room layout (local to Generated)")]
        public float roomWidth = 15f;
        public float roomLength = 27f;
        public float ceilingHeight = 2.6f;
        public float wallThickness = 0.3f;
        [Tooltip("Entry doorway in the near wall (z = 0). Must match Yunfan's basement door.")]
        public float entryDoorCenterX = -6f;
        public float entryDoorWidth = 1.2f;
        public float entryDoorHeight = 2.2f;
        [Tooltip("The two light doors look the same except for their colour: the exit doorway uses the entry size.")]
        public bool exitMatchesEntrySize = true;
        [Tooltip("Exit doorway, centred in the far wall (z = length); only used when exitMatchesEntrySize is off.")]
        public float exitDoorWidth = 1.4f;
        public float exitDoorHeight = 2.4f;
        public Vector3 entrancePoint = new Vector3(-6f, 0f, 1.5f);
        public Vector3 exitPoint = new Vector3(0f, 0f, 26f);
        [Tooltip("Depth of the entry trigger (Idle -> Running), from the doorway into the room.")]
        public float entryTriggerDepth = 1.5f;
        [Tooltip("Depth of the exit trigger, inside the exit doorway.")]
        public float exitTriggerDepth = 1f;
        [Tooltip("Depth of the return trigger (the warm door), from the doorway into the room.")]
        public float returnTriggerDepth = 1f;

        public float ExitDoorWidth => exitMatchesEntrySize ? entryDoorWidth : exitDoorWidth;
        public float ExitDoorHeight => exitMatchesEntrySize ? entryDoorHeight : exitDoorHeight;

        [Header("Layout: structure")]
        [Tooltip("Free-standing pillars (x, z), the F1 positions. Keep two routes >= 1.5 m wide and 5 m around the entrance / exit clear.")]
        public List<Vector2> pillarPositions = new List<Vector2>
        {
            new Vector2(-4.0f, 8.0f), new Vector2(3.0f, 8.0f), new Vector2(-5.0f, 14.0f),
            new Vector2(4.5f, 14.0f), new Vector2(-1.0f, 20.0f), new Vector2(5.0f, 20.5f),
        };
        [Tooltip("Wall pilasters every this many metres (skipped at doorways, niches and the name wall).")]
        public float pilasterSpacing = 3f;
        [Tooltip("Ceiling I-beams across X every this many metres, starting at beamStartZ.")]
        public float beamSpacing = 3f;
        public float beamStartZ = 1.5f;
        [Tooltip("Two ceiling pipe runs along Z (x of each run).")]
        public List<float> ceilingPipeX = new List<float> { -5.8f, 3.8f };
        public float ceilingPipeY = 2.45f;
        [Tooltip("Minimum clearance below decorative hanging bulbs and chains.")]
        public float ceilingHangingClearance = 2.3f;
        [Tooltip("Hazard stripe band around the walls (bottom / top height).")]
        public float stripeBottom = 0.9f;
        public float stripeTop = 1.1f;
        [Tooltip("Centres (z) of the display niches in the left wall; each holds a SpawnAnchor.")]
        public List<float> nicheZ = new List<float> { 7.5f, 10.5f, 13.5f, 16.5f, 19.5f };
        public Color concreteTint = new Color(0.78f, 0.78f, 0.76f);
        public Color floorTint = new Color(0.55f, 0.55f, 0.53f);
        [Tooltip("Validate Finale Layout: x of the straight routes (entrance to exit) that must stay >= routeCheckWidth wide.")]
        public List<float> routeCheckX = new List<float> { -2.5f, 1.15f };
        public float routeCheckWidth = 1.5f;

        [Header("Layout: props and details (prefab name under Finale/Props)")]
        public List<PropPlacement> props = new List<PropPlacement>
        {
            // right wall workshop (z 7-13) and the operating table (z ~14)
            new PropPlacement("Workbench", 7.15f, 0f, 7.6f, -90f),
            new PropPlacement("Pegboard", 7.5f, 0f, 7.6f, -90f),
            new PropPlacement("Crate", 7.05f, 0f, 10.6f, -85f),
            new PropPlacement("Crate", 7.0f, 0f, 11.35f, -95f),
            new PropPlacement("Crate", 7.05f, 0.8f, 10.75f, -70f, 0.7f),
            new PropPlacement("OperatingTable", 6.5f, 0f, 14.0f, 0f),
            new PropPlacement("Crate", 6.7f, 0f, 18.6f, 30f),
            // the four F1 shelves, replaced
            new PropPlacement("CrateStack", -0.6f, 0f, 11.0f, 8f),
            new PropPlacement("ConveyorSegment", -5.0f, 0f, 16.5f, 0f),
            new PropPlacement("FallenCabinet", 3.4f, 0f, 17.0f, 0f),
            new PropPlacement("Barrel", -4.6f, 0f, 20.2f, 10f),
            new PropPlacement("Barrel", -5.3f, 0f, 20.5f, 75f),
            new PropPlacement("Barrel", -4.8f, 0f, 21.0f, 140f),
            // ceiling
            new PropPlacement("HangingBulb", -4.5f, 4.10f, 3.2f, 0f),
            new PropPlacement("HangingBulb", 1.5f, 4.00f, 4.8f, 40f),
            new PropPlacement("HangingBulb", -2.0f, 4.15f, 8.6f, 80f),
            new PropPlacement("HangingBulb", 4.2f, 4.00f, 10.4f, 10f),
            new PropPlacement("HangingBulb", -5.6f, 4.05f, 12.2f, 60f),
            new PropPlacement("HangingBulb", 0.8f, 4.10f, 14.6f, 20f),
            new PropPlacement("HangingBulb", -3.0f, 4.00f, 18.0f, 70f),
            new PropPlacement("HangingBulb", 3.0f, 4.15f, 21.4f, 30f),
            new PropPlacement("HangingBulb", -0.8f, 4.05f, 24.6f, 50f),
            new PropPlacement("HangingChain", -1.0f, 4.0f, 6.4f, 0f),
            new PropPlacement("HangingChain", 5.2f, 4.0f, 12.6f, 35f),
            new PropPlacement("HangingChain", -4.0f, 4.0f, 15.4f, 70f),
            new PropPlacement("HangingChain", 2.4f, 4.0f, 18.8f, 15f),
            new PropPlacement("HangingChain", -2.6f, 4.0f, 23.0f, 50f),
            // pipes along the bottom of the walls
            new PropPlacement("PipeRun", 7.42f, 0.25f, 15.5f, 0f),
            new PropPlacement("PipeRun", 7.42f, 0.25f, 21.0f, 0f),
            new PropPlacement("PipeRun", -7.42f, 0.30f, 21.0f, 0f),
            new PropPlacement("PipeRun", -4.0f, 0.25f, 0.08f, 90f),
            new PropPlacement("PipeRun", 2.0f, 0.30f, 26.92f, 90f),
            // floor details: robot parts
            new PropPlacement("RobotPart_Arm", -2.6f, 0f, 7.2f, 40f),
            new PropPlacement("RobotPart_Head", 1.1f, 0f, 9.4f, 120f),
            new PropPlacement("RobotPart_Torso", -3.9f, 0f, 10.5f, -30f),
            new PropPlacement("RobotPart_Arm", 2.2f, 0f, 12.3f, 200f),
            new PropPlacement("RobotPart_Head", -1.9f, 0f, 13.6f, 15f),
            new PropPlacement("RobotPart_Arm", 5.6f, 0f, 11.8f, 75f),
            new PropPlacement("RobotPart_Torso", 1.0f, 0f, 15.2f, 160f),
            new PropPlacement("RobotPart_Head", -6.2f, 0f, 15.3f, 260f),
            new PropPlacement("RobotPart_Arm", -3.1f, 0f, 18.4f, -110f),
            new PropPlacement("RobotPart_Head", 3.9f, 0f, 19.0f, 30f),
            new PropPlacement("RobotPart_Torso", 6.0f, 0f, 16.5f, 95f),
            new PropPlacement("RobotPart_Arm", -1.8f, 0f, 21.4f, 10f),
            new PropPlacement("RobotPart_Head", 2.6f, 0f, 22.6f, 300f),
            // floor details: stains and drains
            new PropPlacement("OilStain", -5.2f, 0f, 2.6f, 20f, 1.3f),
            new PropPlacement("OilStain", 0.8f, 0f, 3.4f, 110f, 1.0f),
            new PropPlacement("OilStain", -1.2f, 0f, 9.0f, 200f, 1.5f),
            new PropPlacement("OilStain", 3.6f, 0f, 12.8f, 60f, 1.1f),
            new PropPlacement("OilStain", 6.4f, 0f, 8.2f, 300f, 1.4f),
            new PropPlacement("OilStain", -4.2f, 0f, 17.8f, 150f, 1.2f),
            new PropPlacement("OilStain", 1.4f, 0f, 19.8f, 80f, 1.0f),
            new PropPlacement("OilStain", -0.4f, 0f, 24.5f, 240f, 1.3f),
            new PropPlacement("DrainGrate", -2.5f, 0f, 3.0f, 0f),
            new PropPlacement("DrainGrate", 0.0f, 0f, 13.5f, 90f),
            new PropPlacement("DrainGrate", 0.5f, 0f, 24.0f, 0f),
            // standby LEDs next to the machines (tiny emissive dots, not lights)
            new PropPlacement("StandbyLED", 6.95f, 0.91f, 8.2f, -90f, 1f, -90f),
            new PropPlacement("StandbyLED", 6.34f, 0.35f, 14.3f, -90f),
            new PropPlacement("StandbyLED", -4.6f, 0.55f, 15.6f, 90f),
            new PropPlacement("StandbyLED", 3.9f, 0.51f, 16.9f, 0f, 1f, -90f),
            new PropPlacement("StandbyLED", -6.9f, 1.6f, 12.95f, 90f),
        };

        // ================================================================== doors

        [Header("Light doors (same size and brightness, only the colour differs)")]
        [Tooltip("The warm door the entrance turns into (the way back).")]
        public Color returnDoorColor = new Color32(0xFF, 0xB7, 0x66, 0xFF);
        [Tooltip("The cold white exit at the far end.")]
        public Color exitDoorColor = new Color32(0xE8, 0xF1, 0xFF, 0xFF);
        [Tooltip("HDR multiplier of the door planes.")]
        public float doorGlowIntensity = 3f;
        public float doorLightIntensity = 1.2f;
        [Tooltip("Point light range of each door (keep <= 3.5 m).")]
        public float doorLightRange = 3f;
        [Tooltip("The entrance lights up the first time the camera is deeper than this (local z).")]
        public float returnDoorLightZ = 5f;
        public float returnDoorLightSeconds = 1.5f;

        [Header("Entry gate")]
        public float gateFrameWidth = 0.15f;
        public float gateFrameDepth = 0.12f;
        public float gateLeafDepth = 0.06f;
        public float gateLeafClearance = 0.01f;
        public Vector3 gateLockSize = new Vector3(0.10f, 0.15f, 0.04f);
        public float gateLockHeight = 1.05f;
        public float gateLockInset = 0.15f;
        [Tooltip("Key detection and hover-snap radius around the lock seat.")]
        public float gateSocketRadius = 0.18f;
        public string gateKeyId = "basement";
        public float gateHandDistance = 0.15f;
        public float gateHeadDistance = 0.6f;
        public float gateHeadFacingDot = 0.5f;
        public float gateOpenSeconds = 1.2f;
        public float gateOpenAngle = 100f;
        public Vector2 GateFrameOuterSize => new Vector2(entryDoorWidth + 2f * gateFrameWidth, entryDoorHeight + gateFrameWidth);
        public float basementOpeningClearance = 0.02f;
        public Vector2 BasementOpeningSize => GateFrameOuterSize + Vector2.one * (2f * basementOpeningClearance);
        public string gateLockedText = "It's locked.";
        public float gateVoiceCooldown = 6f;

        [Header("Darkness threshold")]
        [Tooltip("Stop this far outside the entry gate plane until the held flashlight is on.")]
        [Min(0.01f)] public float darknessThresholdSetback = 0.05f;
        public string darknessThresholdNoFlashlightText = "It's too dark. I need a flashlight.";
        public string darknessThresholdFlashlightOffText = "I should turn on the flashlight first.";

        [Header("Key")]
        public Vector3 keyBowSize = new Vector3(0.055f, 0.008f, 0.035f);
        public Vector3 keyStemSize = new Vector3(0.014f, 0.008f, 0.065f);
        public Vector3 keyToothSize = new Vector3(0.020f, 0.008f, 0.012f);
        public float keyMass = 0.06f;

        [Header("Inner voice")]
        public SubtitleStyle innerVoiceSubtitleStyle;
        public Color innerVoiceColor = new Color32(0xBF, 0xD8, 0xFF, 0xFF);
        [Min(0.1f)] public float innerVoiceDistance = 1.4f;
        public float innerVoiceHeightOffset = -0.15f;

        [Header("Tunneling vignette")]
        public GameObject tunnelingVignettePrefab;
        [Range(0f, 1f)] public float vignetteAperture = 0.7f;
        [Range(0f, 1f)] public float vignetteFeathering = 0.2f;
        public float vignetteEaseIn = 0.3f;
        public float vignetteEaseOut = 0.3f;

        [Header("Restart")]
        public float restartHoldSeconds = 2f;
        public Vector3 restartRingOffset = new Vector3(0.085f, 0.004f, 0f);
        public float restartRingRadius = 0.017f;
        public float restartRingWidth = 0.003f;
        public int restartRingSegments = 32;

        public enum ChaserMode { Normal, Peaceful, None }

        [Header("Debug (Editor and Development Build only)")]
        public ChaserMode chaserMode;
        public bool invincible;
        public bool skipGateRequirements;
        public bool skipDarknessThreshold;
        public bool devStartAtGate;
        public bool devStartWithKeyInserted;
        public bool devStartFlashlightOn = true;
        public float devGateStartDistance = 2f;
        public Vector3 devKeyAtFeetOffset = new Vector3(0.25f, 0.12f, 0.35f);
        public Vector3 devApronSize = new Vector3(3f, 0.3f, 3f);
        public string keyboardRestart = "<Keyboard>/home";
        public Key debugChaserKey = Key.Digit8;
        public Key debugInvincibleKey = Key.Digit9;
        public Key debugLiquidationKey = Key.Digit0;
        public Key debugOverlayKey = Key.F11;
        public Key debugCaughtKey = Key.Digit1;
        public Key debugEscapeKey = Key.Digit2;
        public Key debugRespawnKey = Key.Digit3;
        public Key debugFreezeKey = Key.Digit4;
        public Key debugNoiseKey = Key.Digit5;
        public Key debugReturnLightKey = Key.Digit6;
        public Key debugReturnKey = Key.Digit7;
        public Key debugSurgeKey = Key.G;
        public string debugPrefix = "DEBUG: ";
        public string debugSkipGateLabel = "Gate requirements skipped";
        public string debugStartAtGateLabel = "Start at gate";
        public string debugStandaloneLabel = "Standalone test";
        public string debugFreezeLabel = "Freeze all";
        public string debugInvincibleLabel = "Invincible";
        public string debugChaserLabel = "Chasers";
        public string debugGateLabel = "Gate";
        public string debugFlashLabel = "Flash";
        public string debugStunnedLabel = "stunned";
        public string debugControls = "F11 hide · Ctrl+0 simulate death · 1 caught (death cam) · 2 escape · 3 respawn · 4 freeze all · 5 noise · 6 light return door · 7 return ending · 8 chaser mode · 9 invincible · Ctrl+G surge";
        public string debugUVNotesLabel = "UV notes read";
        public string debugLastWordsLabel = "Last words written";
        public string debugNamePoolLabel = "Name pool position";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool DebugEnabled => true;
#else
        public static bool DebugEnabled => false;
#endif
        public bool SkipGateRequirements => DebugEnabled && skipGateRequirements;
        public bool SkipDarknessThreshold => DebugEnabled && skipDarknessThreshold;

        [HideInInspector] public int sessionAConfigVersion;

        // ================================================================== safe zone

        [Header("Safe zone (in front of the entrance; not on the NavMesh)")]
        [Tooltip("Depth from the entry wall; the whole room width.")]
        public float safeZoneDepth = 4f;
        [Tooltip("A chasing robot this close to the safe zone (while the player is inside) stops and waits.")]
        public float waitEdgeDistance = 1.2f;
        [Tooltip("Degrees per second a waiting robot turns to face the player.")]
        public float waitTurnSpeed = 120f;
        [Tooltip("Radius used to find the NavMesh point nearest to a player standing inside the safe zone.")]
        public float safeZoneSampleRadius = 8f;

        // ================================================================== flashlight

        [Header("Flashlight")]
        public float beamSpotAngle = 32f;
        public float beamIntensity = 8f;
        public Color beamWhiteColor = new Color(1f, 0.96f, 0.88f);
        [Tooltip("Shadows keep the light and the light test consistent (needs additional light shadows in the URP asset).")]
        public LightShadows beamShadows = LightShadows.Hard;
        [Tooltip("URP shadow resolution tier: 0 Low, 1 Medium, 2 High.")]
        [Range(0, 2)] public int beamShadowTier = 1;
        public float beamShadowNearPlane = 0.1f;
        [Tooltip("Focus (secondary button held): narrower and longer.")]
        public float focusSpotAngle = 16f;
        public float focusRange = 18f;
        public float focusIntensityMultiplier = 1.4f;
        [Tooltip("How fast the beam blends between normal and focus (per second, 0-1 lerp factor scale).")]
        public float focusBlendSpeed = 8f;
        public Color uvColor = new Color(0.55f, 0.25f, 1f);
        [Range(0.01f, 0.99f)] public float beamInnerAngleRatio = 0.6f;
        public float uvIntensityMultiplier = 0.35f;
        [Tooltip("UV light freezes chasers too (default false: reading messages in UV is a risk).")]
        public bool uvFreezes = false;
        [Tooltip("Layers that can block the beam. Player rig, flashlights and chasers are ignored in code as well.")]
        public LayerMask beamBlockMask = ~0;
        public float beamNarrowAngle = 18f;
        public float beamWideAngle = 45f;
        public float beamNarrowRange = 18f;
        public float beamWideRange = 9f;
        public float DefaultBeamAngle => Mathf.Lerp(beamNarrowAngle, beamWideAngle, DefaultBeamWidth);
        public float DefaultBeamRange => Mathf.Lerp(beamNarrowRange, beamWideRange, DefaultBeamWidth);
        public float DefaultBeamWidth => Mathf.InverseLerp(beamNarrowAngle, beamWideAngle, beamSpotAngle);
        [Range(0f, 1f)] public float beamWidthDeadzone = 0.15f;
        public float beamWidthAdjustSpeed = 0.8f;
        public float flashSeconds = 0.15f;
        public float flashSpotAngle = 60f;
        public float flashRange = 8f;
        public float flashIntensityMultiplier = 4f;
        public float flashStunSeconds = 2.5f;
        public float flashCooldown = 8f;
        public string keyboardPrimary = "<Keyboard>/rightBracket";
        public string keyboardSecondary = "<Keyboard>/leftBracket";
        public string keyboardToggle = "<Keyboard>/backquote";
        public string keyboardFlash = "<Keyboard>/insert";
        public string keyboardBeamNarrow = "<Keyboard>/minus";
        public string keyboardBeamWiden = "<Keyboard>/equals";
        [Tooltip("Attached mode: extra offset of the grip point relative to the controller.")]
        public Vector3 attachLocalPosition = Vector3.zero;
        public Vector3 attachLocalEuler = Vector3.zero;

        // ================================================================== chasers

        [Header("Chasers: movement (speed = robotReferenceSpeed x layer multiplier, Finale.md M7.3)")]
        [Tooltip("Speed of multiplier 1.0 (m/s). The design says 'relative to the player'; the XR continuous move is 2.5 m/s, " +
                 "so 1.0 keeps the old difficulty (robots 0.75-1.15 m/s). Set it to the player's move speed to follow the design literally.")]
        [Min(0.05f)] public float robotReferenceSpeed = 1f;
        [Tooltip("A layer (#1, #2 + Tea deaths): stained, old porcelain.")]
        [Min(0f)] public float layerASpeed = 1.15f;
        [Tooltip("B layer (#3 + Chase 1 deaths): knife marks.")]
        [Min(0f)] public float layerBSpeed = 1f;
        [Tooltip("C layer (deaths inside the Finale): new and clean.")]
        [Min(0f)] public float layerCSpeed = 0.75f;
        [Tooltip("Each robot's speed is varied by up to +- this fraction so they do not move in lockstep.")]
        [Range(0f, 0.2f)] public float speedJitter = 0.05f;
        [Tooltip("Walk animation speed at Animator.speed = 1 (m/s). 0 = measure it from the clip.")]
        public float walkAnimBaseSpeed = 0f;
        [Tooltip("Initial facing: toward the entrance +- this many degrees.")]
        public float initialYawSpread = 60f;
        public float repathInterval = 0.25f;
        [Tooltip("Speed of a robot stepping out of its niche onto the NavMesh when it wakes (m/s).")]
        public float stepOutSpeed = 1f;

        [Header("Chasers: waking, freezing, catching")]
        public float wakeDistance = 3f;
        public float noiseWakeDistance = 8f;
        public float unfreezeDelay = 0.25f;
        public float catchDistance = 0.7f;
        public float catchHeight = 1.5f;
        [Tooltip("Fallback light-check points above the root when the Humanoid bones are missing.")]
        public float headFallbackHeight = 1.55f;
        public float chestFallbackHeight = 1.2f;

        [Header("Chasers: counts (Finale.md M7.3; names and deaths come from SunshineRegistry)")]
        [Tooltip("A layer: #1, #2 + Tea deaths of this run (at most teaExtraCap of them); at most this many robots.")]
        [Min(0)] public int layerACap = 3;
        [Tooltip("A layer: Tea deaths add at most this many robots (later Tea deaths only reach the name wall and the graveyard).")]
        [Min(0)] public int teaExtraCap = 1;
        [Tooltip("A + B robots at the entrance: at most this many (A takes its places first).")]
        [Min(0)] public int entryCap = 6;
        [Tooltip("A + B + C: at most this many (each Finale death adds a C robot until then).")]
        [Range(1, RobotLimit)] public int totalCap = RobotLimit;
        [Tooltip("Hard cap of robots alive at once, including the ones spawned behind the player (lower it on Quest if needed).")]
        [Range(1, RobotLimit)] public int maxActive = RobotLimit;
        public int RobotCapacity => Mathf.Clamp(Mathf.Min(maxActive, totalCap), 1, RobotLimit);

        /// <summary>The caps for <see cref="FarmSide.Story.Identity.FinaleRoster"/>.</summary>
        public FarmSide.Story.Identity.FinaleRosterLimits RosterLimits => new FarmSide.Story.Identity.FinaleRosterLimits
        {
            aCap = layerACap,
            teaExtraCap = teaExtraCap,
            entryCap = entryCap,
            totalCap = RobotCapacity,
        };

        /// <summary>Speed multiplier of a layer (relative to <see cref="robotReferenceSpeed"/>).</summary>
        public float LayerSpeedMultiplier(FarmSide.Story.Identity.RobotLayer layer) => layer switch
        {
            FarmSide.Story.Identity.RobotLayer.A => layerASpeed,
            FarmSide.Story.Identity.RobotLayer.B => layerBSpeed,
            _ => layerCSpeed,
        };

        /// <summary>Walking speed of a robot of this layer (m/s), jitter 0 = exact.</summary>
        public float LayerSpeed(FarmSide.Story.Identity.RobotLayer layer, float jitter01 = 0.5f) =>
            Mathf.Max(0.05f, robotReferenceSpeed * LayerSpeedMultiplier(layer) * (1f + speedJitter * (jitter01 * 2f - 1f)));

        [Header("Chasers: spawning")]
        public float entranceClearRadius = 5f;
        public float exitClearRadius = 5f;
        public float minSpacing = 2.5f;
        public float occluderClearance = 0.8f;
        public int spawnAttempts = 200;
        [Tooltip("Layers counted as occluders for the clearance check (walls, pillars, props).")]
        public LayerMask occluderMask = ~0;
        [Tooltip("Share of the round's dormant robots placed on free SpawnAnchors (niches) first.")]
        [Range(0f, 1f)] public float anchorSpawnFraction = 0.4f;
        [Tooltip("Step used to push the death-spot robot out of the excluded areas, toward the room.")]
        public float deathSpotPushStep = 0.25f;
        [Min(0f)] public float deathSpotMinSpacing = 0.9f;

        [Header("Chasers: spawning behind the player")]
        public float respawnIntervalMin = 25f;
        public float respawnIntervalMax = 40f;
        [Tooltip("Spawn only where dot(camera forward, direction to spot) is below this.")]
        public float behindDot = -0.3f;
        public float behindDistanceMin = 6f;
        public float behindDistanceMax = 10f;

        [Header("Chasers: pacing, creep & pressure")]
        [Tooltip("Difficulty preset. Normal uses the Inspector fields below; Demo and Hard apply preset overrides without overwriting fields.")]
        public FinaleDifficulty difficulty = FinaleDifficulty.Normal;
        [Tooltip("Seconds of uninterrupted unlit chasing for Creep to ramp from 0 to 1.")]
        [Min(0.1f)] public float creepRampSeconds = 4f;
        [Tooltip("Speed multiplier at Creep = 1 (Normal; Demo = 1.4, Hard = 1.8).")]
        [Min(1f)] public float creepMaxMultiplier = 1.6f;
        [Tooltip("Half-angle (degrees) around the player camera forward within which an unobstructed robot counts as watched.")]
        [Range(0f, 180f)] public float watchedAngle = 50f;
        [Tooltip("Speed multiplier applied while the player is looking at the robot (Creep also pauses).")]
        [Range(0.1f, 1f)] public float watchedMultiplier = 0.6f;
        [Tooltip("Seconds between cached line-of-sight raycasts for the watched check per robot.")]
        [Min(0.02f)] public float watchedCheckInterval = 0.1f;
        [Tooltip("Hard upper bound on any robot's agent.speed (m/s); must stay below player run speed.")]
        [Min(0.1f)] public float maxRobotSpeed = 2.2f;
        [Tooltip("Maximum simultaneously full-speed chasing robots (Normal; Demo = 2, Hard = 4).")]
        [Min(1)] public int maxChasing = 3;
        [Tooltip("Speed multiplier for chasing robots beyond the maxChasing slot cap (their Creep also pauses).")]
        [Range(0.1f, 1f)] public float overflowMultiplier = 0.4f;
        [Tooltip("Behind-player respawn pauses when at least respawnPauseNearCount chasing robots are within this horizontal radius (m).")]
        [Min(0f)] public float respawnPauseRadius = 4f;
        [Tooltip("Number of nearby chasing robots within respawnPauseRadius that pauses behind-player respawn.")]
        [Min(1)] public int respawnPauseNearCount = 2;
        [Tooltip("Seconds after waking from a death during which behind-player respawn is suppressed.")]
        [Min(0f)] public float respawnGraceAfterDeath = 15f;
        [Tooltip("Half-angle (degrees) around the player-to-exit direction where behind-player respawn candidates are rejected.")]
        [Range(0f, 180f)] public float respawnExitConeAngle = 45f;
        [Tooltip("Reach wind-up duration before a catch resolves (Normal; Demo = 0.6, Hard = 0.3; used in Batch 2).")]
        [Min(0.05f)] public float reachSeconds = 0.4f;
        [Tooltip("Extra servo and footstep volume fraction at Creep = 1 (1 + boost * Creep).")]
        [Min(0f)] public float creepAudioVolumeBoost = 0.2f;
        [Tooltip("Extra servo and footstep pitch fraction at Creep = 1 (1 + boost * Creep).")]
        [Min(0f)] public float creepAudioPitchBoost = 0.15f;

        [Header("Chasers: reaching (fair catch wind-up)")]
        [Tooltip("Horizontal distance (m) at which a chasing robot starts its Reaching wind-up.")]
        [Min(0.1f)] public float reachDistance = 1.3f;
        [Tooltip("Maximum horizontal distance (m) at the end of Reaching to count as a catch.")]
        [Min(0.1f)] public float reachCatchDistance = 0.8f;
        [Tooltip("Movement speed multiplier while in the Reaching wind-up state.")]
        [Range(0.1f, 1f)] public float reachSpeedMultiplier = 0.5f;
        [Tooltip("Seconds for the fallback IK reach weight to ramp from 0 to 1 when no Reach clip exists.")]
        [Min(0.05f)] public float reachIkBlendSeconds = 0.25f;
        [Tooltip("Lateral offset (m) from the player's head center to each hand target for fallback IK reach.")]
        [Min(0.01f)] public float reachIkHeadSideOffset = 0.15f;

        [Header("Proximity feedback")]
        [Tooltip("Horizontal distance (m) within which the 2D heartbeat begins.")]
        [Min(0.5f)] public float heartbeatDistance = 4f;
        [Tooltip("Distance (m) at which heartbeat BPM and volume reach their maximum.")]
        [Min(0.1f)] public float heartbeatMinDistance = 1f;
        [Tooltip("Heartbeat tempo (BPM) at heartbeatDistance.")]
        [Min(20f)] public float heartbeatBpmMin = 60f;
        [Tooltip("Heartbeat tempo (BPM) at heartbeatMinDistance.")]
        [Min(20f)] public float heartbeatBpmMax = 120f;
        [Tooltip("Heartbeat volume at heartbeatDistance.")]
        [Range(0f, 1f)] public float heartbeatVolumeMin = 0.2f;
        [Tooltip("Heartbeat volume at heartbeatMinDistance.")]
        [Range(0f, 1f)] public float heartbeatVolumeMax = 0.6f;
        [Tooltip("Seconds for the heartbeat to fade out once no moving robot is within heartbeatDistance.")]
        [Min(0.05f)] public float heartbeatFadeOutSeconds = 1f;
        [Tooltip("Horizontal distance (m) within which heartbeat pulses send controller haptics.")]
        [Min(0.2f)] public float hapticDistance = 2.5f;
        [Tooltip("Distance (m) at which heartbeat haptic amplitude reaches its maximum.")]
        [Min(0.1f)] public float hapticMinDistance = 1f;
        [Tooltip("Duration (s) of each heartbeat haptic pulse.")]
        [Min(0.01f)] public float hapticBeatDuration = 0.05f;
        [Tooltip("Heartbeat haptic amplitude at hapticDistance.")]
        [Range(0f, 1f)] public float hapticStrengthMin = 0.1f;
        [Tooltip("Heartbeat haptic amplitude at hapticMinDistance.")]
        [Range(0f, 1f)] public float hapticStrengthMax = 0.45f;
        [Tooltip("Haptic scale for the controller on the opposite side of the nearest robot.")]
        [Range(0f, 1f)] public float hapticOffSideScale = 0.3f;
        [Tooltip("Both-controller haptic amplitude when a robot starts Reaching.")]
        [Range(0f, 1f)] public float reachHapticStrength = 0.8f;
        [Tooltip("Both-controller haptic duration (s) when a robot starts Reaching.")]
        [Min(0.01f)] public float reachHapticDuration = 0.15f;
        [Tooltip("Half-angle (degrees) outside camera forward required for the dark-red edge pulse to show.")]
        [Range(0f, 180f)] public float edgeOutOfViewAngle = 60f;
        [Tooltip("Horizontal distance (m) within which an out-of-view moving robot triggers the edge pulse.")]
        [Min(0.2f)] public float edgeDistance = 2.5f;
        [Tooltip("Peak alpha of the heartbeat-synced dark-red edge pulse.")]
        [Range(0f, 1f)] public float edgePulseMaxAlpha = 0.25f;
        [Tooltip("Decay duration (s) of each heartbeat edge pulse.")]
        [Min(0.05f)] public float edgePulseDecaySeconds = 0.35f;
        [Tooltip("Peak alpha of the dark-red edge flash when a robot starts Reaching.")]
        [Range(0f, 1f)] public float reachEdgeAlpha = 0.4f;
        [Tooltip("Decay duration (s) of the Reaching edge flash.")]
        [Min(0.05f)] public float reachEdgeDecaySeconds = 0.3f;
        [Tooltip("Tint colour of the proximity / death-cam peripheral edge vignette.")]
        public Color edgeDangerColor = new Color(0.45f, 0.02f, 0.02f, 1f);

        [Header("Death cam")]
        [Tooltip("Enable the VR-safe Death Cam beat before the death fade and name-wall reset. Off = legacy fade straight to black.")]
        public bool deathCamEnabled = true;
        [Tooltip("Duration (s) of the initial blink to black before placing the capturing robot in front of the player.")]
        [Min(0.01f)] public float blinkSeconds = 0.1f;
        [Tooltip("Duration (s) of the fade back in from the initial blink to reveal the capturing robot.")]
        [Min(0.01f)] public float deathCamFadeIn = 0.15f;
        [Tooltip("Target horizontal distance (m) from the player's head to place the capturing robot.")]
        [Min(0.1f)] public float deathCamDistance = 0.55f;
        [Tooltip("Minimum horizontal distance (m) when shortened by a wall in front of the player.")]
        [Min(0.1f)] public float deathCamMinDistance = 0.35f;
        [Tooltip("Half-angle (degrees) around the player's flat forward within which the robot stays along its original direction.")]
        [Range(0f, 180f)] public float deathCamKeepAngle = 40f;
        [Tooltip("Seconds to hold the grab reveal before fading out to black.")]
        [Min(0.1f)] public float deathCamHold = 1.35f;
        [Tooltip("Duration (s) of the slow fade to black at the end of the Death Cam.")]
        [Min(0.05f)] public float deathCamFadeOut = 0.6f;
        [Tooltip("URP ColorAdjustments saturation override applied during the Death Cam.")]
        [Range(-100f, 0f)] public float deathCamSaturation = -70f;
        [Tooltip("Seconds for the URP desaturation Volume weight to ramp from 0 to 1.")]
        [Min(0.01f)] public float deathCamDesatRampSeconds = 0.25f;
        [Tooltip("Alpha of the dark-red peripheral edge overlay held during the Death Cam.")]
        [Range(0f, 1f)] public float deathCamEdgeAlpha = 0.5f;
        [Tooltip("Initial strong both-hand haptic amplitude when the grab starts.")]
        [Range(0f, 1f)] public float deathCamHapticStrong = 0.8f;
        [Tooltip("Duration (s) of the initial strong grab haptic pulse.")]
        [Min(0.01f)] public float deathCamHapticStrongSeconds = 0.3f;
        [Tooltip("Follow-up sustained both-hand haptic amplitude after the initial grab pulse.")]
        [Range(0f, 1f)] public float deathCamHapticWeak = 0.3f;
        [Tooltip("Duration (s) of the follow-up sustained grab haptic pulse.")]
        [Min(0.01f)] public float deathCamHapticWeakSeconds = 0.5f;

        [Header("Chasers: pacing beats (tutorial & exit surge)")]
        [Tooltip("Distance (m) inward from entrancePoint used to pick the closest Dormant robot for the tutorial wake.")]
        [Min(0f)] public float tutorialTargetDistance = 6f;
        [Tooltip("Seconds the tutorial robot stays Frozen after its first Reaching completes instead of catching the player.")]
        [Min(0.1f)] public float tutorialFreezeSeconds = 2f;
        [Tooltip("Horizontal distance (m) to the exit at which the exit surge triggers once per round.")]
        [Min(0.5f)] public float surgeExitDistance = 8f;
        [Tooltip("Multiplier applied to creepMaxMultiplier for the remainder of the round after exit surge triggers (Normal 1.6 -> 1.8).")]
        [Min(1f)] public float surgeCreepScale = 1.125f;
        [Tooltip("Extra full-speed chasing slots added for the remainder of the round after exit surge triggers.")]
        [Min(0)] public int surgeExtraChasing = 2;

        /// <summary>Returns the active pacing parameters for <see cref="difficulty"/> without mutating Inspector fields.</summary>
        public FinaleEffectivePacing EffectivePacing()
        {
            switch (difficulty)
            {
                case FinaleDifficulty.Demo:
                    return new FinaleEffectivePacing
                    {
                        CreepMaxMultiplier = 1.4f,
                        MaxChasing = 2,
                        RespawnIntervalMin = 45f,
                        RespawnIntervalMax = 60f,
                        ReachSeconds = 0.6f,
                        TutorialMode = TutorialRobotMode.EveryRound,
                    };
                case FinaleDifficulty.Hard:
                    return new FinaleEffectivePacing
                    {
                        CreepMaxMultiplier = 1.8f,
                        MaxChasing = 4,
                        RespawnIntervalMin = 18f,
                        RespawnIntervalMax = 30f,
                        ReachSeconds = 0.3f,
                        TutorialMode = TutorialRobotMode.None,
                    };
                default:
                    return new FinaleEffectivePacing
                    {
                        CreepMaxMultiplier = creepMaxMultiplier,
                        MaxChasing = maxChasing,
                        RespawnIntervalMin = respawnIntervalMin,
                        RespawnIntervalMax = respawnIntervalMax,
                        ReachSeconds = reachSeconds,
                        TutorialMode = TutorialRobotMode.FirstRoundOnly,
                    };
            }
        }

        // ================================================================== flow

        [Header("Flow: fades and teleports")]
        public float fadeToBlackSeconds = 0.5f;
        public float fadeFromBlackSeconds = 0.5f;
        [Tooltip("Both endings: fade into the door's colour, then back.")]
        public float fadeToEndingSeconds = 1.5f;
        public float fadeFromEndingSeconds = 1.5f;
        public Color escapeFadeColor = new Color32(0xE8, 0xF1, 0xFF, 0xFF);
        public Color returnFadeColor = new Color32(0xFF, 0xC4, 0x85, 0xFF);
        [Tooltip("Distance of the fade quad in front of the camera (raised above the near clip plane if needed).")]
        public float fadeDistance = 0.1f;
        public string endingSpawnPointId = "ending_spawn";
        [Tooltip("Return ending spawn; falls back to endingSpawnPointId (with a warning).")]
        public string endingReturnSpawnPointId = "ending_return_spawn";
        public string endingFlashlightPointId = "ending_flashlight";

        // ================================================================== darkness

        [Header("Darkness (RenderSettings while the camera is in the room or the doorway area)")]
        public Color darkAmbientColor = Color.black;
        public float darkAmbientIntensity = 0f;
        [Tooltip("0 = porcelain does not reflect the skybox.")]
        public float darkReflectionIntensity = 0f;
        public Color darkFogColor = Color.black;
        public float darkFogDensity = 0.07f;
        public FogMode darkFogMode = FogMode.ExponentialSquared;
        [Tooltip("The dark area also covers this deep a strip outside the entry door.")]
        public float darkZoneDoorwayDepth = 4f;
        [Tooltip("Half width of that strip, around the entry door centre.")]
        public float darkZoneDoorwayHalfWidth = 2f;

        // ================================================================== clues: wrist tag

        [Header("Wrist tag (player, left controller)")]
        [Tooltip("Show the tag from the start of the game (later the NPC story ties it on day 1 and raises wrist_tag:attach).")]
        public bool wristTagShowFromStart = true;
        [Tooltip("Ring centre relative to the left controller.")]
        public Vector3 wristTagLocalPosition = new Vector3(0f, -0.03f, -0.11f);
        public Vector3 wristTagLocalEuler = Vector3.zero;
        public float tagRingRadius = 0.034f;
        public float tagRingWidth = 0.014f;
        public Vector3 tagPlateSize = new Vector3(0.056f, 0.028f, 0.003f);
        [Tooltip("Name text size on the player's tag (world font size; 0.1 ~ 1 cm).")]
        public float wristTagFontSize = 0.16f;
        [Tooltip("Faint self-lit text colour on the player's tag.")]
        public Color wristTagTextColor = new Color(0.55f, 0.52f, 0.46f);
        [Tooltip("Faint glow of the plate itself (HDR-free, keep it very dark).")]
        public Color wristTagPlateGlow = new Color(0.035f, 0.03f, 0.025f);
        public float tagGlitchSeconds = 1f;
        public string tagGlitchCharacters = "#%&@$*+=?/<>[]{}01";
        public float tagRemoveSeconds = 1.2f;

        // R2-P1: the old hour-hand watch (PlayerWristWatch) is merged into this band: dial on the upper half of the plate,
        // the name under it, read with the wrist turned across the body, plate facing up. Tune these on the Quest.
        [Header("Wrist band clock + name layout (R2-P1, player only)")]
        [Tooltip("Show the hour-hand dial (12 ticks, hour hand only, 12-hour, no numbers) above the name. Time = GameClock.I.hour.")]
        public bool wristBandShowsClock = true;
        [Tooltip("Dial radius in metres.")]
        [Range(0.005f, 0.025f)] public float wristDialRadius = 0.011f;
        [Tooltip("Largest height of the name line in metres (caps wristTagFontSize; long names shrink to the width).")]
        [Range(0.002f, 0.015f)] public float wristNameMaxHeight = 0.005f;
        [Tooltip("Width available to the name in metres (also sets the plate length along the forearm).")]
        [Range(0.02f, 0.07f)] public float wristNameWidth = 0.042f;
        [Tooltip("Gap between the plate edge, the dial and the name, in metres.")]
        [Range(0f, 0.006f)] public float wristBandMargin = 0.002f;
        [Tooltip("Cancel the XR rig scale (1 / the controller's lossy scale) so the band keeps its size in metres.")]
        public bool wristCompensateRigScale = true;

        // V0.2 B11: the name must be easy to see when it changes after a death. New fields: an existing FinaleConfig asset takes
        // these defaults (a field that is missing in the asset keeps its initializer), tune them in the Inspector.
        [Header("Wrist name highlight (V0.2 B11, player only)")]
        [Tooltip("Size of the name line relative to the R2-P1 layout (height and width; the plate grows with it). 1 = the old size.")]
        [Range(1f, 2.5f)] public float wristNameScale = 1.4f;
        [Tooltip("Colour of the name (the dial keeps wristTagTextColor). Warm amber: readable on the near-black plate, not white, not red.")]
        public Color wristNameColor = new Color32(0xFF, 0xC9, 0x4A, 0xFF);
        [Tooltip("Outline of the name (TMP outline; 0 = none).")]
        public Color wristNameOutlineColor = new Color32(0x3A, 0x22, 0x00, 0xFF);
        [Range(0f, 0.5f)] public float wristNameOutlineWidth = 0.18f;
        [Tooltip("Soft glow behind the name, only when the text shader has a glow (the default mobile SDF shader has not; then the outline and the pulse carry it). 0 = off.")]
        [Range(0f, 1f)] public float wristNameGlow = 0.25f;
        [Tooltip("When the name changes after a death (after the scramble): seconds of colour flash + size pulse. 0 = no highlight.")]
        [Min(0f)] public float wristNamePulseSeconds = 1.5f;
        [Tooltip("Peak size of the pulse relative to the name.")]
        [Range(1f, 1.6f)] public float wristNamePulseScale = 1.15f;
        [Tooltip("Colour the name flashes to during the pulse (a brighter amber, not pure white).")]
        public Color wristNameFlashColor = new Color32(0xFF, 0xEC, 0xB0, 0xFF);

        [Header("Robot tags (not lit; readable under the flashlight within ~3 m)")]
        public float robotTagFontSize = 0.16f;
        public Color robotTagTextColor = new Color(0.08f, 0.07f, 0.06f);

        // ================================================================== clues: name wall and messages

        [Header("Name wall (left wall, inside the entrance)")]
        [Tooltip("Surface of the name wall panel (x).")]
        public float nameWallSurfaceX = -7.35f;
        [Tooltip("Panel extent along the wall (z) - also the area where pilasters are skipped.")]
        public float nameWallZMin = 2.4f;
        public float nameWallZMax = 5.6f;
        public float nameColumnStartZ = 2.6f;
        public float nameColumnWidth = 0.6f;
        public float nameTopY = 1.88f;
        public float nameBottomY = 1.18f;
        public float nameLineHeight = 0.066f;
        [Min(0.01f)] public float nameLetterHeight = 0.043f;
        [Min(0.001f)] public float nameStrokeWidth = 0.003f;
        [Min(0.001f)] public float nameWallSurfaceOffset = 0.003f;
        [Min(0f)] public float nameStrikeOverhang = 0.012f;
        [Tooltip("Carved text / strike / tally colour (dark, not lit: only visible under the flashlight).")]
        public Color carveColor = new Color(0.07f, 0.065f, 0.06f);
        public float strikeThickness = 0.006f;
        public float strikeSeconds = 0.5f;
        public float tallyY = 2.06f;
        public float tallyHeight = 0.065f;
        public float tallySpacing = 0.041f;
        public float tallyGroupGap = 0.05f;
        [Min(0.01f)] public float tallyRowSpacing = 0.075f;

        public int LastWordsCount => Mathf.Min(lastWords.Length, LastWordsLimit);

        [Header("Level liquidation")]
        [Min(0f)] public float liquidationSeconds = 4f;
        [Min(0f)] public float nameCarveSeconds = 1f;
        [Min(0f)] public float tallyCarveSeconds = 0.3f;
        [Min(0f)] public float lastWordsWriteSeconds = 2f;
        [Min(0.005f)] public float lastWordsLetterHeight = 0.026f;
        [Min(0.001f)] public float lastWordsStrokeWidth = 0.0025f;
        [Min(0.001f)] public float lastWordsLineHeight = 0.035f;
        [TextArea] public string[] lastWords =
        {
            "They can't move while the light is on them.",
            "Don't walk too close. They wake up.",
            "Don't trust the dark behind you.",
            "Press A. The purple light shows what we wrote.",
            "Hold B to see further. Flash if they get too close.",
            "Why is the door behind us always warm?",
        };

        [Header("UV blacklight")]
        [ColorUsage(true, true)] public Color uvInkColor = new Color(0.86f, 0.70f, 1.3f, 1f);
        [Range(0.01f, 0.99f)] public float uvRangeFadeStart = 0.65f;
        [Min(0.01f)] public float uvNoteFontSize = 0.42f;
        [Min(0.01f)] public float uvNoteTextHeight = 0.35f;
        [Min(0.01f)] public float uvReadDistance = 3f;
        [Min(0f)] public float uvReadSeconds = 0.5f;
        [Range(0.01f, 1f)] public float uvReadMinimumLight = 0.1f;
        [Range(3, 9)] public int uvOcclusionSamplesAcross = 5;
        public List<UVNotePlacement> uvNotes = new List<UVNotePlacement>
        {
            new UVNotePlacement("She calls all of us Sunshine.", 0, new Vector3(-7.342f, 2.26f, 5.08f), new Vector3(0f, -90f, 0f), 0.88f),
            new UVNotePlacement("I counted the scratches. I stopped counting.", 1, new Vector3(-7.452f, 1.4f, 7.5f), new Vector3(0f, -90f, 0f), 0.98f),
            new UVNotePlacement("The ribbon won't come off. I tried.", 2, new Vector3(-7.452f, 1.35f, 10.5f), new Vector3(0f, -90f, 0f), 0.98f),
            new UVNotePlacement("It's cold out there. That's what she said.", 3, new Vector3(4.5f, 1.38f, 13.592f), Vector3.zero, 0.72f),
            new UVNotePlacement("Don't stand still near the table. It never sleeps.", 0, new Vector3(7.492f, 1.32f, 14f), new Vector3(0f, 90f, 0f), 1.12f),
            new UVNotePlacement("We all thought we were the first.", 1, new Vector3(1.5f, 1.4f, 26.992f), Vector3.zero, 1.05f),
        };

        [Header("Invisible writing (floor, independent of the flashlight)")]
        public string floorWritingText = "Two doors. Only one is the way out.";
        public Vector3 floorWritingPosition = new Vector3(-0.6f, 0.004f, 6.1f);
        public Vector3 floorWritingEuler = new Vector3(90f, 0f, 0f);
        [Min(0.01f)] public float floorWritingFontSize = 0.56f;
        public Vector2 floorWritingRect = new Vector2(2f, 0.22f);
        [Tooltip("From the inscription toward the intended viewer, in room layout space.")]
        public Vector3 floorWritingViewDirection = new Vector3(0f, 0.55f, -0.83f);
        [Range(0f, 89f)] public float floorWritingFadeStartDegrees = 12f;
        [Range(1f, 89f)] public float floorWritingFadeEndDegrees = 29f;
        [Range(0f, 1f)] public float floorWritingOpacity = 0.8f;
        public Color floorWritingGroove = new Color(0.012f, 0.011f, 0.01f);
        public Color floorWritingLip = new Color(0.19f, 0.17f, 0.15f);
        [Range(0.1f, 2f)] public float floorWritingLipTexels = 0.85f;

        [Header("Messages (ordinary paint)")]
        public string messageFormat = "{0} —{1}";
        public Color paintColor = new Color(0.78f, 0.75f, 0.68f);
        public List<WallMessage> messages = new List<WallMessage>
        {
            new WallMessage("I'm not running anymore.", "Sora", new Vector3(-4.8f, 1.30f, 0.012f), new Vector3(0f, 180f, 0.8f), 0.18f),
        };

        // ================================================================== text, materials, audio

        [Header("Text and runtime materials (assigned by Build Finale Scene)")]
        [FormerlySerializedAs("cardFont")]
        [Tooltip("English TMP font. Empty uses the assigned KuriSubtitle English font or the project TMP default.")]
        public TMP_FontAsset textFont;
        public SubtitleFontSet subtitleFontSet;
        [Tooltip("TMP URP Lit shader graph (carved names, messages, robot tags). Referenced here so builds include it.")]
        public Shader litTextShader;
        public Material tagRibbonMaterial;
        public Material tagPlateMaterial;
        [Tooltip("Glow material for the player's tag plate (FarmSide/Finale/Glow).")]
        public Material tagGlowMaterial;
        [Tooltip("Lit dark material for strikes and tally marks.")]
        public Material carveMaterial;

        [Header("Audio placeholders (empty = silent)")]
        public AudioClip returnHumClip;
        public AudioClip gateCreakClip;
        public AudioClip lockClickClip;
        public float gateCreakFrequency = 85f;
        public float lockClickFrequency = 320f;
        public float lockClickSeconds = 0.12f;
        public float gatePlaceholderVolume = 0.35f;
        public int gatePlaceholderSampleRate = 22050;
        public AudioClip scrapeClip;
        public AudioClip writeClip;
        public AudioClip tagClickClip;
        public FinaleAudioConfig finaleAudio;

        // ================================================================== names

        [Header("Names (shuffled once per run)")]
        public List<string> characterNames = new List<string>
        {
            "Alex", "Sam", "Max", "Ben", "Finn", "Jude", "Jack", "Owen", "Theo", "Nate",
            "Cole", "Luke", "Leo", "Kit", "Ned", "Rose", "Ivy", "June", "Lucy", "Nell",
            "Grace", "Eve", "Mia", "Ada", "Lily", "Kate", "Ruth", "Jane", "Mae", "Wren",
        };

        void OnValidate()
        {
            respawnIntervalMax = Mathf.Max(respawnIntervalMin, respawnIntervalMax);
            behindDistanceMax = Mathf.Max(behindDistanceMin, behindDistanceMax);
            entryCap = Mathf.Min(entryCap, totalCap);
            doorLightRange = Mathf.Clamp(doorLightRange, 0f, 3.5f);
            gateSocketRadius = Mathf.Max(0.01f, gateSocketRadius);
            nameLineHeight = Mathf.Max(0.02f, nameLineHeight);
            creepRampSeconds = Mathf.Max(0.1f, creepRampSeconds);
            creepMaxMultiplier = Mathf.Max(1f, creepMaxMultiplier);
            maxRobotSpeed = Mathf.Max(0.1f, maxRobotSpeed);
            maxChasing = Mathf.Max(1, maxChasing);
            deathCamMinDistance = Mathf.Min(deathCamMinDistance, deathCamDistance);
        }
    }
}
