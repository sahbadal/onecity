using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Plays the sounds of the crowd with a few sources that are used again and again, so that it costs little on a headset too.
    internal sealed class CrowdAudio
    {
        private const int StepSources = 8;
        private const int VoiceSources = 5;
        private const float StepReach = 12f;
        // The camera of a third person player is a few metres behind.
        private const float FullyHeard = 3f;
        private const float VoiceReach = 28f;
        private const float WalkStride = 0.74f;
        private const float RunStride = 1.25f;
        private const float SlowestWalk = 0.3f;
        private const float RunsFrom = 2.4f;
        private const float FadePerSecond = 0.5f;
        private const float NightStarts = 20.5f;
        private const float NightEnds = 5.5f;
        private const float CrowdReach = 22f;

        private readonly CrowdSounds _sounds;
        private readonly Transform _parent;
        private readonly float _size;
        private readonly System.Random _random = new System.Random();
        private readonly AudioSource[] _steps = new AudioSource[StepSources];
        private readonly Speaker[] _speakers = new Speaker[VoiceSources];
        private readonly Dictionary<RunningEvent, AudioSource> _events = new Dictionary<RunningEvent, AudioSource>();
        private readonly List<RunningEvent> _over = new List<RunningEvent>();
        private AudioSource _crowd;
        private AudioSource _day;
        private AudioSource _night;
        private int _nextStep;
        private float _playerWalked;
        private readonly NearestFew _walkers = new NearestFew();

        private struct Speaker
        {
            public AudioSource Source;
            public PedestrianBody Body;
            public float Until;
        }

        public CrowdAudio(CrowdSounds sounds, Transform parent, float size)
        {
            _sounds = sounds;
            _parent = parent;
            _size = size;
        }

        /// <summary>Call for everybody who is drawn. "walked" is the way since the last step and belongs to the body.</summary>
        public void Walk(Vector3 position, float speed, ref float walked, Vector3 listener, float dt)
        {
            // Swaying on the spot, as with a headset, is not walking.
            if (speed < SlowestWalk * _size)
                return;
            float distance = (position - listener).sqrMagnitude;
            _walkers.Add(distance);
            float reach = StepReach * _size;
            if (HasStepped(speed, ref walked, dt, out bool isRunning) && _sounds != null && distance < reach * reach && _walkers.IsAmong(distance))
                PlayStep(position, isRunning, _sounds.CrowdStepVolume);
        }

        private bool HasStepped(float speed, ref float walked, float dt, out bool isRunning)
        {
            walked += speed * dt;
            isRunning = speed > RunsFrom * _size;
            if (walked < (isRunning ? RunStride : WalkStride) * _size)
                return false;
            walked = 0f;
            return true;
        }

        public void WalkPlayer(CrowdObstacle player, float dt)
        {
            if (_sounds == null || !_sounds.PlayerSteps)
                return;
            Vector3 velocity = player.Velocity;
            // Falling and jumping are not walking.
            if (Mathf.Abs(velocity.y) > 2f * _size)
                return;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (speed >= SlowestWalk * _size && HasStepped(speed, ref _playerWalked, dt, out bool isRunning))
                PlayStep(player.transform.position, isRunning, _sounds.StepVolume * (isRunning ? 1.2f : 1f));
        }

        private void PlayStep(Vector3 position, bool isRunning, float volume)
        {
            AudioClip clip = CrowdSounds.Pick(isRunning ? _sounds.RunSteps : _sounds.Steps, _random);
            if (clip == null)
                return;
            _nextStep = (_nextStep + 1) % StepSources;
            ref AudioSource source = ref _steps[_nextStep];
            if (source == null)
                source = Create("Step", StepReach);
            source.transform.position = position;
            source.pitch = Between(0.88f, 1.14f);
            source.volume = volume * _sounds.Volume * Between(0.7f, 1f);
            source.clip = clip;
            source.Play();
        }

        /// <summary>The voice for what someone says now. It moves along with the person.</summary>
        public void Say(PedestrianBody body, Resident person, string topic, HashSet<string> facts, float seconds, float now)
        {
            if (_sounds == null || body == null)
                return;
            bool isWoman = person != null && person.IsWoman;
            AudioClip clip = _sounds.PickVoice(topic, facts, isWoman, _random);
            if (clip == null)
                return;

            int choice = 0;
            for (int i = 0; i < _speakers.Length; i++)
            {
                if (_speakers[i].Body == body)
                {
                    choice = i;
                    break;
                }
                if (_speakers[i].Until < _speakers[choice].Until)
                    choice = i;
            }
            ref Speaker speaker = ref _speakers[choice];
            if (speaker.Source == null)
                speaker.Source = Create("Voice", VoiceReach);
            speaker.Body = body;
            speaker.Until = now + seconds;
            // Everybody keeps the same voice.
            float own = ((person != null ? person.Look : 0) % 100) / 100f;
            speaker.Source.pitch = Mathf.Lerp(0.9f, 1.1f, own);
            speaker.Source.volume = _sounds.VoiceVolume * _sounds.Volume;
            speaker.Source.clip = clip;
            speaker.Source.transform.position = body.SpeechPoint;
            speaker.Source.Play();
        }

        /// <summary>Rain is heard everywhere, a festival only around it.</summary>
        public void StartEvent(RunningEvent running)
        {
            CrowdEvent source = running.Source;
            if (source.Sound == null)
                return;
            AudioSource audio = Create(source.name, source.IsEverywhere ? 0f : Mathf.Max(60f, source.Radius * 2.5f));
            audio.transform.position = running.Position + Vector3.up;
            audio.minDistance = Mathf.Max(3f, source.Radius * 0.25f);
            audio.clip = source.Sound;
            audio.loop = source.SoundLoops;
            audio.volume = source.SoundLoops ? 0f : source.SoundVolume;
            audio.Play();
            _events[running] = audio;
        }

        /// <param name="listener">The player's ears.</param>
        public void Update(PedestrianSimulation people, Vector3 listener, float hour, float now, float dt)
        {
            for (int i = 0; i < _speakers.Length; i++)
            {
                ref Speaker speaker = ref _speakers[i];
                if (speaker.Body == null)
                    continue;
                speaker.Source.transform.position = speaker.Body.SpeechPoint;
                if (now < speaker.Until && speaker.Body.gameObject.activeSelf)
                    continue;
                speaker.Source.volume = Mathf.MoveTowards(speaker.Source.volume, 0f, dt * 5f);
                if (speaker.Source.volume > 0f && speaker.Source.isPlaying)
                    continue;
                speaker.Source.Stop();
                speaker.Body = null;
            }
            UpdateEvents(dt);
            if (_sounds == null)
                return;
            _walkers.Next(_sounds.CrowdSteps);

            float night = Mathf.Clamp01(hour >= 12f ? (hour - NightStarts) * 2f : (NightEnds + 1f - hour) * 1.5f);
            float city = _sounds.CityVolume * _sounds.Volume;
            Loop(ref _day, "Day", _sounds.Day, city * (1f - night), dt);
            Loop(ref _night, "Night", _sounds.Night, city * night, dt);
            Loop(ref _crowd, "Crowd", _sounds.Crowd, _sounds.CrowdVolume * _sounds.Volume * GetCrowdedness(people, listener), dt);
        }

        // From 0 to 1. Those nearby count more than those at the edge.
        private float GetCrowdedness(PedestrianSimulation people, Vector3 listener)
        {
            float reach = CrowdReach * _size;
            float sum = 0f;
            for (int i = 0; i < people.Count; i++)
            {
                ref readonly Pedestrian person = ref people[i];
                float distance = person.IsInside ? reach : (person.Position - listener).magnitude;
                if (distance < reach)
                    sum += 1.4f * (1f - distance / reach);
            }
            return Mathf.Sqrt(Mathf.Clamp01(sum / _sounds.LoudCrowd));
        }

        private void UpdateEvents(float dt)
        {
            _over.Clear();
            foreach (KeyValuePair<RunningEvent, AudioSource> pair in _events)
            {
                AudioSource audio = pair.Value;
                if (audio.loop)
                    audio.volume = Mathf.MoveTowards(audio.volume, pair.Key.IsOver ? 0f : pair.Key.Source.SoundVolume, dt * FadePerSecond);
                if (audio.loop ? pair.Key.IsOver && audio.volume <= 0f : !audio.isPlaying)
                    _over.Add(pair.Key);
            }
            foreach (RunningEvent running in _over)
            {
                Object.Destroy(_events[running].gameObject);
                _events.Remove(running);
            }
        }

        private void Loop(ref AudioSource source, string sourceName, AudioClip clip, float volume, float dt)
        {
            if (clip == null)
                return;
            if (source == null)
            {
                source = Create(sourceName, 0f);
                source.loop = true;
                source.volume = 0f;
            }
            if (source.clip != clip)
                source.clip = clip;
            source.volume = Mathf.MoveTowards(source.volume, volume, dt * FadePerSecond);
            if (source.volume > 0f && !source.isPlaying)
                source.Play();
            else if (source.volume <= 0f && source.isPlaying)
                source.Stop();
        }

        /// <param name="reach">0 = the same everywhere.</param>
        private AudioSource Create(string sourceName, float reach)
        {
            var item = new GameObject($"Sound {sourceName}");
            item.transform.SetParent(_parent, false);
            var source = item.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = reach > 0f ? 1f : 0f;
            source.dopplerLevel = 0f;
            if (reach <= 0f)
                return source;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = FullyHeard * _size;
            source.maxDistance = reach * _size;
            return source;
        }

        private float Between(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());
    }
}
