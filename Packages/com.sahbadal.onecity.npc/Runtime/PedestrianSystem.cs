using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    [AddComponentMenu("OneCity/Pedestrian System")]
    [DisallowMultipleComponent]
    public sealed partial class PedestrianSystem : MonoBehaviour
    {
        private const float CloseToViewer = 6f;
        private const int SpawnAttempts = 8;
        private const float MaxPlaceDistance = 8f;
        private const float DetailInterval = 0.2f;
        private const float MinArrivalDistance = 15f;
        private const float JumpDistance = 30f;
        private const int NewBodiesPerFrame = 2;

        [SerializeField] private PathNetwork _network;
        [SerializeField] private PedestrianSettings _settings;

        [Tooltip("1 = normal. Higher makes everybody walk faster and talk less, for example in the rain.")]
        [SerializeField, Range(0.5f, 2f)] private float _hurry = 1f;

        [Tooltip("Which drawing limits of the settings to use. Automatic follows the build target.")]
        [SerializeField] private CrowdPlatform _platform = CrowdPlatform.Automatic;

        [Tooltip("The player's eyes. People are drawn near them and arrive out of their sight. Empty = the main camera.")]
        [SerializeField] private Camera _viewer;

        // One entry per person. The body is null while the person is not drawn.
        private readonly List<PedestrianBody> _bodies = new List<PedestrianBody>();
        private readonly List<Detail> _details = new List<Detail>();
        private readonly DetailPicker _picker = new DetailPicker();
        private readonly FrameGuard _guard = new FrameGuard();
        private readonly Dictionary<CityEvent, RunningEvent> _sceneEvents = new Dictionary<CityEvent, RunningEvent>();
        private readonly List<RunningEvent> _ownEvents = new List<RunningEvent>();
        private CrowdVoices _voices;
        private CrowdAudio _audio;
        private readonly Plane[] _viewPlanes = new Plane[6];

        private readonly List<Place> _places = new List<Place>();
        private CrowdZone[] _zones;
        private int[] _placeNodes;
        private CityWorld _world;
        private PathGraph _graph;
        private PedestrianSimulation _simulation;
        private PedestrianBodyPool _pool;
        private Roster _roster;
        private System.Predicate<Resident> _shouldWork;
        private Camera _activeViewer;
        private float _changeBudget;
        private float _nextDetailUpdate;
        private bool _fillNow;
        private CrowdAround _around;
        private System.Func<Vector3, bool> _isHidden;
        private Vector3 _lastViewer;
        private bool _hasStarted;
        private int _wantedNear;
        private int _near;

        /// <summary>Raised when someone greets the player. A dialogue system can start from here.</summary>
        public event System.Action<PedestrianBody, Resident> PlayerGreeted;

        /// <summary>Everybody who is out or at work, drawn or not.</summary>
        public int Count => _simulation?.Count ?? 0;

        /// <summary>People who have a body now.</summary>
        public int DrawnCount { get; private set; }

        public int FullDetailCount { get; private set; }

        public CrowdPlatform Platform
        {
            get => _platform;
            set
            {
                _platform = value;
                _nextDetailUpdate = 0f;
            }
        }

        /// <summary>Below 1 while less of the crowd is drawn to keep the frame rate.</summary>
        public float DrawnShare => _guard.Share;

        /// <summary>The drawing limits in use.</summary>
        public CrowdDrawing Drawing => _settings.GetDrawing(_platform);

        public float Hurry
        {
            get => _hurry;
            set => _hurry = Mathf.Clamp(value, 0.5f, 2f);
        }

        /// <summary>People who are at work now.</summary>
        public int WorkingCount
        {
            get
            {
                int working = 0;
                for (int i = 0; i < Count; i++)
                {
                    if (_simulation[i].Activity == PedestrianActivity.Working)
                        working++;
                }
                return working;
            }
        }

        private void Start()
        {
            _world = CityWorld.Active;
            string problem = FindProblem();
            if (problem != null)
            {
                Debug.LogError($"[OneCity] '{name}' cannot start: {problem}", this);
                enabled = false;
                return;
            }

            int seed = System.Environment.TickCount;
            float size = _settings.PeopleSize;
            _simulation = new PedestrianSimulation(_graph, _settings.WalkingSide, _settings.MinSpeed * size, _settings.MaxSpeed * size,
                _settings.BodyRadius * size, seed) { BodySize = size };
            _simulation.SetFixedObstacles(_network);
            _simulation.SetPlaces(_places, _placeNodes);
            _simulation.VisitChance = _settings.VisitChance;
            _simulation.MinTalkSeconds = _settings.MinTalkSeconds;
            _simulation.MaxTalkSeconds = _settings.MaxTalkSeconds;
            _simulation.MaxTalkGroup = _settings.MaxTalkGroup;
            _simulation.RunSpeed = _settings.RunSpeed * size;
            _simulation.BraveShare = _settings.BraveShare;
            UpdateTime();
            RefreshZones();

            _pool = new PedestrianBodyPool(_settings, transform);
            _roster = new Roster(_graph, _places, _placeNodes, _settings, BuildMinds(), _pool.CommonCount, new System.Random(seed),
                _pool.Characters);
            for (int i = 0; i < _roster.WorkerCount; i++)
                _simulation.AddStaff(_roster[i]);
            _shouldWork = _simulation.ShouldWork;
            _around = new CrowdAround(_graph, new System.Random(seed + 1));
            _isHidden = IsHidden;

            _world.Clock.TimeJumped += OnTimeJumped;
            _world.Clock.HourChanged += OnHourChanged;
            CrowdAlarm.WasSetOff += OnAlarm;
            CityEvent.WasStarted += OnEventStarted;
            CityEvent.WasStopped += OnEventStopped;
            _voices = new CrowdVoices(transform);
            _audio = new CrowdAudio(_settings.Sounds, transform, size);
            foreach (CityEvent running in CityEvent.Running)
                OnEventStarted(running);
            _fillNow = true;
        }

        private void OnDestroy()
        {
            if (_simulation == null)
                return;
            _world.Clock.TimeJumped -= OnTimeJumped;
            _world.Clock.HourChanged -= OnHourChanged;
            CrowdAlarm.WasSetOff -= OnAlarm;
            CityEvent.WasStarted -= OnEventStarted;
            CityEvent.WasStopped -= OnEventStopped;
        }

        private void Update()
        {
            UpdateViewer();
            UpdateTime();
            MatchPopulation();

            _simulation.ClearObstacles();
            IReadOnlyList<CrowdObstacle> obstacles = CrowdObstacle.Active;
            for (int i = 0; i < obstacles.Count; i++)
            {
                obstacles[i].Measure(Time.deltaTime);
                _simulation.AddObstacle(obstacles[i].transform.position, obstacles[i].Radius, obstacles[i].Velocity, obstacles[i].AttractsAttention);
            }

            _simulation.Hurry = _hurry;
            _simulation.Talkativeness = _settings.Talkativeness / (_hurry * _hurry);
            UpdateTalks();
            _simulation.Step(Time.deltaTime);
            UpdateDetail();
            Complain();
            MakeRemarks();

            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i] == null)
                    continue;
                string animation = _simulation.GetAnimation(i, out bool isSitting);
                if (_bodies[i].HasNewReaction(_simulation[i], false))
                {
                    _voices.Play(_simulation[i].LastResponse, _simulation[i].Position, ViewerPosition);
                    CryOut(i);
                }
                bool isGreeting = UpdateAttention(i, obstacles);
                if (_settings.SolidPeople)
                    _bodies[i].SetSolid(FindNearest(_simulation[i].Position, obstacles, PeopleSize * 0.7f) != null);
                GameObject prop = _simulation.GetProp(i, out bool usesProp);
                _bodies[i].Show(_simulation[i], animation, isSitting, isGreeting, prop, usesProp);
                if (!_simulation[i].IsInside)
                    _audio.Walk(_simulation[i].Position, _simulation[i].Speed, ref _bodies[i].Walked, ViewerPosition, Time.deltaTime);
            }
            for (int i = 0; i < obstacles.Count; i++)
            {
                if (obstacles[i].AttractsAttention)
                    _audio.WalkPlayer(obstacles[i], ViewerPosition, Time.deltaTime);
            }
            _audio.Update(_simulation, ViewerPosition, _simulation.Hour, Time.time, Time.deltaTime);
        }

        private string FindProblem()
        {
            if (_world == null)
                return "there is no City World. Add one from GameObject > OneCity > City World.";
            if (_network == null)
                return "no Path Network is assigned. Add one from GameObject > OneCity > Path Network.";
            if (_settings == null)
                return "no Pedestrian Settings are assigned. Create them from Assets > Create > OneCity.";

            if (_network.LinkCount == 0)
                return $"'{_network.name}' has no paths. Add an Auto Footpath to it and press Generate, or draw paths in the Scene view.";

            _graph = BuildGraphWithPlaces();
            return null;
        }

        /// <summary>Call this after adding, moving or changing Crowd Zones while the game runs.</summary>
        public void RefreshZones()
        {
            _zones = FindObjectsByType<CrowdZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            ApplyZones();
        }

        /// <summary>The person shown by this body. Returns false if it is not in use.</summary>
        public bool TryGetPerson(PedestrianBody body, out Pedestrian person)
        {
            int index = _bodies.IndexOf(body);
            person = index >= 0 ? _simulation[index] : default;
            return index >= 0;
        }

        /// <summary>Goes through everybody, from 0 to Count. The body is null while the person is not drawn.</summary>
        public Pedestrian GetPerson(int index, out PedestrianBody body)
        {
            body = _bodies[index];
            return _simulation[index];
        }

        /// <summary>Someone who is drawn now, or null.</summary>
        public PedestrianBody GetRandomBody()
        {
            int start = Random.Range(0, Mathf.Max(1, Count));
            for (int i = 0; i < Count; i++)
            {
                PedestrianBody body = _bodies[(start + i) % Count];
                if (body != null)
                    return body;
            }
            return null;
        }

        private void UpdateDetail()
        {
            _guard.Update(Time.unscaledDeltaTime, Drawing.KeepFrameRate);
            if (Time.time < _nextDetailUpdate)
                return;
            _nextDetailUpdate = Time.time + DetailInterval;
            _pool.PrepareOne(Drawing.MaxVisible);

            CrowdDrawing drawing = Drawing;
            _picker.Pick(_simulation, ViewerPosition, drawing, _guard.Share, _details);

            DrawnCount = 0;
            FullDetailCount = 0;
            // Making a new body takes long. A few per frame are not noticed, twenty at once are.
            int newBodies = _hasStarted ? NewBodiesPerFrame : int.MaxValue;
            _hasStarted = true;
            // Bodies are given back first, so that others can take them.
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_details[i] == Detail.Hidden)
                    ReleaseBody(i);
            }
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_details[i] == Detail.Hidden)
                    continue;
                if (_bodies[i] == null)
                {
                    if (!_pool.HasFree(_simulation[i].Resident.Character) && newBodies-- <= 0)
                    {
                        // The rest in the next frame.
                        _details[i] = Detail.Hidden;
                        _nextDetailUpdate = 0f;
                        continue;
                    }
                    _bodies[i] = _pool.Get(_simulation[i].Resident.Character);
                    _bodies[i].BecomePerson(_simulation[i].Resident, _settings);
                    _bodies[i].HasNewReaction(_simulation[i], true);
                }
                _bodies[i].SetDetail(_details[i], GetAnimationRate(drawing, _simulation[i].Position));
                DrawnCount++;
                if (_details[i] == Detail.Full)
                    FullDetailCount++;
            }
        }

        // Legs that move only now and then are not seen far away, but look jerky close by.
        private float GetAnimationRate(CrowdDrawing drawing, Vector3 position)
        {
            const float best = 3f;
            float distance = Mathf.Max(1f, Vector3.Distance(position, ViewerPosition));
            return drawing.FarAnimationRate * Mathf.Clamp(drawing.FullDetailDistance * 2f / distance, 1f, best);
        }

        private Vector3 ViewerPosition => _activeViewer != null ? _activeViewer.transform.position : transform.position;

        private void ReleaseBody(int index)
        {
            if (_bodies[index] == null)
                return;
            HideBubble(_bodies[index]);
            _bodies[index].SetSolid(false);
            _pool.Release(_bodies[index]);
            _bodies[index] = null;
        }

        private void UpdateTime()
        {
            CityClock clock = _world.Clock;
            _simulation.Hour = clock.Hour;
            _simulation.CityHours = clock.Day * 24d + clock.Hour;
            _simulation.CityHoursPerSecond = 24f / (clock.RealMinutesPerDay * 60f) * clock.Speed;
        }

        private List<MindModel> BuildMinds()
        {
            var models = new Dictionary<NpcMind, MindModel>();
            var result = new List<MindModel>();
            foreach (NpcMind mind in _settings.Minds)
            {
                if (mind == null)
                    continue;
                if (!models.TryGetValue(mind, out MindModel model))
                {
                    model = new MindModel(mind);
                    models.Add(mind, model);
                    foreach (string problem in model.Problems)
                        Debug.LogWarning($"[OneCity] Mind '{mind.name}': {problem}", mind);
                }
                result.Add(model);
            }
            return result;
        }

        private PathGraph BuildGraphWithPlaces()
        {
            var fronts = new List<Vector3>();
            foreach (Place place in FindObjectsByType<Place>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!place.enabled)
                    continue;
                if (place.Type == null)
                {
                    Debug.LogWarning($"[OneCity] '{place.name}' has no Place Type, so nobody will use it. Assign one in its Inspector.", place);
                    continue;
                }
                _places.Add(place);
                fronts.Add(place.transform.position);
            }

            PathGraph graph = _network.BuildGraph(fronts, MaxPlaceDistance, out _placeNodes);
            var nodes = new List<int>(_placeNodes);
            for (int i = _places.Count - 1; i >= 0; i--)
            {
                if (nodes[i] >= 0)
                    continue;
                Debug.LogWarning($"[OneCity] '{_places[i].name}' is more than {MaxPlaceDistance} m from a footpath, so nobody will use it.", _places[i]);
                _places.RemoveAt(i);
                nodes.RemoveAt(i);
            }
            _placeNodes = nodes.ToArray();
            return graph;
        }

        private void ApplyZones()
        {
            float hour = _world.Clock.Hour;
            for (int node = 0; node < _graph.NodeCount; node++)
            {
                float crowd = 1f;
                foreach (CrowdZone zone in _zones)
                {
                    if (zone != null && zone.IsActive(hour) && zone.Contains(_graph.GetPosition(node)))
                        crowd *= zone.Crowd;
                }
                _simulation.SetCrowd(node, crowd * _simulation.GetEventCrowd(_graph.GetPosition(node)));
            }
        }

        /// <summary>Scares people within the radius, and those who come near while it lasts.</summary>
        public void Alarm(Vector3 position, float radius, float seconds) => _simulation?.AddDanger(position, radius, seconds);

        /// <summary>Makes something happen without a City Event in the scene, for example from a weather system.</summary>
        /// <param name="seconds">0 = until StopEvent. Less than 0 = the time set in the event.</param>
        public void StartEvent(CrowdEvent source, Vector3 position, float seconds = -1f)
        {
            if (_simulation == null || source == null)
                return;
            _ownEvents.RemoveAll(running => running.IsOver);
            RunningEvent started = _simulation.StartEvent(source, position, seconds < 0f ? source.Seconds : seconds);
            if (started == null)
                return;
            _audio.StartEvent(started);
            _ownEvents.Add(started);
            ApplyZones();
        }

        /// <summary>Stops what StartEvent began with this event.</summary>
        public void StopEvent(CrowdEvent source)
        {
            foreach (RunningEvent running in _ownEvents)
            {
                if (running.Source == source)
                    _simulation.StopEvent(running);
            }
            _ownEvents.RemoveAll(running => running.IsOver);
            ApplyZones();
        }

        // The City Event keeps the time itself, so that its effect and the crowd stop together.
        private void OnEventStarted(CityEvent started)
        {
            RunningEvent running = _simulation.StartEvent(started.Event, started.transform.position, 0f);
            if (running != null)
            {
                _sceneEvents[started] = running;
                _audio.StartEvent(running);
            }
            ApplyZones();
        }

        private void OnEventStopped(CityEvent stopped)
        {
            if (_sceneEvents.TryGetValue(stopped, out RunningEvent running))
                _simulation.StopEvent(running);
            _sceneEvents.Remove(stopped);
            ApplyZones();
        }

        private void OnAlarm(CrowdAlarm alarm) => Alarm(alarm.transform.position, alarm.Radius, alarm.Seconds);

        // Turns the head where it should look. Returns true while the person greets the player.
        private bool UpdateAttention(int index, IReadOnlyList<CrowdObstacle> obstacles)
        {
            PedestrianBody body = _bodies[index];
            ref readonly Pedestrian person = ref _simulation[index];
            if (_simulation.TryGetLookTarget(index, out Vector3 target))
            {
                body.LookAt(true, target + Vector3.up * (1.5f * PeopleSize));
                NpcTalk talk = FindTalk(index);
                return talk != null && talk.IsGreeting && person.Speed < 0.1f;
            }

            CrowdObstacle nearest = FindNearest(person.Position, obstacles, PeopleSize);
            if (nearest == null || person.IsInside)
            {
                body.LookAt(false, default);
                return false;
            }

            float time = Time.time;
            Vector3 player = nearest.transform.position;
            if (body.Attention.Update(person, player, time, Time.deltaTime, PeopleSize))
            {
                PlayerGreeted?.Invoke(body, person.Resident);
                Speak(person.Id, FindLine(index, SpeechLines.Greeting, null));
            }
            body.LookAt(body.Attention.IsLooking(time), player);
            return body.Attention.IsGreeting(time);
        }

        private static CrowdObstacle FindNearest(Vector3 position, IReadOnlyList<CrowdObstacle> obstacles, float size)
        {
            const float noticeDistance = 6f;
            CrowdObstacle nearest = null;
            float best = noticeDistance * noticeDistance * size * size;
            for (int i = 0; i < obstacles.Count; i++)
            {
                float distance = (obstacles[i].transform.position - position).sqrMagnitude;
                if (!obstacles[i].AttractsAttention || distance >= best)
                    continue;
                best = distance;
                nearest = obstacles[i];
            }
            return nearest;
        }

        private void OnHourChanged(int hour) => ApplyZones();

        private void OnTimeJumped()
        {
            _nextDetailUpdate = 0f;
            _fillNow = true;
            UpdateTime();
            _simulation.SkipTime(_simulation.CityHours);
            ApplyZones();
        }

        private void MatchPopulation()
        {
            int target = Mathf.Min(Mathf.RoundToInt(_world.TargetPopulation * _simulation.EventCrowd) + _simulation.ExtraPeople, _settings.MaxPedestrians);
            RemoveThoseWhoLeft();
            LookAround(target - _simulation.ExtraPeople);

            if (_fillNow)
            {
                _fillNow = false;
                RefillCity(target);
                return;
            }

            SendWorkersOut();

            _changeBudget = Mathf.Min(_changeBudget + _settings.ChangesPerSecond * Time.deltaTime, _settings.ChangesPerSecond);
            for (int free = CountFree(); _changeBudget >= 1f && (free < target || free > target + 2); _changeBudget -= 1f)
            {
                if (free > target)
                {
                    SendSomeoneHome();
                    free--;
                }
                else
                {
                    Resident resident = Count < _settings.MaxPedestrians + _roster.WorkerCount ? _roster.PickFree(_world.Clock.Hour, _shouldWork) : null;
                    if (resident == null || !AddFromHome(resident))
                        break;
                    free += 1;
                    if (free < target)
                        free += AddFriends(Count - 1);
                }
            }
            FollowPlayer();
        }

        private void LookAround(int population)
        {
            Vector3 viewer = ViewerPosition;
            _around.SetCentre(viewer, _settings.NearDistance);
            _wantedNear = _around.GetWanted(population, _settings.NearPlayer, _settings.NearSpacing);
            _near = _around.CountNear(_simulation);
            bool hasJumped = Vector3.Distance(viewer, _lastViewer) > JumpDistance;
            _lastViewer = viewer;
            // After a teleport the new place must not be empty at first.
            if (hasJumped && !_fillNow)
                FillAroundPlayer();
        }

        private void FillAroundPlayer()
        {
            for (int tries = _wantedNear * 2; _near < _wantedNear && tries > 0; tries--)
            {
                if (_simulation.Count > _wantedNear)
                {
                    int spare = _around.FindSpare(_simulation, false, _isHidden);
                    if (spare >= 0)
                        Remove(spare);
                }
                if (AddNearPlayer(null))
                    _near += 1 + AddFriends(Count - 1);
            }
        }

        // One comes here for one who goes somewhere else, so the city as a whole stays as full as it was.
        private void FollowPlayer()
        {
            bool tooMany = _around.IsTooMany(_near, _wantedNear);
            for (; _changeBudget >= 1f && (tooMany || _near < _wantedNear); _changeBudget -= 1f)
            {
                int spare = _around.FindSpare(_simulation, tooMany, _isHidden);
                if (spare < 0)
                    return;
                Remove(spare);
                if (tooMany)
                {
                    _changeBudget -= 1f;
                    return;
                }
                if (!AddNearPlayer(_isHidden))
                    return;
                _near++;
            }
        }

        private bool AddNearPlayer(System.Func<Vector3, bool> isHidden)
        {
            Resident resident = Count < _settings.MaxPedestrians + _roster.WorkerCount ? _roster.PickFree(_world.Clock.Hour, _shouldWork) : null;
            if (resident == null || !_around.TryFindSpot(isHidden, out CrowdAround.Spot spot) || !_simulation.TryAddAt(spot, resident))
                return false;
            AddEntry();
            return true;
        }

        private void RemoveThoseWhoLeft()
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                ref readonly Pedestrian person = ref _simulation[i];
                if (person.HasLeft || (person.IsLeaving && !person.IsWithPlayer && person.WaitsFor == 0 && IsHidden(person.Position)))
                    Remove(i);
            }
        }

        // At the start and after a time jump everyone is put straight where they would be at this hour.
        private void RefillCity(int target)
        {
            while (Count > 0)
                Remove(Count - 1);

            for (int i = 0; i < _roster.WorkerCount; i++)
            {
                if (_simulation.ShouldWork(_roster[i]) && _simulation.TryAddAtWork(_roster[i]))
                    AddEntry();
            }

            _near = 0;
            FillAroundPlayer();
            int free = CountFree();
            for (int tries = target * 4; free < target && tries > 0; tries--)
            {
                Resident resident = _roster.PickFree(_world.Clock.Hour, _shouldWork);
                if (resident == null || !_simulation.TryAddAlongPath(_simulation.PickNode(), resident))
                    continue;
                AddEntry();
                free += 1 + AddFriends(Count - 1);
            }
        }

        // Returns how many came along.
        private int AddFriends(int leader)
        {
            Resident resident = _simulation[leader].Resident;
            if (_simulation[leader].IsOnDuty || Random.value >= resident.GroupChance)
                return 0;
            int added = 0;
            for (int wanted = Random.value < 0.3f ? 2 : 1; added < wanted; added++)
            {
                Resident friend = Count < _settings.MaxPedestrians + _roster.WorkerCount ? _roster.PickFree(_world.Clock.Hour, _shouldWork) : null;
                if (friend == null || !_simulation.TryAddFriend(leader, friend))
                    break;
                AddEntry();
            }
            return added;
        }

        private void SendWorkersOut()
        {
            for (int i = 0; i < _roster.WorkerCount; i++)
            {
                if (!_roster[i].IsOutside && _simulation.ShouldWork(_roster[i]))
                    AddFromHome(_roster[i]);
            }
        }

        // The Population Profile counts people in the street, not those at work or out of sight in a shop.
        private int CountFree()
        {
            int free = 0;
            for (int i = 0; i < Count; i++)
            {
                ref readonly Pedestrian person = ref _simulation[i];
                bool isInShop = person.IsInside && person.Activity == PedestrianActivity.Inside;
                if (!person.IsOnDuty && !person.IsLeaving && !isInShop)
                    free++;
            }
            return free;
        }

        private void SendSomeoneHome()
        {
            int choice = -1;
            for (int attempt = 0; attempt < SpawnAttempts; attempt++)
            {
                int index = Random.Range(0, Count);
                ref readonly Pedestrian person = ref _simulation[index];
                if (person.IsOnDuty || person.IsLeaving || person.IsIndoors)
                    continue;
                choice = index;
                // Those who should be asleep go first.
                if (!person.Resident.IsAwake(_world.Clock.Hour))
                    break;
            }
            if (choice >= 0)
                _simulation.Leave(choice);
        }

        private bool AddFromHome(Resident resident)
        {
            // Where the player is it must not be empty, so people come from the next corner instead of from home.
            if (_near < _wantedNear && !_simulation.ShouldWork(resident) && _simulation.FindEventWithoutGuests() == null
                && _around.TryFindSpot(_isHidden, out CrowdAround.Spot spot) && _simulation.TryAddAt(spot, resident))
            {
                AddEntry();
                _near++;
                return true;
            }

            RunningEvent visited = _simulation.ShouldWork(resident) ? null : _simulation.FindEventWithoutGuests();
            int node = visited != null ? FindArrival(visited.Position) : resident.Home;
            for (int attempt = 0; node < 0 && attempt < SpawnAttempts; attempt++)
            {
                int candidate = _simulation.PickNode();
                if (IsHidden(_graph.GetPosition(candidate)))
                    node = candidate;
            }

            if (node < 0 || !_simulation.TryAddAtNode(node, resident))
                return false;
            AddEntry();
            if (visited != null)
                _simulation.Invite(Count - 1, visited);
            return true;
        }

        // Guests come from somewhere out of sight, but not from the other end of the city.
        private int FindArrival(Vector3 target)
        {
            int best = -1;
            float nearest = float.MaxValue;
            for (int attempt = 0; attempt < SpawnAttempts * 3; attempt++)
            {
                int node = _graph.EntranceCount > 0 && attempt % 2 == 0 ? _graph.GetEntrance(Random.Range(0, _graph.EntranceCount)) : Random.Range(0, _graph.NodeCount);
                float distance = Vector3.Distance(_graph.GetPosition(node), target);
                if (distance >= nearest || distance < MinArrivalDistance || !IsHidden(_graph.GetPosition(node)))
                    continue;
                nearest = distance;
                best = node;
            }
            return best;
        }

        // The body follows as soon as the person is near enough.
        private void AddEntry()
        {
            _bodies.Add(null);
            _details.Add(Detail.Hidden);
        }

        private void Remove(int index)
        {
            ReleaseBody(index);
            int last = _bodies.Count - 1;
            _bodies[index] = _bodies[last];
            _bodies.RemoveAt(last);
            _details[index] = _details[last];
            _details.RemoveAt(last);
            _simulation.RemoveAt(index);
        }

        private void UpdateViewer()
        {
            _activeViewer = _viewer != null ? _viewer : Camera.main;
            if (_activeViewer != null)
                GeometryUtility.CalculateFrustumPlanes(_activeViewer, _viewPlanes);
        }

        private bool IsHidden(Vector3 position)
        {
            if (_activeViewer == null)
                return true;

            float distance = Vector3.Distance(position, _activeViewer.transform.position);
            if (distance > Mathf.Min(_settings.HiddenDistance, Drawing.VisibleDistance * _guard.Share * 1.1f))
                return true;

            // Larger than a person, because each VR eye sees a little past the camera's own view.
            var bounds = new Bounds(position + Vector3.up, new Vector3(3f, 3f, 3f));
            if (distance <= CloseToViewer)
                return false;
            return !GeometryUtility.TestPlanesAABB(_viewPlanes, bounds) || IsBehindBuilding(position, distance);
        }

        // Two lines, one past each shoulder, so that a lamp post does not count. Needs colliders on the buildings; without them this is never true.
        private bool IsBehindBuilding(Vector3 position, float distance)
        {
            Vector3 eyes = _activeViewer.transform.position;
            Vector3 aside = Vector3.Cross(Vector3.up, position - eyes).normalized * (0.7f * PeopleSize);
            Vector3 chest = position + Vector3.up * (1.3f * PeopleSize);
            return IsBlocked(eyes, chest + aside) && IsBlocked(eyes, chest - aside);
        }

        private static bool IsBlocked(Vector3 eyes, Vector3 target) =>
            Physics.Linecast(eyes, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.distance > CloseToViewer && hit.collider.GetComponentInParent<PedestrianBody>() == null;
    }
}
