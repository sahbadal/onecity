using UnityEngine;

namespace OneCity.Npc
{
    // Decides when one person looks at or greets the player.
    internal struct PlayerAttention
    {
        private const float LookDistance = 4.5f;
        private const float GreetDistance = 2f;
        private const float GreetAfter = 0.8f;
        private const float GreetSeconds = 2f;

        private float _lookUntil;
        private float _lookAgainAt;
        private float _closeTime;
        private float _greetUntil;
        private float _greetAgainAt;

        public bool IsLooking(float time) => time < _lookUntil;
        public bool IsGreeting(float time) => time < _greetUntil;

        /// <summary>Returns true at the moment a greeting starts.</summary>
        public bool Update(in Pedestrian person, Vector3 player, float time, float dt, float size)
        {
            Vector3 toPlayer = player - person.Position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude / size;
            bool canSee = distance < LookDistance && Vector3.Dot(person.Forward, toPlayer) > -0.2f * distance * size;
            if (!canSee || person.IsFleeing)
            {
                _closeTime = 0f;
                return false;
            }

            if (time >= _lookAgainAt)
            {
                _lookUntil = time + Random.Range(1.2f, 3f);
                _lookAgainAt = _lookUntil + Random.Range(4f, 12f);
            }

            _closeTime = distance < GreetDistance ? _closeTime + dt : 0f;
            if (_closeTime < GreetAfter || time < _greetAgainAt)
                return false;

            _greetUntil = time + GreetSeconds;
            _greetAgainAt = time + Random.Range(25f, 45f);
            _lookUntil = Mathf.Max(_lookUntil, _greetUntil + 1f);
            return true;
        }
    }
}
