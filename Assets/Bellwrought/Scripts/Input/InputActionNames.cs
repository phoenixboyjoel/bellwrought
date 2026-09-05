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
        public const string Aim = "Aim";
        public const string AimPointer = "AimPointer";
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

        /// <summary>Actions that can never be rebound (a locked-out menu is unrecoverable; A6 §4.2).</summary>
        public static readonly string[] ProtectedActions = { Pause, Navigate, Submit, Cancel, Point, Click };

        /// <summary>
        /// Same-map, same-scheme binding pairs that are shared on purpose because the two actions can never be live in the
        /// same context (WeaponArt is combat-only, Interact is hub-only). The conflict detector reports them as Allowed.
        /// </summary>
        public static readonly string[][] AllowedSharedPairs = { new[] { WeaponArt, Interact } };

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
