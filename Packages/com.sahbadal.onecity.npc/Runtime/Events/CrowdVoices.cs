using UnityEngine;

namespace OneCity.Npc
{
    // A few sound sources that the whole crowd shares.
    internal sealed class CrowdVoices
    {
        private const int Voices = 8;
        private const float HearingDistance = 60f;

        private readonly AudioSource[] _sources = new AudioSource[Voices];
        private readonly Transform _parent;
        private int _next;

        public CrowdVoices(Transform parent) => _parent = parent;

        public void Play(CrowdEvent.Response response, Vector3 position, Vector3 listener)
        {
            if (response.Sounds == null || response.Sounds.Length == 0 || Random.value > response.SoundChance)
                return;
            AudioClip clip = response.Sounds[Random.Range(0, response.Sounds.Length)];
            if (clip == null || Vector3.Distance(position, listener) > HearingDistance)
                return;

            for (int i = 0; i < Voices; i++)
            {
                int index = (_next + i) % Voices;
                if (_sources[index] == null)
                    _sources[index] = CreateSource();
                if (_sources[index].isPlaying)
                    continue;
                _next = index + 1;
                _sources[index].transform.position = position + Vector3.up * 1.6f;
                _sources[index].clip = clip;
                _sources[index].pitch = Random.Range(0.88f, 1.15f);
                _sources[index].Play();
                return;
            }
        }

        private AudioSource CreateSource()
        {
            var voice = new GameObject("Voice");
            voice.transform.SetParent(_parent, false);
            var source = voice.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = HearingDistance;
            return source;
        }
    }
}
