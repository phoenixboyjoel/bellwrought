// Bellwrought.Tests.EditMode.Player - the generated Animator, read as an asset (D-024f). Before Wave E the controller
// was a flat list of one state per clip with no blend tree anywhere, PlayerAnimation.cs:60 was a binary
// "moving ? RunLoop : Idle", and a locked strafe therefore played a forward run sideways. These tests fail if a
// regenerate ever puts that back.
using Bellwrought.Player;
using Bellwrought.Player.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Content")]
    public sealed class PlayerLocomotionControllerTests
    {
        private const float BaseMoveSpeed = 4.65f;

        private static AnimatorController LoadOrIgnore()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerPrefabGenerator.ControllerPath);
            if (controller == null) Assert.Ignore(PlayerPrefabGenerator.ControllerPath + " has not been generated yet (run regenerate_unity_content.ps1)");
            return controller;
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            for (int i = 0; i < sm.states.Length; i++) if (sm.states[i].state.name == name) return sm.states[i].state;
            return null;
        }

        [Test]
        public void EM_Animator_LocomotionIsABlendTreeOverTheEightAuthoredWalks()
        {
            AnimatorController controller = LoadOrIgnore();
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState state = FindState(sm, PlayerLocomotion.LocomotionStateName);
            Assert.IsNotNull(state, "the controller must carry a '" + PlayerLocomotion.LocomotionStateName + "' state");
            BlendTree tree = state.motion as BlendTree;
            Assert.IsNotNull(tree, "Locomotion must be a blend tree, not a single clip: a locked strafe cannot be a forward run");
            Assert.AreEqual(BlendTreeType.FreeformCartesian2D, tree.blendType,
                "Cartesian, measured: Directional smeared a full-speed strafe across walk_ne/walk_e/walk_se/run because it " +
                "weighs the run sample's magnitude against a walk ring that only reaches 0.403 (see the generator's note)");
            Assert.AreEqual(PlayerLocomotion.ParamStrafeX, tree.blendParameter);
            Assert.AreEqual(PlayerLocomotion.ParamStrafeY, tree.blendParameterY);

            ChildMotion[] children = tree.children;
            Assert.AreEqual(PlayerLocomotion.DirectionCount + 2, children.Length, "idle + eight walks + run");

            int idleAtOrigin = 0;
            for (int i = 0; i < children.Length; i++)
            {
                Assert.IsNotNull(children[i].motion, "every blend-tree sample must carry a clip");
                if (PlayerLocomotion.ClipNameOf(children[i].motion.name) == PlayerLocomotion.IdleClip)
                {
                    idleAtOrigin++;
                    Assert.AreEqual(0f, children[i].position.magnitude, 1e-5f, "the idle sits at the origin of the velocity space");
                }
            }
            Assert.AreEqual(1, idleAtOrigin, "exactly one idle sample, at the origin");

            for (int d = 0; d < PlayerLocomotion.DirectionCount; d++)
            {
                string clip = PlayerLocomotion.WalkClips[d];
                Vector2 expected = PlayerLocomotion.WalkSample(d, BaseMoveSpeed);
                bool found = false;
                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i].motion == null || PlayerLocomotion.ClipNameOf(children[i].motion.name) != clip) continue;
                    found = true;
                    Assert.AreEqual(expected.x, children[i].position.x, 1e-3f, clip + " x");
                    Assert.AreEqual(expected.y, children[i].position.y, 1e-3f, clip + " y");
                    break;
                }
                Assert.IsTrue(found, clip + " is imported but not sampled by the blend tree");
            }

            bool run = false;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion == null || PlayerLocomotion.ClipNameOf(children[i].motion.name) != PlayerLocomotion.RunClip) continue;
                run = true;
                Assert.AreEqual(PlayerLocomotion.RunSample(BaseMoveSpeed).y, children[i].position.y, 1e-3f,
                    "run sits at the foot speed the tree produces (Wave J: its authored 36-tick cycle normalised onto the walk's 48)");
                Assert.AreEqual(0f, children[i].position.x, 1e-3f);
            }
            Assert.IsTrue(run, PlayerLocomotion.RunClip + " must still be in the tree: it is the forward sample above walking pace");
        }

        [Test]
        public void EM_Animator_LocomotionRateDrivesTheStateSpeedAndDefaultsToOne()
        {
            AnimatorController controller = LoadOrIgnore();
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState state = FindState(sm, PlayerLocomotion.LocomotionStateName);
            Assert.IsNotNull(state);
            if (!(state.motion is BlendTree)) Assert.Ignore("no blend tree was built (art incomplete); the rate parameter is only meaningful with one");
            Assert.IsTrue(state.speedParameterActive, "the foot-speed rule must be a state speed multiplier, not animator.speed (which is the combat clock)");
            Assert.AreEqual(PlayerLocomotion.ParamLocomotionRate, state.speedParameter);

            AnimatorControllerParameter[] ps = controller.parameters;
            bool found = false;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name != PlayerLocomotion.ParamLocomotionRate) continue;
                found = true;
                Assert.AreEqual(AnimatorControllerParameterType.Float, ps[i].type);
                Assert.AreEqual(1f, ps[i].defaultFloat, 1e-6f, "an undriven controller must not freeze the locomotion state at speed 0");
            }
            Assert.IsTrue(found, "the controller must declare " + PlayerLocomotion.ParamLocomotionRate);

            // and the parameters the driver writes every frame
            string[] required = { PlayerLocomotion.ParamSpeed, PlayerLocomotion.ParamStrafeX, PlayerLocomotion.ParamStrafeY, PlayerLocomotion.ParamLocked };
            for (int r = 0; r < required.Length; r++)
            {
                bool present = false;
                for (int i = 0; i < ps.Length; i++) if (ps[i].name == required[r]) present = true;
                Assert.IsTrue(present, "missing animator parameter " + required[r]);
            }
        }

        [Test]
        public void EM_Animator_FourDirectionalDodgeStatesExist()
        {
            AnimatorController controller = LoadOrIgnore();
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            string[] clips = { PlayerLocomotion.DodgeForwardClip, PlayerLocomotion.DodgeBackClip, PlayerLocomotion.DodgeLeftClip, PlayerLocomotion.DodgeRightClip };
            for (int i = 0; i < clips.Length; i++)
            {
                AnimatorState state = FindState(sm, clips[i]);
                Assert.IsNotNull(state, "the roll selects '" + clips[i] + "' by name; the controller has no such state");
                Assert.IsNotNull(state.motion, clips[i] + " state carries no clip");
            }
        }
    }
}
