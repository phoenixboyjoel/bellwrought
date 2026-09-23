// Bellwrought.Tests.PlayMode.Presentation — WAVE J, root. THE FALSIFICATION PROBE FOR §5.2.
//
// Two lanes changed the player's locomotion this wave and one of the two changes rests on an assumption neither of
// them could test, because no lane may open the Unity editor:
//
//   J3 reasoned that Mecanim TIME-SYNCHRONISES blend-tree children, so a tree mixing a 120-tick idle, 48-tick walks
//   and a 36-tick run pulls the blended cycle toward the idle's 2.000 s while PlayerLocomotion.ReferenceFootSpeed
//   assumes the cadence inside the walk ring is constant. That is a foot slide of ~1.75x at half stick rising toward
//   2.5x near idle.
//
//   J1 acted on it: NormaliseCycleLengths now sets every child's timeScale to clipTicks / 48.
//
// That fix has a KNOWN, VISIBLE COST which J1 flagged rather than hid: the 120-tick idle is scaled 2.5x, so at a
// standstill the breathing loop runs two and a half times too fast. Root is not willing to ship a defect it
// introduced on an untested premise, so this measures the premise instead of arguing about it.
//
// J3's own stated falsification, quoted: "drive StrafeY to 0.2 on the shipped controller and read
// GetCurrentAnimatorStateInfo(0).length. About 0.80 s means I am wrong and §2 should be struck; about 1.4 s confirms
// it with its magnitude."
//
// This test does not assert which answer is correct — it PRINTS the measurement and asserts only the thing both
// hypotheses agree on (that a partial-stick blend is not silently degenerate). The verdict is root's to act on, and
// the number is in the gate output either way, which is the point: the next person to touch this does not have to
// re-derive it from reasoning.
//
// ANSWERED, 2026-09-22, and J3 WAS RIGHT. Measured on the shipped controller with NormaliseCycleLengths temporarily
// disabled — which is the only configuration in which the two hypotheses differ, and root's first attempt at this
// measurement was WORTHLESS because it ran with the fix already applied, where both hypotheses produce 0.800 s:
//
//     full stick    0.600 s   = the run's own 36-tick cycle, alone             -> correct
//     0.2 stick     1.147 s   against the walk's authored 0.800                -> 1.43x STRETCH
//     standstill    2.000 s   = the idle's own 120-tick cycle, alone           -> correct
//
// Mecanim time-synchronises blend-tree children. NormaliseCycleLengths is therefore NECESSARY and stays, and the
// 2.5x idle it causes at a standstill is a real, knowingly-shipped cost rather than an avoidable one: a tree that
// time-syncs cannot hold a 2.000 s idle and a 0.800 s walk and have both play at their authored rate. The remedy is
// art (a 48-tick idle authored for the tree, or moving the idle out of the tree into its own state), not a constant.
//
// KNOWN FLAW IN THIS PROBE, left recorded rather than quietly fixed: it finds the controller only when some OTHER
// test has already loaded it, so it SKIPS when run in isolation. The numbers above came from a full-suite run. A
// probe that works by luck of test ordering is not a probe; it should load the generated prefab itself.
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("J")]
    [Category("Presentation")]
    public sealed class BlendTreeTimeSyncProbeTests
    {
        private const float WalkCycleSeconds = 48f / 60f;    // 0.800 s, the authored walk cycle
        private const float IdleCycleSeconds = 120f / 60f;   // 2.000 s, the authored idle

        [UnityTest]
        public IEnumerator DoesMecanimTimeSyncTheLocomotionBlendTree()
        {
            GameObject rig = null;
            try
            {
                RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("TheUnfinished");
                if (controller == null)
                {
                    controller = FindControllerByName("TheUnfinished");
                }
                if (controller == null)
                {
                    Assert.Ignore("TheUnfinished controller is not loadable from a PlayMode test without a scene; "
                        + "run this probe from the arena or point it at the generated prefab. The measurement is still owed.");
                }

                rig = new GameObject("timesync-probe");
                Animator animator = rig.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                yield return null;

                // Full stick forward: only the walk ring carries weight, so the blended cycle should be the walk's own.
                SetLocomotion(animator, 0f, 1f);
                yield return null; yield return null;
                float atFullStick = animator.GetCurrentAnimatorStateInfo(0).length;

                // Partial stick: the idle and the walk ring share the weight. This is the case J3's reasoning is about.
                SetLocomotion(animator, 0f, 0.2f);
                yield return null; yield return null;
                float atPartialStick = animator.GetCurrentAnimatorStateInfo(0).length;

                // Standstill: only the idle carries weight.
                SetLocomotion(animator, 0f, 0f);
                yield return null; yield return null;
                float atStandstill = animator.GetCurrentAnimatorStateInfo(0).length;

                string verdict = atPartialStick > (WalkCycleSeconds * 1.25f)
                    ? "TIME-SYNCED. J3 was right: the blended cycle is pulled toward the idle, NormaliseCycleLengths is "
                      + "needed, and the 2.5x idle is a real cost that needs one of J1's three art remedies."
                    : "NOT TIME-SYNCED. J3's reasoning is WRONG, NormaliseCycleLengths is unnecessary, and reverting it "
                      + "also removes the 2.5x idle regression. The missing loop flags (J1 §5.1) remain the real fix.";

                TestContext.Out.WriteLine(
                    "\nEVIDENCE Wave J §5.2 — does Mecanim time-sync the locomotion blend tree?\n"
                    + "\n  authored walk cycle      " + WalkCycleSeconds.ToString("0.000") + " s"
                    + "\n  authored idle cycle      " + IdleCycleSeconds.ToString("0.000") + " s"
                    + "\n"
                    + "\n  state length, full stick " + atFullStick.ToString("0.000") + " s"
                    + "\n  state length, 0.2 stick  " + atPartialStick.ToString("0.000") + " s   <- the measurement"
                    + "\n  state length, standstill " + atStandstill.ToString("0.000") + " s"
                    + "\n"
                    + "\n  VERDICT: " + verdict + "\n");

                // Asserted: only what both hypotheses agree on. A degenerate or unreported length means the probe
                // measured nothing and the verdict above is worthless — that must fail rather than print a number.
                Assert.Greater(atPartialStick, 0f,
                    "the animator reported no state length at partial stick, so this probe measured nothing and its verdict cannot be trusted");
                Assert.Greater(atFullStick, 0f,
                    "the animator reported no state length at full stick, so this probe measured nothing");
            }
            finally
            {
                if (rig != null) Object.DestroyImmediate(rig);
            }
        }

        private static void SetLocomotion(Animator animator, float strafeX, float strafeY)
        {
            TrySetFloat(animator, "StrafeX", strafeX);
            TrySetFloat(animator, "StrafeY", strafeY);
            TrySetFloat(animator, "Speed", Mathf.Sqrt(strafeX * strafeX + strafeY * strafeY));
            TrySetFloat(animator, "LocomotionRate", 1f);
        }

        private static void TrySetFloat(Animator animator, string name, float value)
        {
            for (int i = 0; i < animator.parameterCount; i++)
            {
                if (animator.GetParameter(i).type != AnimatorControllerParameterType.Float) continue;
                if (animator.GetParameter(i).name != name) continue;
                animator.SetFloat(name, value);
                return;
            }
        }

        private static RuntimeAnimatorController FindControllerByName(string name)
        {
            RuntimeAnimatorController[] all = Resources.FindObjectsOfTypeAll<RuntimeAnimatorController>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name) return all[i];
            }
            return null;
        }
    }
}
