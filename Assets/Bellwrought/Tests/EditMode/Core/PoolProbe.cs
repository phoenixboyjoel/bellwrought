// Bellwrought.Tests.EditMode — pooled test component (own file: Unity maps MonoBehaviours by file name).
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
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
