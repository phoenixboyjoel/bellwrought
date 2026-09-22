// Bellwrought.Tests.EditMode.Camera — does the rig the GAME loads carry the pose this code believes it has?
//
// WHY THIS EXISTS, and it is not a hypothetical. Wave G moved the hard lock's resting pitch 10 -> 16 and added three
// new profile fields. Every EditMode and PlayMode case went green, and the shipped prefab still produced a camera
// NOBODY HAD EVER MEASURED — because of how Unity deserializes a [SerializeField] array of [Serializable] classes:
//
//   * CameraModeService's `profiles` field has an inline initializer, `= CameraModeProfile.Defaults()`. Unity runs
//     that first, so every element starts life as the CURRENT shipped profile.
//   * Then the YAML is applied field by field. Fields PRESENT in the YAML overwrite the initializer's value. Fields
//     ABSENT from it — because they did not exist when the asset was written — silently keep the initializer's.
//
// So a prefab authored before Wave G yields `restPitchDegrees` 10 (stale, present in the YAML) together with
// `shoulderMetres` 1.3 and `lockAimMaxAheadMetres` 2.5 (new, absent, so current). Not the old camera and not the new
// one: a hybrid of the two, and the one that would have shipped. `ValidateProfilesOnce` cannot catch it either,
// because every field of that hybrid is inside the D-024a envelope — it is stale, not invalid.
//
// The rule this suite enforces is therefore the only one that closes the hole: THE SHIPPED PREFAB'S PROFILES MUST
// EQUAL THE SHIPPED DEFAULTS, FIELD FOR FIELD. When it fails, the fix is not to edit this test — it is
//     powershell -NoProfile -ExecutionPolicy Bypass -File Tools\regenerate_unity_content.ps1 -Only CameraRigGenerator
using System.Reflection;
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("G1")]
    [Category("Camera")]
    public sealed class CameraRigPrefabTests
    {
        [Test]
        public void TheShippedRigPrefabCarriesTheShippedProfiles()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigRoot.PrefabPath);
            Assert.IsNotNull(prefab, CameraRigRoot.PrefabPath + " is missing; run regenerate_unity_content.ps1");

            CameraModeService modes = prefab.GetComponentInChildren<CameraModeService>(true);
            Assert.IsNotNull(modes, "the rig prefab has no CameraModeService");

            FieldInfo[] fields = typeof(CameraModeProfile).GetFields(BindingFlags.Instance | BindingFlags.Public);
            Assert.Greater(fields.Length, 10, "reflection found the profile's fields");

            int drift = 0;
            string detail = "";
            for (int i = 0; i < CameraModeRules.ModeCount; i++)
            {
                CameraMode mode = (CameraMode)i;
                CameraModeProfile live = modes.ProfileFor(mode);
                CameraModeProfile shipped = CameraModeProfile.Default(mode);
                Assert.IsNotNull(live, mode + ": the prefab has no profile at all");
                for (int f = 0; f < fields.Length; f++)
                {
                    object a = fields[f].GetValue(live);
                    object b = fields[f].GetValue(shipped);
                    bool same = a is float
                        ? Mathf.Approximately((float)a, (float)b)
                        : Equals(a, b);
                    if (same) continue;
                    drift++;
                    detail += "\n  " + mode + "." + fields[f].Name + ": prefab " + a + ", code " + b;
                }
            }

            Assert.AreEqual(0, drift,
                "the CameraRig prefab disagrees with CameraModeProfile.Default in " + drift + " field(s):" + detail
                + "\n\nThis is not a tuning disagreement to be split. A prefab written before a field existed keeps "
                + "that field's C# initializer while every field it DOES carry overwrites the initializer, so a stale "
                + "rig gives the game a mixture of two poses that no test measured. Fix it by regenerating, never by "
                + "editing this test:\n  Tools\\regenerate_unity_content.ps1 -Only CameraRigGenerator");
        }

        [Test]
        public void TheShippedRigPrefabsDeoccludersAgreeWithTheBuilder()
        {
            // Same hazard, different component: CinemachineDeoccluder's numbers are written by CameraRigBuilder at
            // generation time and then frozen in the asset, so a tuning change here is invisible until a regenerate.
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigRoot.PrefabPath);
            Assert.IsNotNull(prefab, CameraRigRoot.PrefabPath + " is missing");
            Unity.Cinemachine.CinemachineDeoccluder[] all =
                prefab.GetComponentsInChildren<Unity.Cinemachine.CinemachineDeoccluder>(true);
            Assert.AreEqual(3, all.Length, "one deoccluder per vcam (lab, arena, hub)");
            for (int i = 0; i < all.Length; i++)
            {
                Assert.AreEqual(CameraRigBuilder.MinimumArmMetres, all[i].MinimumDistanceFromTarget, 1e-4f,
                    all[i].name + ": the prefab's arm floor is stale; regenerate the rig");
                Assert.AreEqual(0.06f, all[i].AvoidObstacles.DampingWhenOccluded, 1e-4f,
                    all[i].name + ": the prefab's inbound damping is stale; regenerate the rig");
            }
        }
    }
}
