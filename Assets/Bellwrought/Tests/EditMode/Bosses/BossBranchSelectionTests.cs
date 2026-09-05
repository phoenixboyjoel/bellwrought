// Bellwrought.Tests.EditMode.Bosses — QA_MATRIX E12 (BossBranchSelectionTests.BranchFrozenAtTellStart) and the structural
// input-isolation checks of E24 (Snapshot_HasNoInputTypes, Asmdef_BossesDoesNotReferenceInput). A4 §13.1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    [Category("Boss")]
    public sealed class BossBranchSelectionTests
    {
        /// <summary>
        /// Drive the machine with a snapshot stream that changes wildly after Telegraph entry (distance, angle, player state,
        /// health). CurrentBranch must stay byte-identical until Recover exits; no Cancel may occur; ForceNext during the branch
        /// must not replace it. Then prove the only cancel paths are the interrupts (Break, Death, InvalidPath).
        /// </summary>
        [Test]
        public void BranchFrozenAtTellStart()
        {
            BossTestData.Rig rig = new BossTestData.Rig(seed: 77u);
            BossStateMachine m = rig.Machine;
            m.Begin(0);
            Assert.AreEqual(BossState.Acquire, m.State);

            long tick = 0;
            BranchInstance frozen = BranchInstance.None;
            // player standing 2.0 m in front: snap / rake / rake_bite are eligible
            while (!m.CurrentBranch.IsValid && tick < 600)
            {
                m.Tick(rig.Snapshot(tick, 2.0f));
                tick++;
            }
            Assert.IsTrue(m.CurrentBranch.IsValid, "a branch must be selected within 10 s at 2 m");
            Assert.AreEqual(BossState.Telegraph, m.State, "the branch is frozen exactly at Telegraph entry");
            frozen = m.CurrentBranch;
            Assert.AreEqual(frozen.TellStartTick, frozen.SelectionTick, "selection and tell start coincide: nothing is chosen after the tell begins");
            SelectionRecord rec;
            Assert.IsTrue(m.Audit.TryGetLatest(out rec));
            Assert.AreEqual(frozen.TellStartTick, rec.TellStartTick, "audit row stamped with the tell start");
            Assert.AreEqual(frozen.BranchIndex, rec.BranchIndex);

            // wild stream: teleporting player, healing, guarding, dodging, huge distance, boss health dropping (but above the floor)
            XorShift128 chaos = new XorShift128(999u);
            int ticksInBranch = 0;
            while (m.State == BossState.Telegraph || m.State == BossState.Attack || m.State == BossState.Recover)
            {
                float d = 0.3f + chaos.NextFloat01() * 14f;
                float a = -180f + chaos.NextFloat01() * 360f;
                PlayerCommittedState st = (PlayerCommittedState)chaos.NextInt(0, 14);
                float hp = 700f + chaos.NextFloat01() * 400f;
                m.ForceNext(BossTestData.Pounce, true);   // a queued force must not touch the live branch
                m.Tick(rig.Snapshot(tick, d, a, st, hp));
                tick++;
                ticksInBranch++;
                Assert.AreEqual(BranchCancelReason.None, m.LastCancel);
                Assert.Less(ticksInBranch, 2000, "branch never ended");
                bool stillInBranch = m.State == BossState.Telegraph || m.State == BossState.Attack || m.State == BossState.Recover;
                if (!stillInBranch) break;   // Recover exited during this tick; the branch is released now
                Assert.AreEqual(frozen, m.CurrentBranch, "tick " + (tick - 1) + " state " + m.State + ": frozen branch changed");
            }
            Assert.Greater(ticksInBranch, 60, "tell + active + recovery of any Morrowfang branch spans more than a second");
            m.ClearForced();
            Assert.IsFalse(m.CurrentBranch.IsValid, "branch released at Recover exit");
            Assert.AreEqual(1, rig.Listener.Completions);
            Assert.AreEqual(0, rig.Listener.Cancels);
            Assert.AreEqual(BossState.Acquire, m.State);
            Assert.IsTrue(m.Audit.TryGetLatest(out rec));
            Assert.Greater(rec.RecoverStartTick, rec.TellStartTick, "audit row stamped with recover start");
            Assert.AreEqual(BranchCancelReason.None, rec.Cancel);

            // --- interrupts are the only cancel paths ---
            FreezeAgain(rig, ref tick);
            m.NotifyBreak(tick);
            Assert.AreEqual(BossState.Stagger, m.State);
            Assert.AreEqual(BranchCancelReason.Break, m.LastCancel);
            Assert.IsFalse(m.CurrentBranch.IsValid);
            Assert.IsTrue(m.Audit.TryGetLatest(out rec));
            Assert.AreEqual(BranchCancelReason.Break, rec.Cancel);
            // Stagger(Break) → RiposteWindow → Recover → Acquire, timings from BreakTuning (measured on state-entry ticks)
            long staggerStart = m.StateEnteredTick;
            Assert.AreEqual(tick, staggerStart);
            while (m.State == BossState.Stagger && tick < staggerStart + 1000) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.AreEqual(BossState.RiposteWindow, m.State);
            Assert.AreEqual(rig.Runtime.Break.BreakStaggerTicks, m.StateEnteredTick - staggerStart, "bespoke stagger 0.6 s before the window");
            long riposteStart = m.StateEnteredTick;
            while (m.State == BossState.RiposteWindow && tick < staggerStart + 1000) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.AreEqual(BossState.Recover, m.State);
            Assert.AreEqual(rig.Runtime.Break.RiposteTicks, m.StateEnteredTick - riposteStart, "RiposteWindow lasts exactly 2.4 s (144 ticks)");
            long recoverStart = m.StateEnteredTick;
            while (m.State == BossState.Recover && tick < staggerStart + 1000) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.AreEqual(BossState.Acquire, m.State);
            Assert.AreEqual(rig.Runtime.Break.GetUpTicks, m.StateEnteredTick - recoverStart, "get-up ≥ animation truth");
            Assert.AreEqual(0f, rig.Break.Meter, "meter reset after the riposte");

            FreezeAgain(rig, ref tick);
            m.NotifyInvalidPath(tick);
            Assert.AreEqual(BranchCancelReason.InvalidPath, m.LastCancel);
            Assert.AreEqual(BossState.Recover, m.State);
            while (m.State != BossState.Acquire) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }

            FreezeAgain(rig, ref tick);
            m.NotifyDeath(tick);
            Assert.AreEqual(BranchCancelReason.Death, m.LastCancel);
            Assert.AreEqual(BossState.Death, m.State);
            for (int i = 0; i < rig.Runtime.Lifecycle.DeathTicks + 1; i++) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.AreEqual(BossState.EncounterComplete, m.State);
            Assert.AreEqual(3, rig.Listener.Cancels, "exactly the three interrupts cancelled a branch");
        }

        private static void FreezeAgain(BossTestData.Rig rig, ref long tick)
        {
            BossStateMachine m = rig.Machine;
            long start = tick;
            while (!m.CurrentBranch.IsValid && tick < start + 2000) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.IsTrue(m.CurrentBranch.IsValid, "re-freeze");
            // step into Attack so an active window is live when we interrupt
            while (m.State == BossState.Telegraph) { m.Tick(rig.Snapshot(tick, 2.0f)); tick++; }
            Assert.AreEqual(BossState.Attack, m.State);
        }

        /// <summary>The 12 required states exist, once each, in spec order (§10.7).</summary>
        [Test]
        public void BossState_HasExactlyTheTwelveRequiredStates()
        {
            string[] required = { "Dormant", "Intro", "Acquire", "Reposition", "Telegraph", "Attack", "Recover", "PhaseTransition", "Stagger", "RiposteWindow", "Death", "EncounterComplete" };
            string[] actual = Enum.GetNames(typeof(BossState));
            CollectionAssert.AreEqual(required, actual);
        }

        [Test]
        public void DamageAccepting_StatesMatchA4Table()
        {
            BossState[] accepting = { BossState.Acquire, BossState.Reposition, BossState.Telegraph, BossState.Attack, BossState.Recover, BossState.Stagger, BossState.RiposteWindow };
            foreach (BossState s in Enum.GetValues(typeof(BossState)))
            {
                bool expected = Array.IndexOf(accepting, s) >= 0;
                Assert.AreEqual(expected, BossStateMachine.IsDamageAccepting(s), s.ToString());
            }
        }

        /// <summary>A4 §4.4 structural rule: no snapshot field type comes from the input layer, and every field is an immutable value.</summary>
        [Test]
        public void Snapshot_HasNoInputTypes()
        {
            FieldInfo[] fields = typeof(SelectionSnapshot).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.Greater(fields.Length, 20, "snapshot has fields");
            string[] forbiddenNames = { "InputIntent", "IInputSource", "InputPhase", "ICameraFrame", "IPlayerObservable", "RecentAction", "PlayerAction" };
            List<string> failures = new List<string>();
            foreach (FieldInfo f in fields)
            {
                Type t = f.FieldType;
                string ns = t.Namespace ?? "";
                if (ns.StartsWith("Bellwrought.Input", StringComparison.Ordinal)) failures.Add(f.Name + ": type from Bellwrought.Input");
                if (ns.StartsWith("UnityEngine.InputSystem", StringComparison.Ordinal)) failures.Add(f.Name + ": type from UnityEngine.InputSystem");
                if (Array.IndexOf(forbiddenNames, t.Name) >= 0) failures.Add(f.Name + ": forbidden type " + t.Name);
                if (t.Name.IndexOf("Input", StringComparison.OrdinalIgnoreCase) >= 0) failures.Add(f.Name + ": type name mentions Input (" + t.Name + ")");
                if (!t.IsValueType) failures.Add(f.Name + ": reference-typed field " + t.FullName + " (snapshot must be value-only)");
                if (!f.IsInitOnly) failures.Add(f.Name + ": not readonly");
            }
            Assert.IsTrue(typeof(SelectionSnapshot).IsValueType, "SelectionSnapshot is a struct");
            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        /// <summary>A4 CR-4: Bellwrought.Bosses never references Input, Player or Camera; only Contracts, Core (and Combat once it exists).</summary>
        [Test]
        public void Asmdef_BossesDoesNotReferenceInput()
        {
            string path = Path.Combine(Application.dataPath, "Bellwrought/Scripts/Bosses/Bellwrought.Bosses.asmdef");
            Assert.IsTrue(File.Exists(path), path);
            AsmdefJson json = JsonUtility.FromJson<AsmdefJson>(File.ReadAllText(path));
            Assert.AreEqual("Bellwrought.Bosses", json.name);
            string[] allowed = { "Bellwrought.Contracts", "Bellwrought.Core", "Bellwrought.Combat" };
            foreach (string r in json.references)
            {
                Assert.IsFalse(r.StartsWith("GUID:", StringComparison.OrdinalIgnoreCase), "name references only: " + r);
                Assert.Contains(r, allowed, "reference outside SHARED_CONTRACTS §9: " + r);
                Assert.AreNotEqual("Bellwrought.Input", r);
                Assert.AreNotEqual("Bellwrought.Player", r);
                Assert.AreNotEqual("Bellwrought.Camera", r);
            }
            Assert.IsFalse(json.autoReferenced, "WAVE_B_RULES §3: autoReferenced false");
        }

        [Serializable]
        private sealed class AsmdefJson
        {
            public string name = "";
            public string[] references = new string[0];
            public bool autoReferenced = true;
        }
    }
}
