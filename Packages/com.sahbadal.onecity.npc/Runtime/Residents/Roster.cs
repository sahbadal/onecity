using System;
using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Everyone who lives in the city. Creates workers for every place that needs them, and people without a job.</summary>
    internal sealed class Roster
    {
        private const int HomeChoices = 5;
        private const int PickAttempts = 24;
        private const float DefaultWorkStart = 8f;
        private const float DefaultWorkEnd = 20f;

        private readonly List<Resident> _everyone = new List<Resident>();
        private readonly List<int> _route = new List<int>();
        private readonly PathGraph _graph;
        private readonly PedestrianSettings _settings;
        private readonly IReadOnlyList<MindModel> _minds;
        private readonly int _characterCount;
        private readonly IReadOnlyList<GameObject> _characters;
        private readonly System.Random _random;

        public Roster(PathGraph graph, IReadOnlyList<Place> places, IReadOnlyList<int> placeNodes, PedestrianSettings settings,
            IReadOnlyList<MindModel> minds, int characterCount, System.Random random, IReadOnlyList<GameObject> characters = null)
        {
            _graph = graph;
            _settings = settings;
            _minds = minds;
            _characterCount = characterCount;
            _characters = characters;
            _random = random;

            for (int i = 0; i < places.Count; i++)
            {
                for (int worker = 0; worker < places[i].Type.Workers; worker++)
                    _everyone.Add(CreateWorker(places[i], i, placeNodes[i]));
            }
            WorkerCount = _everyone.Count;

            for (int i = 0; i < settings.MaxPedestrians; i++)
                _everyone.Add(Create(PickHome(null)));
        }

        /// <summary>The workers come first in the list.</summary>
        public int WorkerCount { get; }
        public Resident this[int index] => _everyone[index];

        /// <summary>Someone at home who is awake and has no work now. If everybody sleeps, wakes someone up.</summary>
        public Resident PickFree(float hour, Predicate<Resident> isBusy)
        {
            Resident sleeper = null;
            for (int attempt = 0; attempt < PickAttempts; attempt++)
            {
                Resident resident = _everyone[_random.Next(_everyone.Count)];
                if (resident.IsOutside || isBusy(resident))
                    continue;
                if (resident.IsAwake(hour))
                    return resident;
                sleeper = resident;
            }
            return sleeper;
        }

        private Resident CreateWorker(Place place, int index, int node)
        {
            PlaceType type = place.Type;
            bool isAlwaysOpen = Mathf.Approximately(type.OpenHour, type.CloseHour);
            float start = isAlwaysOpen ? DefaultWorkStart : type.OpenHour;
            float end = isAlwaysOpen ? DefaultWorkEnd : type.CloseHour;

            Resident resident = Create(PickHome(node), true);
            resident.Job = index;
            resident.JobName = place.name;
            // Arrives a little early and locks up a little late.
            resident.WorkStart = DayTime.Wrap(start - Between(0.05f, 0.4f));
            resident.WorkEnd = DayTime.Wrap(end + Between(0.05f, 0.3f));
            resident.WakeHour = DayTime.Wrap(resident.WorkStart - 2f);
            if (resident.Home >= 0)
                resident.Commute = MeasureRoute(resident.Home, node);
            return resident;
        }

        private float MeasureRoute(int from, int to)
        {
            _graph.TryFindRoute(from, to, _route);
            float length = 0f;
            for (int i = 1; i < _route.Count; i++)
                length += Vector3.Distance(_graph.GetPosition(_route[i - 1]), _graph.GetPosition(_route[i]));
            return length;
        }

        private Resident Create(int home, bool isWorker = false)
        {
            float variation = _settings.HourVariation;
            MindModel mind = PickMind(isWorker);
            NpcMind kind = mind?.Source;
            return new Resident
            {
                Name = PickName(),
                Look = _random.Next(1, 1000000),
                Character = PickCharacter(kind),
                Home = home,
                WakeHour = DayTime.Wrap(_settings.WakeHour + (kind != null ? kind.WakeShift : 0f) + Between(-variation, variation)),
                BedHour = DayTime.Wrap(_settings.BedHour + (kind != null ? kind.BedShift : 0f) + Between(-variation, variation)),
                Pace = Between(0f, 1f),
                Lane = Between(0.15f, 0.95f),
                PaceFactor = kind != null ? kind.Pace : 1f,
                Sociability = kind != null ? kind.Sociability : 1f,
                GroupChance = kind != null ? kind.GroupChance : 0.25f,
                Brain = mind != null ? new Brain(mind, _random) : null
            };
        }

        private MindModel PickMind(bool isWorker)
        {
            float total = 0f;
            foreach (MindModel mind in _minds)
                total += isWorker && !mind.Source.CanWork ? 0f : mind.Source.Share;
            if (total <= 0f)
                return _minds.Count > 0 ? _minds[_random.Next(_minds.Count)] : null;

            float choice = Between(0f, total);
            MindModel last = null;
            foreach (MindModel mind in _minds)
            {
                if (mind.Source.Share <= 0f || (isWorker && !mind.Source.CanWork))
                    continue;
                last = mind;
                choice -= mind.Source.Share;
                if (choice < 0f)
                    break;
            }
            return last;
        }

        private int PickCharacter(NpcMind kind)
        {
            if (kind != null && kind.Characters.Count > 0 && _characters != null)
            {
                GameObject wanted = kind.Characters[_random.Next(kind.Characters.Count)];
                for (int i = 0; i < _characters.Count; i++)
                {
                    if (_characters[i] == wanted && wanted != null)
                        return i;
                }
            }
            return _random.Next(_characterCount);
        }

        private string PickName() =>
            _settings.Names.Count > 0 ? _settings.Names[_random.Next(_settings.Names.Count)] : $"Person {_everyone.Count + 1}";

        // Workers live fairly near their work: the closest of a few random homes.
        private int PickHome(int? workNode)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < HomeChoices && _graph.EntranceCount > 0; i++)
            {
                int home = _graph.GetEntrance(_random.Next(_graph.EntranceCount));
                if (workNode == null)
                    return home;
                float distance = Vector3.Distance(_graph.GetPosition(home), _graph.GetPosition(workNode.Value));
                if (distance >= bestDistance || !_graph.AreConnected(home, workNode.Value))
                    continue;
                bestDistance = distance;
                best = home;
            }
            return best;
        }

        private float Between(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());
    }
}
