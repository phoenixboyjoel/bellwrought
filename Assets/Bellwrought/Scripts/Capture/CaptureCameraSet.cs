// Bellwrought.Capture — the named review cameras (A6 §2.5: side, front34, hitbox, root) placed by the CaptureStage
// generator. They stay disabled until a scenario requests them so they never cost a frame in normal play.
using System;
using UnityEngine;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;
    [DisallowMultipleComponent]
    public sealed class CaptureCameraSet : MonoBehaviour
    {
        public const string Gameplay = "gameplay";
        public const string Side = "side";
        public const string Front34 = "front34";
        public const string Hitbox = "hitbox";
        public const string Root = "root";

        [Serializable]
        public struct Entry
        {
            public string name;
            public Camera camera;
        }

        [SerializeField] private Entry[] cameras = new Entry[0];

        public int Count => cameras.Length;
        public Entry Get(int i) => cameras[i];

        public bool TryGet(string name, out Camera camera)
        {
            for (int i = 0; i < cameras.Length; i++)
            {
                if (string.Equals(cameras[i].name, name, StringComparison.OrdinalIgnoreCase) && cameras[i].camera != null)
                {
                    camera = cameras[i].camera;
                    return true;
                }
            }
            camera = null;
            return false;
        }

        public void DisableAll()
        {
            for (int i = 0; i < cameras.Length; i++) if (cameras[i].camera != null) cameras[i].camera.enabled = false;
        }

        public void SetEntries(Entry[] entries)
        {
            cameras = entries ?? new Entry[0];
        }
    }
}
