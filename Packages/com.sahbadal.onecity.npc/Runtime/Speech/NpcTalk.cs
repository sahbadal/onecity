using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>One talk between a player and a person. Start it with PedestrianSystem.TalkTo.</summary>
    public sealed class NpcTalk
    {
        private const float ThinkSeconds = 0.5f;
        private const float MaxVoiceSeconds = 12f;
        private const float PatienceSeconds = 25f;
        private const float GreetSeconds = 1.6f;
        private const float GoodbyeSeconds = 1.4f;
        private const int HistoryLength = 12;

        private readonly PedestrianSystem _system;
        private readonly Transform _player;
        private readonly List<string> _history = new List<string>();
        private readonly object _lock = new object();
        private readonly float _greetUntil;
        private float _now;
        private float _speakUntil;
        private float _answerAt = float.MaxValue;
        private float _leaveAt = float.MaxValue;
        private string _topic;
        private string _usualAnswer;
        private string _voiceAnswer;
        private bool _hasVoiceAnswer;
        private int _asked;

        internal NpcTalk(PedestrianSystem system, int id, Resident person, Transform player, float now)
        {
            _system = system;
            _player = player;
            Id = id;
            Person = person;
            _now = now;
            _greetUntil = now + GreetSeconds;
            _topic = SpeechLines.Greeting;
            _answerAt = now + ThinkSeconds;
        }

        internal int Id { get; }
        internal bool HasLeft { get; private set; }
        internal bool IsGreeting => _now < _greetUntil;
        internal Vector3 PlayerPosition => _player != null ? _player.position : default;

        public Resident Person { get; }

        public Vector3 PersonPosition { get; internal set; }

        /// <summary>The last thing that the person said.</summary>
        public string LastLine { get; private set; } = "";

        /// <summary>What was said so far, oldest first.</summary>
        public IReadOnlyList<string> History => _history;

        public bool IsSpeaking => _now < _speakUntil;

        /// <summary>The player has asked something and the answer is still to come.</summary>
        public bool IsThinking => _answerAt < float.MaxValue;

        /// <summary>The person has walked on or run away, or the player has.</summary>
        public bool IsOver { get; private set; }

        public event Action<string> Said;
        public event Action Ended;

        /// <summary>Asks one of the questions of the Speech Lines.</summary>
        public void Ask(SpeechLines.Question question) => Ask(question.Topic, question.Text);

        /// <summary>Says anything, for example typed or spoken by the player.</summary>
        public void Say(string text)
        {
            if (!string.IsNullOrWhiteSpace(text))
                Ask(_system.FindTopic(text), text);
        }

        /// <summary>Says goodbye. The person walks on.</summary>
        public void End()
        {
            if (IsOver)
                return;
            Speak(_system.FindLine(this, SpeechLines.Goodbye));
            _leaveAt = _now + GoodbyeSeconds;
            Finish();
        }

        private void Ask(string topic, string text)
        {
            if (IsOver || string.IsNullOrEmpty(topic))
                return;
            Remember($"Player: {text}");
            _topic = topic;
            _answerAt = _now + ThinkSeconds;
            _asked++;
            lock (_lock)
                _hasVoiceAnswer = false;

            INpcVoice voice = _system.Voice;
            if (voice == null)
                return;
            _usualAnswer = _system.FindLine(this, topic);
            _answerAt = _now + MaxVoiceSeconds;
            _system.ShowThinking(this, MaxVoiceSeconds);
            int number = _asked;
            voice.Answer(_system.Describe(this, topic, text, _usualAnswer), answer => Receive(number, answer));
        }

        // May come from another thread, and too late.
        private void Receive(int number, string answer)
        {
            lock (_lock)
            {
                if (number != _asked)
                    return;
                _voiceAnswer = answer;
                _hasVoiceAnswer = true;
            }
        }

        internal void Update(float now)
        {
            _now = now;
            if (IsOver)
            {
                HasLeft |= now >= _leaveAt;
                return;
            }

            lock (_lock)
            {
                if (_hasVoiceAnswer)
                {
                    _hasVoiceAnswer = false;
                    _usualAnswer = string.IsNullOrWhiteSpace(_voiceAnswer) ? _usualAnswer : _voiceAnswer.Trim();
                    _answerAt = now;
                }
            }
            if (now >= _answerAt)
            {
                _answerAt = float.MaxValue;
                string answer = _usualAnswer ?? _system.FindLine(this, _topic) ?? _system.FindLine(this, SpeechLines.Unknown);
                _usualAnswer = null;
                Speak(answer);
            }
            else if (!IsThinking && now > Mathf.Max(_speakUntil, _greetUntil) + PatienceSeconds)
            {
                End();
            }
        }

        /// <summary>Ends it without a word, because one of them is gone.</summary>
        internal void BreakOff()
        {
            HasLeft = true;
            if (!IsOver)
                Finish();
        }

        private void Speak(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            LastLine = text;
            Remember($"{Person?.Name}: {text}");
            _speakUntil = _now + _system.Speak(Id, text);
            Said?.Invoke(text);
        }

        private void Remember(string line)
        {
            if (_history.Count == HistoryLength)
                _history.RemoveAt(0);
            _history.Add(line);
        }

        private void Finish()
        {
            IsOver = true;
            _answerAt = float.MaxValue;
            Ended?.Invoke();
        }
    }
}
