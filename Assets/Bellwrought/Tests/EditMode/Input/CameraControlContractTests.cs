// Bellwrought.Tests.EditMode.Input — the seam between D5 (input) and D4 (camera), compiled rather than asserted.
// Docs/WaveD/PLAYABLE_SPEC.md §3 fixes the camera surface the input lane drives. Bellwrought.Camera cannot reference
// Bellwrought.Input and must not (SHARED_CONTRACTS §9), so the interface lives in Contracts next to ICameraFrame, which
// has exactly the same shape: declared in Contracts, implemented by Camera, consumed by Input.
//
// This file exists because a shared interface that nobody implements is a contract in name only. It fails to compile the
// moment CameraRigRoot's signatures drift from ICameraControl, which is the failure the two lanes would otherwise only
// discover in a scene. It does not assert behaviour: what the camera does with the values is D4's suite to prove.
using Bellwrought.Camera;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class CameraControlContractTests
    {
        [Test]
        public void CameraRigRoot_SatisfiesTheContractTheInputRigDrives()
        {
            GameObject go = new GameObject("CameraRig");
            try
            {
                CameraRigRoot rig = go.AddComponent<CameraRigRoot>();

                // The compiler is the assertion: CameraRigRoot declares ": ICameraControl", so this is a direct cast and
                // it stops compiling the moment a signature drifts, instead of silently leaving the camera unbound at
                // runtime. (D4 landed the declaration in Wave D; the forwarding adapter this used to need is gone.)
                ICameraControl control = rig;
                Assert.IsNotNull(control);

                // And the rig accepts it. With no mode service wired every call is a no-op, which is the point: the
                // input lane may drive the camera before the scene has finished composing without throwing.
                GameObject rigGo = new GameObject("InputRig");
                try
                {
                    InputRig input = rigGo.AddComponent<InputRig>();
                    input.SetCameraControl(control);
                    Assert.AreSame(control, input.CameraControl);
                    input.RecenterCamera();
                    input.SetCameraControl(null);
                    Assert.IsNull(input.CameraControl);
                    input.RecenterCamera(); // must not throw with nothing bound
                }
                finally
                {
                    Object.DestroyImmediate(rigGo);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

    }
}
