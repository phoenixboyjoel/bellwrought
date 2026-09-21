// Bellwrought.Tests.EditMode.Hub — the facing cone HubInteractor gained in Wave D (D5, defect D-1).
// Before this, selection was "nearest reach point inside its radius" with no facing term at all, which is why a session
// log reads "[Hub] return plinth -> Morrowfang" while the player believed they were pressing a Warden Door. The cone is
// pure geometry over tick-owned state (motor position and yaw, authored prop and reach points), so it is provable here
// without a scene, a driver or a player — which is also the point: an ISimulationStep must not depend on render state.
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F1")]
    [Category("Hub")]
    public sealed class HubInteractorFacingTests
    {
        /// <summary>A station with no behaviour: only a prop position and a reach point, which is all the cone reads.</summary>
        private sealed class ProbeStation : HubStation
        {
            public override StationKind Kind => StationKind.ReturnPlinth;
            public override string Title => "Probe";
            public override string StatusLine => "";
            public override void Interact() { }
        }

        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) { Object.DestroyImmediate(_go); _go = null; }
        }

        private HubStation StationAt(Vector3 prop, Vector3 reach, float radius)
        {
            _go = new GameObject("ProbeStation");
            _go.transform.position = prop;
            ProbeStation s = _go.AddComponent<ProbeStation>();
            s.ConfigureReach(reach, radius);
            return s;
        }

        [Test]
        public void Cone_AcceptsWhatYouLookAt_AndRejectsWhatIsBesideOrBehindYou()
        {
            // A Warden Door: prop on the 13.2 m circle, reach point 1.8 m inside it (CloisterLayout).
            HubStation door = StationAt(new Vector3(0f, 0f, 13.2f), new Vector3(0f, 0f, 11.4f), CloisterLayout.InteractRadius);
            Vector3 player = new Vector3(0f, 0f, 11.4f);

            Assert.AreEqual(1f, HubInteractor.FacingTowards(Vector3.forward, player, door), 1e-4f, "looking straight at it");
            Assert.Less(HubInteractor.FacingTowards(Vector3.back, player, door), HubInteractor.FacingDot, "back to it");
            Assert.Less(HubInteractor.FacingTowards(Vector3.right, player, door), HubInteractor.FacingDot, "side on");

            // The cone edge is 60 degrees either side, and it is inclusive at the edge.
            Vector3 edge = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward;
            Assert.GreaterOrEqual(HubInteractor.FacingTowards(edge, player, door), HubInteractor.FacingDot - 1e-4f);
            Vector3 justOutside = Quaternion.Euler(0f, 62f, 0f) * Vector3.forward;
            Assert.Less(HubInteractor.FacingTowards(justOutside, player, door), HubInteractor.FacingDot);
        }

        [Test]
        public void Cone_IgnoresHeight_AndNeverLocksYouOutWhenStandingInsideTheProp()
        {
            HubStation plinth = StationAt(new Vector3(0f, 1.4f, -6f), new Vector3(0f, 0f, -6f), CloisterLayout.InteractRadius);

            // The prop is 1.4 m up; a planar comparison must not see that as "not looking at it".
            Assert.AreEqual(1f, HubInteractor.FacingTowards(Vector3.back, new Vector3(0f, 0f, -4f), plinth), 1e-4f);

            // Standing on the prop: the direction vector degenerates, so range alone decides rather than a NaN.
            Assert.AreEqual(1f, HubInteractor.FacingTowards(Vector3.forward, new Vector3(0f, 0f, -6f), plinth), 1e-4f);
            // No facing at all (a motor that has never turned) must not lock the player out either.
            Assert.AreEqual(1f, HubInteractor.FacingTowards(Vector3.zero, new Vector3(0f, 0f, -4f), plinth), 1e-4f);
        }

        [Test]
        public void Cone_SeparatesTheReturnPlinthFromAWardenDoorOnTheSameWalk()
        {
            // The reported case: walking north up the entrance axis toward a door, passing the Return Plinth.
            HubStation plinth = StationAt(new Vector3(0f, 0f, -6.2f), new Vector3(0f, 0f, -7.4f), CloisterLayout.InteractRadius);
            Vector3 walkingNorth = Vector3.forward;
            Vector3 beside = new Vector3(0f, 0f, -6.6f); // inside the plinth's prompt radius, plinth ahead-ish

            // Facing away from the plinth (north, with the plinth now behind) it must not answer.
            Assert.Less(HubInteractor.FacingTowards(walkingNorth, new Vector3(0f, 0f, -5.6f), plinth), HubInteractor.FacingDot,
                "walking past it northward, the plinth is behind you and must not answer");
            // Turning back to it does.
            Assert.Greater(HubInteractor.FacingTowards(Vector3.back, new Vector3(0f, 0f, -5.6f), plinth), HubInteractor.FacingDot);
            // And standing south of it looking north, it is genuinely in front, so it does answer.
            Assert.Greater(HubInteractor.FacingTowards(walkingNorth, beside, plinth), HubInteractor.FacingDot);
        }

        [Test]
        public void FacingDot_IsSixtyDegreesEitherSide()
        {
            Assert.AreEqual(Mathf.Cos(60f * Mathf.Deg2Rad), HubInteractor.FacingDot, 1e-4f);
        }
    }
}
