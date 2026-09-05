// Bellwrought.Diagnostics — F1 / F2 / F8 toggles (spec §9.2, §27.4). SHARED_CONTRACTS §3 puts these keys in B3's
// "Developer" action map enabled only by this assembly; until that asset lands the DEV build polls the Input System
// keyboard directly here (dev tooling, not gameplay input). Compiled out of QACapture and Release.
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class DevMenuInput : MonoBehaviour
    {
        [SerializeField] private DiagnosticsOverlay overlay;
        [SerializeField] private CaptureMenu captureMenu;
        [SerializeField] private FrameLab frameLab;

        public bool OverlayVisible => overlay != null && overlay.Visible;
        public bool CaptureMenuVisible => captureMenu != null && captureMenu.Visible;
        public bool FrameLabVisible => frameLab != null && frameLab.Visible;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame && overlay != null) overlay.Toggle();
            if (kb.f2Key.wasPressedThisFrame && captureMenu != null) captureMenu.Toggle();
            if (kb.f8Key.wasPressedThisFrame && frameLab != null) frameLab.Toggle();
        }

        public void Bind(DiagnosticsOverlay f1, CaptureMenu f2, FrameLab f8)
        {
            overlay = f1;
            captureMenu = f2;
            frameLab = f8;
        }
    }
}
