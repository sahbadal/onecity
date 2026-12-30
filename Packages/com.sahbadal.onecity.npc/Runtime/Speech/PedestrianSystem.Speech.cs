using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OneCity.Npc
{
    // Talking with the player, and the words above people's heads.
    public sealed partial class PedestrianSystem
    {
        private const float HearDistance = 9f;
        private const float WalkAwayDistance = 4.5f;
        private const float LookBeforeTalk = -0.2f;
        private const int MaxBubbles = 6;
        private const float PoliteShare = 0.35f;
        private const float NearlyShare = 0.5f;
        private const int AngryAfter = 4;
        private static readonly string[] s_modelWords = { "building", "prefab", "model", "mesh", "low", "poly", "color", "variant", "place", "door" };

        private readonly List<NpcTalk> _talks = new List<NpcTalk>();
        private readonly List<SpeechBubble> _bubbles = new List<SpeechBubble>();
        private readonly HashSet<string> _facts = new HashSet<string>();
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();
        private readonly System.Random _speechRandom = new System.Random();
        private float _nextRemark;
        private string _lastRemark;
        private string _lastBump;
        private string _spokenTopic = "";
        private string[] _spokenFacts = new string[0];

        /// <summary>Raised for everything that someone says, for example to play a voice.</summary>
        public event System.Action<PedestrianBody, Resident, string> Said;

        /// <summary>Answers instead of the Speech Lines, for example an AI. Null = the Speech Lines.</summary>
        public INpcVoice Voice { get; set; }

        public SpeechLines Speech => _settings.Speech;
        public float PeopleSize => _settings.PeopleSize;

        /// <summary>The person that a player at this position most likely wants to talk to, or null.</summary>
        /// <param name="forward">Where the player looks.</param>
        /// <param name="distance">For people of normal size.</param>
        public PedestrianBody FindSomeoneToTalkTo(Vector3 position, Vector3 forward, float distance)
        {
            forward.y = 0f;
            forward.Normalize();
            float reach = distance * PeopleSize;
            PedestrianBody best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i] == null || !_simulation.CanTalkToPlayer(i))
                    continue;
                Vector3 toPerson = _simulation[i].Position - position;
                if (Mathf.Abs(toPerson.y) > 2f * PeopleSize)
                    continue;
                toPerson.y = 0f;
                float away = toPerson.magnitude;
                float ahead = away > 0.01f ? Vector3.Dot(toPerson / away, forward) : 1f;
                if (away > reach || ahead < LookBeforeTalk)
                    continue;
                // Someone in the middle of the view beats someone a little nearer at the side.
                float score = away * (2f - ahead);
                if (score >= bestScore)
                    continue;
                bestScore = score;
                best = _bodies[i];
            }
            return best;
        }

        /// <summary>The person stops, turns to the player and says hello. Returns null if that is not possible now.</summary>
        public NpcTalk TalkTo(PedestrianBody body, Transform player)
        {
            int index = body != null ? _bodies.IndexOf(body) : -1;
            if (index < 0 || player == null || !_simulation.CanTalkToPlayer(index))
                return null;
            int id = _simulation[index].Id;
            NpcTalk running = _talks.Find(talk => talk.Id == id);
            if (running != null && !running.IsOver)
                return running;
            _talks.Remove(running);

            var started = new NpcTalk(this, id, _simulation[index].Resident, player, Time.time) { PersonPosition = _simulation[index].Position };
            _talks.Add(started);
            _simulation.TalkWithPlayer(index, player.position, false);
            return started;
        }

        private void UpdateTalks()
        {
            for (int i = _talks.Count - 1; i >= 0; i--)
            {
                NpcTalk talk = _talks[i];
                talk.Update(Time.time);
                int index = _simulation.FindIndex(talk.Id);
                if (index < 0 || !_simulation.CanTalkToPlayer(index) || IsPlayerGone(talk, index))
                    talk.BreakOff();
                if (!talk.HasLeft)
                {
                    talk.PersonPosition = _simulation[index].Position;
                    _simulation.TalkWithPlayer(index, talk.PlayerPosition, talk.IsSpeaking && !talk.IsGreeting);
                    continue;
                }
                if (index >= 0)
                    _simulation.StopTalkWithPlayer(index);
                _talks.RemoveAt(i);
            }
        }

        // Someone on a crossing walks on first, so the player may fall behind a little.
        private bool IsPlayerGone(NpcTalk talk, int index)
        {
            Vector3 toPlayer = talk.PlayerPosition - _simulation[index].Position;
            toPlayer.y = 0f;
            return toPlayer.magnitude > WalkAwayDistance * PeopleSize * (_simulation.IsOnCrossing(index) ? 3f : 1f);
        }

        private NpcTalk FindTalk(int index)
        {
            if (!_simulation[index].IsWithPlayer)
                return null;
            foreach (NpcTalk talk in _talks)
            {
                if (talk.Id == _simulation[index].Id)
                    return talk;
            }
            return null;
        }

        internal string FindTopic(string said) => Speech != null ? Speech.FindTopic(said) : SpeechLines.Unknown;

        internal string FindLine(NpcTalk talk, string topic) => FindLine(_simulation.FindIndex(talk.Id), topic, talk.LastLine);

        private string FindLine(int index, string topic, string last, params string[] alsoTrue)
        {
            if (index < 0 || Speech == null)
                return null;
            _simulation.CollectFacts(index, _facts);
            _spokenFacts = alsoTrue;
            foreach (string fact in alsoTrue)
                _facts.Add(fact);
            string line = Speech.Pick(topic, _facts, _speechRandom, last);
            if (line == null)
                return null;
            _spokenTopic = topic;

            Resident person = _simulation[index].Resident;
            _values.Clear();
            _values["name"] = person?.Name ?? "";
            _values["job"] = Tidy(person?.JobName);
            _values["friend"] = _simulation.FindFriend(index)?.Name ?? "";
            _values["event"] = _simulation[index].CurrentEvent != null ? _simulation[index].CurrentEvent.name : "";
            _values["time"] = $"{(int)_simulation.Hour}:{(int)(_simulation.Hour % 1f * 60f):00}";
            return SpeechLines.Fill(line, person != null && person.IsWoman, _values);
        }

        // "Building_Coffee Shop_03 (1)" is called Coffee Shop.
        internal static string Tidy(string objectName)
        {
            var result = new StringBuilder();
            foreach (string word in (objectName ?? "").Split(' ', '_', '-', '(', ')', '.'))
            {
                if (word.Length < 2 || char.IsDigit(word[0]) || System.Array.IndexOf(s_modelWords, word.ToLowerInvariant()) >= 0)
                    continue;
                result.Append(result.Length > 0 ? " " : "").Append(word);
            }
            return result.Length > 0 ? result.ToString() : "shop";
        }

        internal NpcQuestion Describe(NpcTalk talk, string topic, string text, string usualAnswer)
        {
            int index = _simulation.FindIndex(talk.Id);
            return new NpcQuestion
            {
                Person = talk.Person, Topic = topic, Text = text, UsualAnswer = usualAnswer,
                History = new List<string>(talk.History),
                Situation = index >= 0 ? DescribeSituation(index) : ""
            };
        }

        private string DescribeSituation(int index)
        {
            Pedestrian person = _simulation[index];
            var text = new StringBuilder();
            if (person.Resident != null)
            {
                text.Append($"{person.Resident.Name} is a {(person.Resident.IsWoman ? "woman" : "man")}");
                string kind = person.Resident.Kind.Replace("Mind_", "");
                text.Append(kind.Length > 0 ? $" of the kind '{kind}'. " : ". ");
                if (person.Resident.HasJob)
                    text.Append($"Works at '{person.Resident.JobName}' from {person.Resident.WorkStart:0} to {person.Resident.WorkEnd:0} o'clock. ");
            }
            text.Append($"It is {(int)_simulation.Hour}:{(int)(_simulation.Hour % 1f * 60f):00}. Now: {person.Describe()}. ");
            Resident friend = _simulation.FindFriend(index);
            if (friend != null)
                text.Append($"Out with a friend, {friend.Name}. ");
            if (person.Brain != null)
            {
                for (int i = 0; i < person.Brain.Mind.Needs.Length; i++)
                    text.Append($"{person.Brain.Mind.Needs[i].Name}: {person.Brain.GetNeed(i):P0}. ");
            }
            _simulation.CollectFacts(index, _facts);
            text.Append($"Also true: {string.Join(", ", _facts)}.");
            return text.ToString();
        }

        /// <summary>Makes someone say something. Returns how long it takes, in seconds.</summary>
        public float Speak(PedestrianBody body, string text)
        {
            int index = body != null ? _bodies.IndexOf(body) : -1;
            return index >= 0 ? Speak(_simulation[index].Id, text) : 0f;
        }

        internal float Speak(int id, string text)
        {
            int index = _simulation.FindIndex(id);
            if (index < 0 || string.IsNullOrEmpty(text))
                return 0f;
            float seconds = Mathf.Clamp(1.4f + text.Length * 0.06f, 2f, 8f);
            ShowBubble(_bodies[index], text, seconds + 0.6f);
            _simulation.CollectFacts(index, _facts);
            foreach (string fact in _spokenFacts)
                _facts.Add(fact);
            _audio.Say(_bodies[index], _simulation[index].Resident, _spokenTopic, _facts, seconds, Time.time);
            _spokenTopic = "";
            Said?.Invoke(_bodies[index], _simulation[index].Resident, text);
            return seconds;
        }

        internal void ShowThinking(NpcTalk talk, float seconds)
        {
            int index = _simulation.FindIndex(talk.Id);
            if (index >= 0)
                ShowBubble(_bodies[index], "...", seconds);
        }

        private void ShowBubble(PedestrianBody body, string text, float seconds)
        {
            if (body == null || !_settings.ShowsSpeech)
                return;
            SpeechBubble bubble = _bubbles.Find(used => used.Body == body) ?? _bubbles.Find(other => other.IsFree);
            if (bubble == null)
            {
                if (_bubbles.Count >= MaxBubbles)
                    bubble = _bubbles.Find(other => FindTalkOf(other.Body) == null);
                else
                    _bubbles.Add(bubble = new SpeechBubble(transform));
            }
            bubble?.Show(body, text, seconds, Time.time);
        }

        private NpcTalk FindTalkOf(PedestrianBody body)
        {
            int index = _bodies.IndexOf(body);
            return index >= 0 ? FindTalk(index) : null;
        }

        /// <summary>Raised when the player has run into someone. The number tells how often in the last while.</summary>
        public event System.Action<PedestrianBody, Resident, int> Bumped;

        // "Watch where you are going!"
        private void Complain()
        {
            foreach (Contact contact in _simulation.Contacts)
            {
                int index = _simulation.FindIndex(contact.Person);
                if (index < 0 || _bodies[index] == null)
                    continue;
                bool isBetweenPeople = contact.Kind == ContactKind.EachOther;
                if (contact.Kind == ContactKind.PlayerDidIt)
                    Bumped?.Invoke(_bodies[index], _simulation[index].Resident, contact.Count);
                float reach = HearDistance * PeopleSize;
                bool isHeard = (_simulation[index].Position - ViewerPosition).sqrMagnitude < reach * reach;
                if (!isHeard || (isBetweenPeople && Random.value > PoliteShare) || (contact.Kind == ContactKind.Nearly && Random.value > NearlyShare))
                    continue;
                string mood = contact.Count >= AngryAfter ? "angry" : contact.Count > 1 ? "again" : "first";
                string line = FindLine(index, SpeechLines.Bump, _lastBump, SpeechLines.Simplify(contact.Kind.ToString()), mood);
                if (line == null)
                    continue;
                _lastBump = line;
                Speak(contact.Person, line);
            }
            _simulation.Contacts.Clear();
        }

        // The crowd is never silent: now and then someone near the player says something.
        private void MakeRemarks()
        {
            if (Speech == null || Speech.RemarksPerMinute <= 0f || Time.time < _nextRemark)
                return;
            _nextRemark = Time.time + 60f / Speech.RemarksPerMinute * Random.Range(0.6f, 1.4f);
            int index = PickSomeoneNear();
            string line = FindLine(index, SpeechLines.Remark, _lastRemark);
            if (line == null)
                return;
            _lastRemark = line;
            Speak(_simulation[index].Id, line);
        }

        private int PickSomeoneNear()
        {
            int choice = -1;
            int found = 0;
            float reach = HearDistance * PeopleSize;
            for (int i = 0; i < _bodies.Count; i++)
            {
                ref readonly Pedestrian person = ref _simulation[i];
                if (_bodies[i] == null || person.IsInside || person.IsWithPlayer || person.WaitsFor != 0
                    || (person.Position - ViewerPosition).sqrMagnitude > reach * reach || !_bodies[i].IsVisible())
                    continue;
                found++;
                if (Random.Range(0, found) == 0)
                    choice = i;
            }
            return choice;
        }

        // Not everybody screams, and never someone far away.
        private void CryOut(int index)
        {
            if (Speech == null || Random.value >= Speech.ReactionChance)
                return;
            float reach = HearDistance * 2f * PeopleSize;
            if ((_simulation[index].Position - ViewerPosition).sqrMagnitude < reach * reach)
                Speak(_simulation[index].Id, FindLine(index, SpeechLines.Reaction, null));
        }

        private void LateUpdate()
        {
            foreach (SpeechBubble bubble in _bubbles)
                bubble.Update(_activeViewer, Time.time);
        }

        private void HideBubble(PedestrianBody body)
        {
            foreach (SpeechBubble bubble in _bubbles)
            {
                if (bubble.Body == body)
                    bubble.Hide();
            }
        }
    }
}
