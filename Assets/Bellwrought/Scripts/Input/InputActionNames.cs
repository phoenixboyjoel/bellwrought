// Bellwrought.Input — the closed vocabulary of Assets/Bellwrought/Input/Bellwrought.inputactions (F1-03, spec §12.1).
// The asset is authored as JSON data (no generated C# wrapper: that needs the editor importer); these constants are the
// only place code names maps, actions and control schemes. The EditMode test InputActionsAssetTests keeps them in sync.
namespace Bellwrought.Input
{
    public static class InputActionNames
    {
        public const string AssetPath = "Assets/Bellwrought/Input/Bellwrought.inputactions";

        // Maps
        public const string GameplayMap = "Gameplay";
        public const string UiMap = "UI";
        /// <summary>F1/F2/F8 and debug toggles. Never enabled by Bellwrought.Input itself; only Bellwrought.Diagnostics (BELLWROUGHT_DEV/QA) may enable it.</summary>
        public const string DeveloperMap = "Developer";

        // Control schemes (also the binding groups)
        public const string SchemeKeyboardMouse = "Keyboard&Mouse";
        public const string SchemeGamepad = "Gamepad";

        // Gameplay actions
        public const string Move = "Move";
        /// <summary>
        /// Camera look on the pad: the right stick, in [-1, 1] per axis, integrated over frame time. Wave E (D-024)
        /// renamed the old <c>Aim</c> action to this — the stick is the camera now, as in Dark Souls 3, and free aim is
        /// retired (D-024c). Right-stick PRESS is still HardLock.
        /// </summary>
        public const string Look = "Look";
        /// <summary>
        /// Camera look on mouse and keyboard: <c>&lt;Mouse&gt;/delta</c>, a raw pixel delta, with no held modifier — it is
        /// the default state of the mouse while playing. Separate from <see cref="Look"/> because a pixel delta and a
        /// stick rate are different units and must not be summed into one action value; that is the same reason the
        /// retired pair <c>Aim</c> / <c>AimPointer</c> were two actions.
        /// </summary>
        public const string LookDelta = "LookDelta";
        public const string Light = "Light";
        public const string Heavy = "Heavy";
        public const string Guard = "Guard";
        public const string Dodge = "Dodge";
        public const string HardLock = "HardLock";
        public const string TargetSwitch = "TargetSwitch";
        public const string WeaponArt = "WeaponArt";
        public const string Utility = "Utility";
        public const string Phial = "Phial";
        public const string Interact = "Interact";
        public const string WeaponSwitch = "WeaponSwitch";
        public const string Records = "Records";
        public const string Pause = "Pause";
        // Camera control. These produce no PlayerAction and never enter the tick queue — the camera runs per rendered
        // frame, so InputRig polls them off-tick.
        //
        // Wave E (D-024) deleted two of the Wave D camera actions:
        //   CameraOrbit    — <Keyboard>/z, <Keyboard>/x and the D-pad. Joel's instruction, verbatim: "dont make Z/X
        //                    rotate the camera". Orbit is Look / LookDelta now, on the devices a third-person game uses.
        //   CameraModifier — <Gamepad>/leftTrigger, held to lend the right stick to the camera. In Dark Souls 3 the left
        //                    trigger is the parry / offhand button; a camera cannot hold it. The stick is the camera
        //                    unconditionally, so no modifier exists and LT is now unbound by anything in the asset.
        public const string CameraZoom = "CameraZoom";
        public const string CameraRecenter = "CameraRecenter";

        // UI actions
        public const string Navigate = "Navigate";
        public const string Submit = "Submit";
        public const string Cancel = "Cancel";
        public const string Point = "Point";
        public const string Click = "Click";
        public const string ScrollWheel = "ScrollWheel";
        public const string TabLeft = "TabLeft";
        public const string TabRight = "TabRight";

        // Developer actions
        public const string DiagnosticsOverlay = "DiagnosticsOverlay";
        public const string CaptureMenu = "CaptureMenu";
        public const string HitboxGizmos = "HitboxGizmos";
        public const string ForcedAttackMenu = "ForcedAttackMenu";
        public const string ClockRateCycle = "ClockRateCycle";
        public const string InputRecordToggle = "InputRecordToggle";
        public const string FrameLab = "FrameLab";
        public const string FrameStep = "FrameStep";

        /// <summary>Gameplay actions that produce <see cref="Bellwrought.InputIntent"/> values, in PlayerAction order.</summary>
        public static readonly string[] IntentActions =
        {
            Light, Heavy, Dodge, Guard, Utility, WeaponArt, Phial, HardLock, TargetSwitch, Interact, Pause
        };

        /// <summary>
        /// Actions that can never be rebound (a locked-out menu is unrecoverable; A6 §4.2). Wave E added the two look
        /// actions for the same reason: since D-024 the camera IS the aiming device, so a camera the player cannot turn
        /// is as unrecoverable as a menu they cannot close — and neither a mouse delta nor a stick axis can be produced
        /// by the interactive rebinder anyway (<c>BeginRebind</c> excludes <c>&lt;Mouse&gt;/delta</c>), so the only reachable
        /// outcome of offering the row was a broken camera.
        /// </summary>
        public static readonly string[] ProtectedActions = { Pause, Navigate, Submit, Cancel, Point, Click, Look, LookDelta };

        /// <summary>
        /// Same-map, same-scheme binding pairs that share a control on purpose, because <see cref="InputSystemSource"/>
        /// routes the control to exactly one of them and the routing condition is mutually exclusive.
        /// <para>
        /// <b>Empty since Wave E, and that is the point.</b> The last entry was {TargetSwitch, CameraZoom} on
        /// <c>&lt;Mouse&gt;/scroll/y</c>: the notch meant "switch target" while hard-locked and "zoom" otherwise, arbitrated
        /// in two places that had to agree. D-024 makes the wheel the target-switch control outright and leaves zoom on
        /// the '-' / '=' axis, so the share — and the arbitration — is gone rather than re-justified.
        /// </para>
        /// <para>
        /// The array is kept (not deleted) because it is the declared exception list: a future share must be argued for
        /// here, in the same breath as the routing code that makes it exclusive. Wave D's removal of {WeaponArt,
        /// Interact} is why that matters — its justification ("WeaponArt is combat-only, Interact is hub-only") was
        /// false, and one <c>E</c> press was enqueuing both intents in every scene.
        /// </para>
        /// </summary>
        public static readonly string[][] AllowedSharedPairs = new string[0][];

        /// <summary>Maps a Gameplay action name to its PlayerAction; false for non-intent actions (Move, Aim, Records...).</summary>
        public static bool TryGetPlayerAction(string actionName, out PlayerAction action)
        {
            switch (actionName)
            {
                case Light: action = PlayerAction.Light; return true;
                case Heavy: action = PlayerAction.Heavy; return true;
                case Dodge: action = PlayerAction.Dodge; return true;
                case Guard: action = PlayerAction.Guard; return true;
                case Utility: action = PlayerAction.Utility; return true;
                case WeaponArt: action = PlayerAction.WeaponArt; return true;
                case Phial: action = PlayerAction.Phial; return true;
                case HardLock: action = PlayerAction.HardLock; return true;
                case TargetSwitch: action = PlayerAction.TargetSwitch; return true;
                case Interact: action = PlayerAction.Interact; return true;
                case Pause: action = PlayerAction.Pause; return true;
                default: action = PlayerAction.Light; return false;
            }
        }

        public static string ActionNameOf(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Light: return Light;
                case PlayerAction.Heavy: return Heavy;
                case PlayerAction.Dodge: return Dodge;
                case PlayerAction.Guard: return Guard;
                case PlayerAction.Utility: return Utility;
                case PlayerAction.WeaponArt: return WeaponArt;
                case PlayerAction.Phial: return Phial;
                case PlayerAction.HardLock: return HardLock;
                case PlayerAction.TargetSwitch: return TargetSwitch;
                case PlayerAction.Interact: return Interact;
                case PlayerAction.Pause: return Pause;
                default: return Light;
            }
        }
    }
}
