// Bellwrought.Tests.EditMode.Player - what the blend tree actually produces, read out of a live Animator rather than
// asserted from the asset. This is the closest thing to "does a strafe read correctly" that a headless run can prove:
// it does not show the pose, but it does show which authored clips carry the weight. Before Wave E the answer for a
// locked strafe was "unfinished_run_loop, weight 1", which is the bug D-024f exists to fix.
// If the editor refuses to evaluate an Animator outside Play Mode the fixture ignores rather than fails - the claim is
// then simply unproven, which is the honest outcome.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Player;
using Bellwrought.Player.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Content")]
    public sealed class PlayerBlendWeightTests
    {
        private GameObject _instance;
        private Animator _animator;

        [SetUp]
        public void SetUp()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabGenerator.PrefabPath);
            if (prefab == null) Assert.Ignore(PlayerPrefabGenerator.PrefabPath + " has not been generated yet");
            _instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            _animator = _instance.GetComponentInChildren<Animator>(true);
            if (_animator == null || _animator.runtimeAnimatorController == null) Assert.Ignore("the generated prefab carries no Animator controller");
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.Rebind();
        }

        [TearDown]
        public void TearDown()
        {
            if (_instance != null) Object.DestroyImmediate(_instance);
            _instance = null;
            _animator = null;
        }

        /// <summary>Drives the blend parameters and returns clip name -> weight for the state the Animator settles in.</summary>
        private Dictionary<string, float> WeightsAt(float strafeX, float strafeY, bool locked)
        {
            _animator.SetFloat(PlayerLocomotion.ParamStrafeX, strafeX);
            _animator.SetFloat(PlayerLocomotion.ParamStrafeY, strafeY);
            _animator.SetFloat(PlayerLocomotion.ParamSpeed, Mathf.Sqrt(strafeX * strafeX + strafeY * strafeY));
            _animator.SetBool(PlayerLocomotion.ParamLocked, locked);
            _animator.SetFloat(PlayerLocomotion.ParamLocomotionRate, 1f);
            _animator.Update(0f);
            _animator.Update(0.25f);   // past any cross-fade into the locomotion state
            _animator.Update(0.25f);

            AnimatorClipInfo[] infos = _animator.GetCurrentAnimatorClipInfo(0);
            if (infos == null || infos.Length == 0)
                Assert.Ignore("this editor will not evaluate an Animator outside Play Mode; blend weights are unproven here");
            Dictionary<string, float> weights = new Dictionary<string, float>();
            for (int i = 0; i < infos.Length; i++)
            {
                if (infos[i].clip == null) continue;
                // An imported FBX take is "unfinished|unfinished_walk_e_loop"; the table holds the clip half.
                string name = PlayerLocomotion.ClipNameOf(infos[i].clip.name);
                float w;
                weights[name] = weights.TryGetValue(name, out w) ? w + infos[i].weight : infos[i].weight;
            }
            // The measured weights go into the NUnit output for this test, so the committed TestResults XML carries the
            // numbers and not just the verdict. This is the only evidence a headless run can give about how a strafe reads.
            TestContext.WriteLine("StrafeX " + strafeX.ToString("0.###") + " StrafeY " + strafeY.ToString("0.###") +
                                  (locked ? " locked" : " free") + " -> " + Dump(weights));
            return weights;
        }

        private static float Weight(Dictionary<string, float> weights, string clip)
        {
            float w;
            return weights.TryGetValue(clip, out w) ? w : 0f;
        }

        private static string Dump(Dictionary<string, float> weights)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, float> kv in weights)
            {
                if (kv.Value <= 0.0001f) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(kv.Key).Append(' ').Append(kv.Value.ToString("0.000"));
            }
            return sb.Length > 0 ? sb.ToString() : "(nothing weighted)";
        }

        [Test]
        public void EM_Blend_FullSpeedForwardIsTheRunClip()
        {
            Dictionary<string, float> w = WeightsAt(0f, 1f, false);
            Assert.Greater(Weight(w, PlayerLocomotion.RunClip), 0.6f, "running forward should be mostly the run clip: " + Dump(w));
            Assert.Less(Weight(w, PlayerLocomotion.WalkClips[(int)LocomotionDirection.E]), 0.05f, Dump(w));
            Assert.Less(Weight(w, PlayerLocomotion.WalkClips[(int)LocomotionDirection.W]), 0.05f, Dump(w));
        }

        [Test]
        public void EM_Blend_LockedStrafeIsTheLateralWalkNotTheRun()
        {
            Dictionary<string, float> right = WeightsAt(1f, 0f, true);
            Assert.Greater(Weight(right, PlayerLocomotion.WalkClips[(int)LocomotionDirection.E]), 0.6f,
                "a full-speed strafe to the right must be the authored right-step clip: " + Dump(right));
            Assert.Less(Weight(right, PlayerLocomotion.RunClip), 0.15f,
                "the old behaviour - a forward run played sideways - must not come back: " + Dump(right));
            Assert.Less(Weight(right, PlayerLocomotion.WalkClips[(int)LocomotionDirection.W]), 0.05f, Dump(right));

            Dictionary<string, float> left = WeightsAt(-1f, 0f, true);
            Assert.Greater(Weight(left, PlayerLocomotion.WalkClips[(int)LocomotionDirection.W]), 0.6f,
                "and strafing left is the left-step clip, not the mirror of nothing: " + Dump(left));
            Assert.Less(Weight(left, PlayerLocomotion.WalkClips[(int)LocomotionDirection.E]), 0.05f, Dump(left));
        }

        [Test]
        public void EM_Blend_LockedBackpedalIsTheBackwardWalk()
        {
            Dictionary<string, float> w = WeightsAt(0f, -1f, true);
            Assert.Greater(Weight(w, PlayerLocomotion.WalkClips[(int)LocomotionDirection.S]), 0.6f,
                "backing away from a boss must play the backward walk: " + Dump(w));
            Assert.Less(Weight(w, PlayerLocomotion.RunClip), 0.05f, Dump(w));
        }

        [Test]
        public void EM_Blend_StandingStillIsTheIdle()
        {
            Dictionary<string, float> w = WeightsAt(0f, 0f, false);
            Assert.Greater(Weight(w, PlayerLocomotion.IdleClip), 0.9f, "no stick, no stride: " + Dump(w));
        }

        [Test]
        public void EM_Blend_DiagonalUsesTheDiagonalClip()
        {
            float d = 0.70710678f;
            Dictionary<string, float> w = WeightsAt(d, d, true);
            Assert.Greater(Weight(w, PlayerLocomotion.WalkClips[(int)LocomotionDirection.NE]), 0.3f,
                "a forward-right strafe leans on the authored NE clip: " + Dump(w));
            Assert.Less(Weight(w, PlayerLocomotion.WalkClips[(int)LocomotionDirection.SW]), 0.02f, Dump(w));
        }
    }
}
