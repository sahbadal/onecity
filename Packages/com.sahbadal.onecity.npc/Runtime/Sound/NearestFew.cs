namespace OneCity.Npc
{
    // Finds out who is among the nearest few, without sorting everybody. The answer comes from the frame before.
    internal sealed class NearestFew
    {
        private const int Most = 8;

        private readonly float[] _nearest = new float[Most];
        private int _count = 1;
        private float _limit;

        public NearestFew() => Next(1);

        public void Add(float distance)
        {
            for (int i = 0; i < _count; i++)
            {
                if (distance < _nearest[i])
                    (distance, _nearest[i]) = (_nearest[i], distance);
            }
        }

        public bool IsAmong(float distance) => distance <= _limit * 1.02f;

        /// <summary>Call once per frame, after all have been added.</summary>
        public void Next(int count)
        {
            _limit = _count > 0 ? _nearest[_count - 1] : -1f;
            _count = count > Most ? Most : count;
            for (int i = 0; i < Most; i++)
                _nearest[i] = float.MaxValue;
        }
    }
}
