using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Draws less of the crowd while the game is too slow, and carefully more again when it is fast enough.</summary>
    internal sealed class FrameGuard
    {
        private const float LowestShare = 0.4f;
        private const float Tolerance = 0.9f;
        private const float LongestHitch = 0.25f;
        private const int WarmUpSeconds = 3;
        private const int ShortestWait = 8;
        private const int LongestWait = 240;

        private float _time;
        private int _frames;
        private int _seconds;
        private int _calmSeconds;
        private int _wait = ShortestWait;
        private bool _drewMore;

        /// <summary>From 0.4 to 1: how much of the drawing limits to use.</summary>
        public float Share { get; private set; } = 1f;

        /// <param name="frameRate">What the game should reach. 0 = never draw less.</param>
        public void Update(float frameTime, float frameRate)
        {
            if (frameRate <= 0f)
            {
                Share = 1f;
                return;
            }
            // A single hitch, such as loading something, says nothing about the crowd.
            if (frameTime > LongestHitch)
                return;

            _time += frameTime;
            _frames++;
            if (_time < 1f)
                return;
            float reached = _frames / _time;
            _time = 0f;
            _frames = 0;
            if (++_seconds <= WarmUpSeconds)
                return;

            _calmSeconds++;
            if (reached < frameRate * Tolerance)
            {
                // Too slow again soon after drawing more: wait longer before the next try, so it does not go up and down.
                if (_drewMore && _calmSeconds <= ShortestWait)
                    _wait = Mathf.Min(_wait * 2, LongestWait);
                Share = Mathf.Max(LowestShare, Share * 0.85f);
                _drewMore = false;
                _calmSeconds = 0;
            }
            else if (Share < 1f && _calmSeconds >= _wait)
            {
                Share = Mathf.Min(1f, Share + 0.1f);
                _drewMore = true;
                _calmSeconds = 0;
            }
        }
    }
}
