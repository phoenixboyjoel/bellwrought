// Bellwrought.Capture — fixed-capacity sample store with median / percentile / max; no allocation while sampling.
using System;

namespace Bellwrought.Capture
{
    public sealed class PerfStatistics
    {
        private readonly double[] _values;
        private double[] _sorted;
        private int _count;
        private bool _sortedValid;

        public PerfStatistics(int capacity)
        {
            _values = new double[capacity < 16 ? 16 : capacity];
        }

        public int Count => _count;
        public int Capacity => _values.Length;
        public bool IsFull => _count >= _values.Length;

        public void Add(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            if (_count >= _values.Length) return; // capacity reached: later samples are dropped, never resized mid-run
            _values[_count++] = value;
            _sortedValid = false;
        }

        public void Clear()
        {
            _count = 0;
            _sortedValid = false;
        }

        private void EnsureSorted()
        {
            if (_sortedValid) return;
            if (_sorted == null || _sorted.Length < _count) _sorted = new double[_values.Length];
            Array.Copy(_values, _sorted, _count);
            Array.Sort(_sorted, 0, _count);
            _sortedValid = true;
        }

        public double Median() => Percentile(50.0);

        /// <summary>Nearest-rank percentile (P95 of 100 samples = the 95th smallest value). NaN when empty.</summary>
        public double Percentile(double p)
        {
            if (_count == 0) return double.NaN;
            EnsureSorted();
            if (p <= 0.0) return _sorted[0];
            if (p >= 100.0) return _sorted[_count - 1];
            int rank = (int)Math.Ceiling(p / 100.0 * _count);
            if (rank < 1) rank = 1;
            if (rank > _count) rank = _count;
            return _sorted[rank - 1];
        }

        public double Max()
        {
            if (_count == 0) return double.NaN;
            EnsureSorted();
            return _sorted[_count - 1];
        }

        public double Mean()
        {
            if (_count == 0) return double.NaN;
            double sum = 0.0;
            for (int i = 0; i < _count; i++) sum += _values[i];
            return sum / _count;
        }

        public double Get(int i) => _values[i];
    }
}
