// Bellwrought.Capture — per-camera frame dumps for the capture wrappers: frames\<camera>\f_%05d.png under -bw-out
// (A6 §2.1 option A; Tools\_capture_common.ps1 assembles them with ffmpeg -start_number 0). The gameplay view is read
// through ScreenCapture.CaptureScreenshotIntoRenderTexture at end of frame (HUD included); review cameras render into
// their own RenderTextures every frame; AsyncGPUReadback requests are tagged with the frame index and encoded when done.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;
    [DisallowMultipleComponent]
    public sealed class FrameDumper : MonoBehaviour
    {
        private struct Pending
        {
            public AsyncGPUReadbackRequest Request;
            public int CameraIndex;
            public int FrameIndex;
        }

        private string _outDir = "";
        private string[] _cameraNames = new string[0];
        private Camera[] _cameras = new Camera[0];
        private RenderTexture[] _targets = new RenderTexture[0];
        private string[] _dirs = new string[0];
        private readonly List<Pending> _pending = new List<Pending>(16);
        private byte[] _flipBuffer;
        private Texture2D _syncTexture;
        private int _width = 1920, _height = 1080;
        private int _frameIndex;
        private bool _flip;
        private bool _active;
        private bool _async;
        private long _written;
        private long _failed;

        public bool IsActive => _active;
        public int FrameIndex => _frameIndex;
        public long FramesWritten => _written;
        public long FramesFailed => _failed;
        public int PendingCount => _pending.Count;
        public bool UsesAsyncReadback => _async;
        public bool FlipsRows => _flip;
        public string OutDir => _outDir;

        /// <summary>Prepares directories and render targets. Unknown camera names are skipped with a warning.</summary>
        public void Configure(string outDir, string[] cameraNames, CaptureCameraSet cameraSet, int width, int height, int flipOverride)
        {
            Release();
            _outDir = outDir ?? "";
            _width = width > 0 ? width : Screen.width;
            _height = height > 0 ? height : Screen.height;
            _async = SystemInfo.supportsAsyncGPUReadback;
            _flip = flipOverride < 0 ? SystemInfo.graphicsUVStartsAtTop : flipOverride == 1;
            List<string> names = new List<string>();
            List<Camera> cams = new List<Camera>();
            if (cameraNames != null)
            {
                for (int i = 0; i < cameraNames.Length; i++)
                {
                    string n = cameraNames[i];
                    if (string.Equals(n, CaptureCameraSet.Gameplay, System.StringComparison.OrdinalIgnoreCase)) { names.Add(CaptureCameraSet.Gameplay); cams.Add(null); continue; }
                    Camera c;
                    if (cameraSet != null && cameraSet.TryGet(n, out c)) { names.Add(n.ToLowerInvariant()); cams.Add(c); }
                    else Debug.LogWarning("[Capture] no review camera named '" + n + "' in the CaptureStage; skipped");
                }
            }
            _cameraNames = names.ToArray();
            _cameras = cams.ToArray();
            _targets = new RenderTexture[_cameraNames.Length];
            _dirs = new string[_cameraNames.Length];
            for (int i = 0; i < _cameraNames.Length; i++)
            {
                RenderTexture rt = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32);
                rt.name = "capture_" + _cameraNames[i];
                rt.Create();
                _targets[i] = rt;
                if (_cameras[i] != null)
                {
                    _cameras[i].targetTexture = rt;
                    _cameras[i].enabled = true;
                }
                _dirs[i] = Path.Combine(Path.Combine(_outDir, "frames"), _cameraNames[i]);
                Directory.CreateDirectory(_dirs[i]);
            }
            _flipBuffer = new byte[_width * _height * 4];
            _frameIndex = 0;
            _written = 0;
            _failed = 0;
            _active = _cameraNames.Length > 0;
        }

        /// <summary>Call from a WaitForEndOfFrame coroutine once per rendered frame (one frame per tick in FixedStepCapture).</summary>
        public void CaptureFrame()
        {
            if (!_active) return;
            int frame = _frameIndex++;
            for (int i = 0; i < _cameraNames.Length; i++)
            {
                RenderTexture rt = _targets[i];
                if (_cameras[i] == null) ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                if (_async)
                {
                    AsyncGPUReadbackRequest req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                    _pending.Add(new Pending { Request = req, CameraIndex = i, FrameIndex = frame });
                }
                else
                {
                    WriteSync(rt, i, frame);
                }
            }
        }

        private void LateUpdate()
        {
            Poll(false);
        }

        /// <summary>Encodes finished readbacks; with <paramref name="block"/> waits for every pending request (scenario end).</summary>
        public void Poll(bool block)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                Pending p = _pending[i];
                if (block && !p.Request.done) p.Request.WaitForCompletion();
                if (!p.Request.done) continue;
                if (p.Request.hasError) { _failed++; }
                else
                {
                    Unity.Collections.NativeArray<byte> data = p.Request.GetData<byte>();
                    WriteFrame(data, p.CameraIndex, p.FrameIndex);
                }
                _pending.RemoveAt(i);
                i--;
            }
        }

        private void WriteFrame(Unity.Collections.NativeArray<byte> data, int cameraIndex, int frameIndex)
        {
            int rowBytes = _width * 4;
            if (data.Length < rowBytes * _height) { _failed++; return; }
            if (_flip)
            {
                for (int y = 0; y < _height; y++)
                {
                    Unity.Collections.NativeArray<byte>.Copy(data, (_height - 1 - y) * rowBytes, _flipBuffer, y * rowBytes, rowBytes);
                }
            }
            else
            {
                Unity.Collections.NativeArray<byte>.Copy(data, 0, _flipBuffer, 0, rowBytes * _height);
            }
            byte[] png = ImageConversion.EncodeArrayToPNG(_flipBuffer, GraphicsFormat.R8G8B8A8_UNorm, (uint)_width, (uint)_height, 0);
            if (png == null || png.Length == 0) { _failed++; return; }
            File.WriteAllBytes(FramePath(cameraIndex, frameIndex), png);
            _written++;
        }

        private void WriteSync(RenderTexture rt, int cameraIndex, int frameIndex)
        {
            if (_syncTexture == null || _syncTexture.width != _width || _syncTexture.height != _height)
                _syncTexture = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            _syncTexture.ReadPixels(new Rect(0, 0, _width, _height), 0, 0, false);
            _syncTexture.Apply(false);
            RenderTexture.active = previous;
            byte[] png = _syncTexture.EncodeToPNG();
            if (png == null) { _failed++; return; }
            File.WriteAllBytes(FramePath(cameraIndex, frameIndex), png);
            _written++;
        }

        public string FramePath(int cameraIndex, int frameIndex)
        {
            return Path.Combine(_dirs[cameraIndex], "f_" + frameIndex.ToString("00000", System.Globalization.CultureInfo.InvariantCulture) + ".png");
        }

        /// <summary>One-off capture (Frame Lab strip) into an explicit directory with a custom stem; returns the paths written.</summary>
        public int CaptureSingleTo(string dir, string stem, CaptureCameraSet cameraSet, string[] cameraNames)
        {
            string previousOut = _outDir;
            Configure(dir, cameraNames, cameraSet, _width, _height, _flip ? 1 : 0);
            CaptureFrame();
            Poll(true);
            int n = 0;
            for (int i = 0; i < _cameraNames.Length; i++)
            {
                string src = FramePath(i, 0);
                if (!File.Exists(src)) continue;
                string dst = Path.Combine(dir, stem + "_" + _cameraNames[i] + ".png");
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(src, dst);
                n++;
            }
            Release();
            _outDir = previousOut;
            return n;
        }

        public void Release()
        {
            Poll(true);
            for (int i = 0; i < _targets.Length; i++)
            {
                if (_cameras.Length > i && _cameras[i] != null) { _cameras[i].targetTexture = null; _cameras[i].enabled = false; }
                if (_targets[i] != null) { _targets[i].Release(); Destroy(_targets[i]); }
            }
            _targets = new RenderTexture[0];
            _cameras = new Camera[0];
            _cameraNames = new string[0];
            _dirs = new string[0];
            _active = false;
        }

        private void OnDestroy()
        {
            Release();
            if (_syncTexture != null) Destroy(_syncTexture);
        }
    }
}
