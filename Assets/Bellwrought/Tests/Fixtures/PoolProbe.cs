// Bellwrought.Tests.Fixtures — runtime (Any Platform) test component. MonoBehaviours cannot live in an Editor-only
// assembly: Unity refuses AddComponent for "editor scripts". Own file: Unity maps MonoBehaviours by file name.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Tests.Fixtures
{
    public sealed class PoolProbe : MonoBehaviour, IPoolable
    {
        public int RentedCount;
        public int ReleasedCount;
        public int Payload;

        public void OnRented()
        {
            RentedCount++;
            Payload = 0; // reset contract: state from the previous life never survives a rent
        }

        public void OnReleased()
        {
            ReleasedCount++;
        }
    }
}
