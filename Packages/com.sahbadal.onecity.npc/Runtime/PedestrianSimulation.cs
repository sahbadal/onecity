using System;
using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Moves pedestrians as plain data. It knows nothing about GameObjects, so people out of sight stay cheap.</summary>
    public sealed partial class PedestrianSimulation : IPlaceFinder
    {
        private const float MaxStep = 0.05f;
        private const int MaxStepsPerFrame = 4;
        private const float LookAhead = 3.5f;
        private const float SteerDistance = 1.2f;
        private const float TurnDegreesPerSecond = 220f;
        private const float TurnSharpness = 7f;
        private const float Acceleration = 5f;
        private const float SideStepSpeed = 1.5f;
        private const float StrafeSpeed = 0.9f;
        private const float PushStrength = 14f;
        private const float MaxPushSpeed = 1.2f;
        private const float SqueezeAfter = 1.5f;
        private const float SqueezeSpeed = 0.8f;
        private const float SqueezedSize = 0.35f;
        private const float TurnBackAfter = 8f;
        private const float ArriveDistance = 0.05f;
        private const float GiveWaySeconds = 4f;
        private const int PickAttempts = 16;
        private const float GiveUpWalkingAfter = 12f;
        private const int ThoughtsPerStep = 8;
        private const float SlowTraffic = 1.45f;
        private const float MaxCommuteHours = 6f;

        private readonly PathGraph _graph;
        private readonly System.Random _random;
        private readonly NeighbourGrid _grid = new NeighbourGrid(LookAhead);
        private readonly NeighbourGrid _fixedGrid = new NeighbourGrid(LookAhead);
        private readonly List<Obstacle> _obstacles = new List<Obstacle>();
        private Obstacle[] _fixedObstacles = Array.Empty<Obstacle>();
        private readonly float _side;
        private readonly float _radius;
        private readonly float _minSpeed;
        private readonly float _maxSpeed;

        private readonly Dictionary<PlaceType, PlaceIndex> _placesByType = new Dictionary<PlaceType, PlaceIndex>();
        private readonly ActionPlanner _planner = new ActionPlanner();
        private readonly List<int> _nearPlaces = new List<int>();
        private readonly Predicate<int> _isUsable;
        private double _time;
        private int _thoughtsLeft = ThoughtsPerStep;
        private int _searchNode;
        private readonly float[] _nodeCrowd;
        private float _highestCrowd = 1f;
        private PlaceVisits[] _places = Array.Empty<PlaceVisits>();
        private int _lastId;
        private Pedestrian[] _people = new Pedestrian[64];

        public PedestrianSimulation(PathGraph graph, WalkingSide side, float minSpeed, float maxSpeed, float bodyRadius, int seed)
        {
            _graph = graph;
            _side = side == WalkingSide.Left ? -1f : 1f;
            _minSpeed = minSpeed;
            _maxSpeed = maxSpeed;
            _radius = bodyRadius;
            _random = new System.Random(seed);
            _isUsable = IsUsable;
            _nodeCrowd = new float[graph.NodeCount];
            Array.Fill(_nodeCrowd, 1f);
        }

        public int Count { get; private set; }
        public int LeavingCount { get; private set; }

        /// <summary>City time from 0 to 24. Places use it for their opening hours.</summary>
        public float Hour { get; set; } = 12f;

        /// <summary>City hours since day 0. Needs grow with it.</summary>
        public double CityHours { get; set; }

        /// <summary>How fast city time runs. People leave home early enough to be at work on time.</summary>
        public float CityHoursPerSecond { get; set; }

        /// <summary>How often a person's next trip is to a place instead of just somewhere else, from 0 to 1. Not used by people with a mind.</summary>
        public float VisitChance { get; set; }

        /// <summary>1 = normal. Set it before adding places and people.</summary>
        public float BodySize { get; set; } = 1f;

        public ref readonly Pedestrian this[int index] => ref _people[index];

        /// <param name="nodes">The graph node in front of each place.</param>
        public void SetPlaces(IReadOnlyList<Place> places, IReadOnlyList<int> nodes)
        {
            for (int i = 0; i < Count; i++)
                CancelVisit(ref _people[i]);

            _places = new PlaceVisits[places.Count];
            for (int i = 0; i < _places.Length; i++)
                _places[i] = new PlaceVisits(places[i], nodes[i], BodySize);

            _placesByType.Clear();
            for (int i = 0; i < _places.Length; i++)
            {
                if (!_placesByType.TryGetValue(_places[i].Type, out PlaceIndex index))
                    _placesByType.Add(_places[i].Type, index = new PlaceIndex());
                index.Add(i, _graph.GetPosition(nodes[i]));
            }
        }

        /// <summary>From now on this place opens only while someone works there.</summary>
        public void AddStaff(Resident worker) => _places[worker.Job].HasStaff = true;

        public bool IsOpen(int place) => _places[place].IsOpen(Hour);

        /// <summary>True during working hours, and before them for as long as the walk to work takes.</summary>
        public bool ShouldWork(Resident resident)
        {
            if (!resident.HasJob)
                return false;
            float walk = Mathf.Min(MaxCommuteHours, resident.Commute / Mathf.Lerp(_minSpeed, _maxSpeed, resident.Pace) / resident.PaceFactor * SlowTraffic * CityHoursPerSecond);
            return DayTime.IsBetween(Hour, DayTime.Wrap(resident.WorkStart - walk), resident.WorkEnd);
        }

        /// <summary>Call after a jump in city time, so that needs do not jump with it.</summary>
        public void SkipTime(double cityHours)
        {
            CityHours = cityHours;
            for (int i = 0; i < Count; i++)
                _people[i].Brain?.SkipTime(cityHours);
        }

        /// <summary>The Animator bool for what this person is doing now, or an empty string.</summary>
        public string GetAnimation(int index, out bool isSitting)
        {
            ref readonly Pedestrian person = ref _people[index];
            isSitting = false;
            switch (person.Activity)
            {
                case PedestrianActivity.Working: return "Work";
                case PedestrianActivity.Watching: return "Watch";
                case PedestrianActivity.Accompanying: return person.Speed > 0.1f ? "" : ((int)(_time / 5d) + person.Id) % 3 == 0 ? "Talk" : "Listen";
                case PedestrianActivity.Reacting: return person.Speed < 0.1f ? person.Response.Animation : "";
                case PedestrianActivity.Talking: return person.Talk.Speaker == person.Id ? "Talk" : "Listen";
            }
            if (person.Activity != PedestrianActivity.UsingPlace)
                return "";

            PlaceType place = person.Place >= 0 ? _places[person.Place].Type : null;
            isSitting = place != null && place.IsSeat;
            string animation = person.Brain != null && person.Brain.HasPlan ? person.Brain.CurrentAction.Source.Animation : "";
            return animation.Length > 0 || place == null ? animation : place.Animation;
        }

        /// <summary>What this person holds, or null.</summary>
        /// <param name="isUsing">Doing something with it now, not only carrying it.</param>
        internal GameObject GetProp(int index, out bool isUsing)
        {
            ref readonly Pedestrian person = ref _people[index];
            isUsing = false;
            if (person.IsFleeing)
                return null;
            if (person.Response != null && person.Response.Props.Length > 0)
            {
                isUsing = person.Activity == PedestrianActivity.Reacting && person.Speed < 0.1f;
                return Pick(person.Response.Props, person.Id);
            }
            if (person.Brain == null)
                return null;

            if (IsDoingWhileWalking(person) || (person.Activity == PedestrianActivity.UsingPlace && person.Brain.HasPlan))
            {
                IReadOnlyList<GameObject> props = person.Brain.CurrentAction.Source.Props;
                if (props.Count > 0)
                {
                    isUsing = true;
                    return Pick(props, person.Id);
                }
            }
            IReadOnlyList<GameObject> held = person.Brain.FindHeldItem();
            return held != null ? Pick(held, person.Id) : null;
        }

        private static GameObject Pick(IReadOnlyList<GameObject> props, int id) => props[id % props.Count];

        /// <summary>What this person is looking at, if it is something special.</summary>
        public bool TryGetLookTarget(int index, out Vector3 target)
        {
            ref readonly Pedestrian person = ref _people[index];
            target = person.DangerPosition;
            if (person.Activity == PedestrianActivity.Watching)
                return true;
            if (person.Activity == PedestrianActivity.UsingPlace && person.Place >= 0 && _places[person.Place].Type.IsSeat)
                return TryLookAtNeighbour(person, out target);
            if (person.Leader != 0 && (person.Activity == PedestrianActivity.Accompanying || ((int)(_time / 4d) + person.Id) % 3 == 0))
                return TryFindPosition(person, person.Leader, out target);
            if (person.Talk == null)
                return false;
            return TryFindPosition(person, person.Talk.Speaker == person.Id ? person.Talk.Listener : person.Talk.Speaker, out target);
        }

        // People on the same bench turn to each other now and then.
        private bool TryLookAtNeighbour(in Pedestrian person, out Vector3 target)
        {
            const double lookSeconds = 4d;
            target = default;
            if (((int)(_time / lookSeconds) + person.Id) % 3 != 0)
                return false;

            int neighbour = _places[person.Place].FindOtherUser(person.Id);
            return neighbour != 0 && TryFindPosition(person, neighbour, out target);
        }

        private bool TryFindPosition(in Pedestrian near, int id, out Vector3 position)
        {
            int cellX = _grid.ToCell(near.Position.x);
            int cellZ = _grid.ToCell(near.Position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _grid.First(x, z); other >= 0; other = _grid.Next(other))
                    {
                        if (other >= Count || _people[other].Id != id)
                            continue;
                        position = _people[other].Position;
                        return true;
                    }
                }
            }
            position = default;
            return false;
        }

        /// <summary>Makes a node more or less popular. 1 is normal, 0 means nobody chooses it.</summary>
        public void SetCrowd(int node, float crowd)
        {
            _nodeCrowd[node] = crowd;
            _highestCrowd = Mathf.Max(_highestCrowd, crowd);
        }

        /// <summary>A random node, chosen more often where the crowd is set higher.</summary>
        public int PickNode()
        {
            int node = 0;
            for (int attempt = 0; attempt < PickAttempts; attempt++)
            {
                node = _random.Next(_graph.NodeCount);
                if (_random.NextDouble() * _highestCrowd < _nodeCrowd[node])
                    break;
            }
            return node;
        }

        /// <summary>Lamp posts, trees and other things that never move.</summary>
        public void SetFixedObstacles(PathNetwork network)
        {
            _fixedObstacles = new Obstacle[network.ObstacleCount];
            _fixedGrid.Clear(_fixedObstacles.Length);
            for (int i = 0; i < _fixedObstacles.Length; i++)
            {
                _fixedObstacles[i] = new Obstacle(network.GetObstaclePosition(i), network.GetObstacleRadius(i));
                _fixedGrid.Add(i, _fixedObstacles[i].Position);
            }
        }

        public void ClearObstacles() => _obstacles.Clear();
        public void AddObstacle(Vector3 position, float radius) => _obstacles.Add(new Obstacle(position, radius));

        /// <summary>Adds a person at a node. Without a resident it is a nameless passer-by. Returns false if the node has no path.</summary>
        public bool TryAddAtNode(int node, Resident resident = null) => TryAdd(node, 0f, resident);

        /// <summary>Adds a person part of the way along a path that starts at the node.</summary>
        public bool TryAddAlongPath(int node, Resident resident = null) => TryAdd(node, (float)_random.NextDouble(), resident);

        /// <summary>Adds a worker who is already at work.</summary>
        public bool TryAddAtWork(Resident resident)
        {
            PlaceVisits place = _places[resident.Job];
            if (!TryAdd(place.Node, 0f, resident))
                return false;

            ref Pedestrian person = ref _people[Count - 1];
            ForgetPlace(ref person);
            person.Place = resident.Job;
            person.IsOnDuty = true;
            person.Node = place.Node;
            (person.From, person.To) = (person.To, person.From);
            GoToWorkerSpot(ref person, place);
            StartWork(ref person, place);
            person.Position = person.Target;
            person.Forward = person.Facing;
            return true;
        }

        /// <summary>Removes a person. The last person takes over the freed index.</summary>
        public void RemoveAt(int index)
        {
            StopTalking(ref _people[index]);
            LetGoOfEvent(ref _people[index]);
            LeaveFriends(ref _people[index]);
            if (_people[index].GuestOf != null)
                _people[index].GuestOf.Guests--;
            if (_people[index].IsLeaving)
                LeavingCount--;
            ForgetPlace(ref _people[index]);
            if (_people[index].Resident != null)
                _people[index].Resident.IsOutside = false;

            Count--;
            // Swap instead of clear so the route list is reused.
            (_people[index], _people[Count]) = (_people[Count], _people[index]);
        }

        /// <summary>Sends a person to an entrance. HasLeft becomes true when they get there.</summary>
        public void Leave(int index) => Leave(index, true);

        private void Leave(int index, bool endsEvent)
        {
            ref Pedestrian person = ref _people[index];
            if (person.IsLeaving)
                return;
            if (endsEvent)
                LetGoOfEvent(ref person);
            LeaveFriends(ref person);

            person.IsLeaving = true;
            LeavingCount++;
            // Runs to safety first. The way home is planned after that.
            if (person.IsFleeing)
                return;
            StopTalking(ref person);
            if (!CancelVisit(ref person))
                PlanFrom(ref person, person.To);
        }

        public void Step(float deltaTime)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(deltaTime / MaxStep), 1, MaxStepsPerFrame);
            float step = Mathf.Min(deltaTime / steps, MaxStep);
            if (step <= 0f)
                return;

            for (int s = 0; s < steps; s++)
            {
                _time += step;
                _thoughtsLeft = ThoughtsPerStep;
                ForgetOldDangers();
                EndOldEvents();
                _grid.Clear(Count);
                for (int i = 0; i < Count; i++)
                {
                    if (!_people[i].IsInside && !_people[i].HasLeft)
                        _grid.Add(i, _people[i].Position);
                }
                for (int i = 0; i < Count; i++)
                {
                    NoticeDanger(ref _people[i]);
                    NoticeEvents(i);
                    LookForCompany(i);
                    Move(i, step);
                }
            }
        }

        private bool TryAdd(int node, float fraction, Resident resident)
        {
            int degree = _graph.Degree(node);
            if (degree == 0)
                return false;

            if (Count == _people.Length)
                Array.Resize(ref _people, Count * 2);

            ref Pedestrian person = ref _people[Count];
            List<int> route = person.Route ?? new List<int>(16);
            int to = _graph.GetNeighbour(node, _random.Next(degree));
            Vector3 a = _graph.GetPosition(node);
            Vector3 b = _graph.GetPosition(to);
            Vector3 direction = Flat(b - a).normalized;

            person = new Pedestrian
            {
                Id = ++_lastId,
                Place = -1,
                Route = route,
                TalkAgainAt = _time + _random.NextDouble() * 20d,
                LastDanger = _lastDanger,
                Resident = resident,
                From = node,
                To = to,
                PreferredSpeed = Mathf.Lerp(_minSpeed, _maxSpeed, resident?.Pace ?? (float)_random.NextDouble()) * (resident?.PaceFactor ?? 1f),
                Lane = resident?.Lane ?? Mathf.Lerp(0.15f, 0.95f, (float)_random.NextDouble()),
                Forward = direction
            };

            person.Lateral = LaneOffset(person, UsableHalfWidth(node, to));
            person.Position = Vector3.Lerp(a, b, fraction) + Right(direction) * person.Lateral;
            person.Velocity = direction * person.PreferredSpeed;
            if (resident != null)
            {
                resident.IsOutside = true;
                resident.Brain?.GoOut(CityHours, _random);
            }
            PlanFrom(ref person, to);
            Count++;
            return true;
        }

        private void Move(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            if (person.HasLeft)
                return;
            if (person.Leader != 0 && FollowFriend(index, dt))
                return;
            if (person.Activity != PedestrianActivity.Walking)
            {
                Visit(index, dt);
                return;
            }

            if (person.DoingUntil > 0d)
                KeepDoingWhileWalking(ref person);

            Vector3 a = _graph.GetPosition(person.From);
            Vector3 b = _graph.GetPosition(person.To);
            Vector3 path = Flat(b - a);
            float length = path.magnitude;
            Vector3 along = path / length;
            Vector3 right = Right(along);
            Vector3 fromStart = Flat(person.Position - a);
            float distance = Vector3.Dot(fromStart, along);
            float offset = Vector3.Dot(fromStart, right);
            float halfWidth = UsableHalfWidth(person.From, person.To);

            Avoidance avoidance = Avoid(index, along, right, offset, halfWidth);

            float wantedLateral = avoidance.HasBlocker ? offset + avoidance.SideStep
                : person.Leader != 0 ? person.FriendLateral : LaneOffset(person, halfWidth);
            wantedLateral = Mathf.Clamp(wantedLateral, -halfWidth, halfWidth);
            person.Lateral = Mathf.MoveTowards(person.Lateral, wantedLateral, SideStepSpeed * dt);

            // Always aims ahead, also past the end of the path. Aiming only sideways could pin someone against a lamp post.
            Vector3 steerPoint = a + along * (distance + SteerDistance) + right * person.Lateral;
            Vector3 direction = Flat(steerPoint - person.Position).normalized;
            float speedLimit = avoidance.SpeedLimit;
            speedLimit = Mathf.Max(speedLimit, SqueezeSpeed * GetSqueeze(person));

            // Slow down for sharp corners instead of turning on the spot.
            float facing = Vector3.Dot(person.Forward, direction);
            Vector3 wanted = direction * Mathf.Min(GetPace(person) * Mathf.Clamp(facing, 0.3f, 1f), speedLimit);

            // Lets people step aside even while standing still.
            if (avoidance.HasBlocker)
            {
                float sideStep = Mathf.Clamp((person.Lateral - offset) * 2f, -StrafeSpeed, StrafeSpeed);
                float sideways = Vector3.Dot(wanted, right);
                if (Mathf.Abs(sideStep) > Mathf.Abs(sideways))
                    wanted += right * (sideStep - sideways);
            }

            Vector3 push = Vector3.ClampMagnitude(avoidance.Push * PushStrength, MaxPushSpeed);
            float pushSideways = Vector3.Dot(push, right);
            if (Mathf.Abs(offset) > halfWidth && pushSideways * offset > 0f)
                push -= right * pushSideways;

            Vector3 position = person.Position + Accelerate(ref person, wanted + push, dt);
            float newDistance = Vector3.Dot(Flat(position - a), along);
            position.y = Mathf.Lerp(a.y, b.y, newDistance / length);
            person.Position = position;

            bool stuck = newDistance - distance < 0.2f * dt;
            // Calms down slowly, so that someone who squeezes through a jam also gets out of it.
            person.BlockedTime = stuck ? person.BlockedTime + dt : Mathf.Max(0f, person.BlockedTime - dt * 0.4f);

            if (person.BlockedTime > TurnBackAfter)
                TurnBack(ref person);
            else if (newDistance >= length - Mathf.Min(halfWidth, length * 0.4f))
                ReachNode(ref person);
        }

        private Avoidance Avoid(int index, Vector3 along, Vector3 right, float offset, float halfWidth)
        {
            var result = new Avoidance { SpeedLimit = float.MaxValue, NearestAhead = LookAhead };
            ref readonly Pedestrian self = ref _people[index];
            float pace = GetPace(self);
            // Shoulder to shoulder in a jam. Without this, a crowded corner could lock up for good.
            float squeezedRadius = _radius * Mathf.Lerp(1f, SqueezedSize, GetSqueeze(self));
            // Two flower pots with a small gap in the only way through: brushing past them is better than standing there.
            float fixedSize = Mathf.Lerp(1f, SqueezedSize, GetSqueeze(self));

            int cellX = _grid.ToCell(self.Position.x);
            int cellZ = _grid.ToCell(self.Position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _grid.First(x, z); other >= 0; other = _grid.Next(other))
                    {
                        if (other == index || !_grid.IsInCell(other, x, z))
                            continue;
                        ref readonly Pedestrian person = ref _people[other];
                        if (AreFriends(self, person))
                            continue;
                        AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                            person.Position, person.Velocity, squeezedRadius, squeezedRadius, 0.5f, pace);
                    }

                    for (int other = _fixedGrid.First(x, z); other >= 0; other = _fixedGrid.Next(other))
                    {
                        if (!_fixedGrid.IsInCell(other, x, z))
                            continue;
                        ref readonly Obstacle obstacle = ref _fixedObstacles[other];
                        AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                            obstacle.Position, Vector3.zero, squeezedRadius, obstacle.Radius * fixedSize, 1f, pace);
                    }
                }
            }

            foreach (Obstacle obstacle in _obstacles)
            {
                AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                    obstacle.Position, Vector3.zero, _radius, obstacle.Radius, 1f, pace);
            }

            return result;
        }

        private void AvoidOne(ref Avoidance result, Vector3 position, Vector3 along, Vector3 right, float offset,
            float halfWidth, Vector3 otherPosition, Vector3 otherVelocity, float ownRadius, float otherRadius, float pushShare,
            float ownSpeed)
        {
            Vector3 toOther = otherPosition - position;
            if (Mathf.Abs(toOther.y) > 2f)
                return;
            toOther.y = 0f;

            float sqrDistance = toOther.sqrMagnitude;
            float reach = LookAhead + otherRadius;
            if (sqrDistance > reach * reach)
                return;

            float touch = ownRadius + otherRadius;
            if (sqrDistance < touch * touch)
            {
                float distance = Mathf.Sqrt(sqrDistance);
                Vector3 away = distance > 0.001f ? toOther / -distance : right * _side;
                result.Push += away * ((touch - distance) * pushShare);
            }

            float ahead = Vector3.Dot(toOther, along);
            float sideways = Vector3.Dot(toOther, right);
            float clearance = touch + 0.2f;
            if (ahead <= 0f || Mathf.Abs(sideways) >= clearance)
                return;

            float otherSpeed = Vector3.Dot(otherVelocity, along);
            if (otherSpeed >= ownSpeed && ahead > touch)
                return;

            if (Mathf.Abs(sideways) < touch)
                result.SpeedLimit = Mathf.Min(result.SpeedLimit, Mathf.Max(0f, otherSpeed) + Mathf.Max(0f, ahead - touch) * 1.5f);

            if (ahead >= result.NearestAhead)
                return;

            result.NearestAhead = ahead;
            result.HasBlocker = true;

            // Head-on: both step to their walking side. Otherwise go around the freer side.
            float stepDirection = Mathf.Abs(sideways) > 0.1f ? -Mathf.Sign(sideways) : otherSpeed < 0f ? _side : -_side;
            float needed = clearance - stepDirection * -sideways;
            if (Mathf.Abs(offset + stepDirection * needed) > halfWidth)
            {
                float otherWay = clearance + stepDirection * -sideways;
                if (Mathf.Abs(offset - stepDirection * otherWay) <= halfWidth)
                {
                    stepDirection = -stepDirection;
                    needed = otherWay;
                }
            }
            result.SideStep = stepDirection * needed;
        }

        // From 0 to 1 while someone cannot get on.
        private static float GetSqueeze(in Pedestrian person) => Mathf.Clamp01((person.BlockedTime - SqueezeAfter) * 0.7f);

        private void ReachNode(ref Pedestrian person)
        {
            int node = person.To;
            if (person.IsFleeing)
            {
                KeepRunning(ref person, node);
                return;
            }
            if (person.Leader != 0)
            {
                FollowAroundCorner(ref person, node);
                return;
            }
            person.RouteIndex++;

            if (person.RouteIndex >= person.Route.Count)
            {
                Arrive(ref person, node);
                return;
            }

            if (IsGoingForEvent(person))
            {
                person.From = node;
                person.To = person.Route[person.RouteIndex];
                KeepLateral(ref person);
                return;
            }

            bool isLateForWork = person.Resident != null && !person.IsOnDuty && !person.IsLeaving && ShouldWork(person.Resident);
            if (isLateForWork || (IsWandering(person) && TryThink(ref person, node)))
            {
                ContinueFrom(ref person, node);
                return;
            }

            person.From = node;
            person.To = person.Route[person.RouteIndex];
            KeepLateral(ref person);
        }

        private void Arrive(ref Pedestrian person, int node)
        {
            person.Node = node;
            if (person.IsLeaving)
                person.HasLeft = true;
            else if (IsGoingForEvent(person))
                ArriveForEvent(ref person, node);
            else if (person.Place >= 0)
                StartVisit(ref person);
            else if (person.Brain != null && person.Brain.HasPlan && !person.Brain.CurrentAction.Source.WhileWalking)
                StartActionHere(ref person);
            else
                ContinueFrom(ref person, node);
        }

        private void ContinueFrom(ref Pedestrian person, int node)
        {
            PlanFrom(ref person, node);
            if (person.Route.Count < 2)
            {
                Arrive(ref person, node);
                return;
            }

            person.RouteIndex = 1;
            person.From = node;
            person.To = person.Route[1];
            KeepLateral(ref person);
        }

        private void StartVisit(ref Pedestrian person)
        {
            PlaceVisits place = _places[person.Place];
            if (person.IsOnDuty)
            {
                GoToWorkerSpot(ref person, place);
                return;
            }

            if (!place.IsOpen(Hour))
            {
                person.Brain?.Drop();
                ContinueFrom(ref person, place.Node);
                return;
            }

            person.Activity = PedestrianActivity.Waiting;
            person.Timer = 0f;
            place.Arrive(person.Id);
        }

        private static void GoToWorkerSpot(ref Pedestrian person, PlaceVisits place)
        {
            person.Target = place.GetWorkerSpot(place.WorkersPresent);
            person.Facing = place.WorkerForward;
            person.Timer = 0f;
            person.Activity = PedestrianActivity.GoingToSpot;
        }

        private static void StartWork(ref Pedestrian person, PlaceVisits place)
        {
            person.Velocity = Vector3.zero;
            person.Activity = PedestrianActivity.Working;
            person.IsInside = place.Type.WorkInside;
            place.StartWork();
        }

        // Steps to a free place at the edge of the footpath first, out of everyone's way.
        private void StartActionHere(ref Pedestrian person)
        {
            FindSpotAtEdge(ref person);
            person.Timer = 0f;
            person.Activity = PedestrianActivity.GoingToSpot;
        }

        private void FindSpotAtEdge(ref Pedestrian person)
        {
            Vector3 a = _graph.GetPosition(person.From);
            Vector3 b = _graph.GetPosition(person.To);
            float length = Vector3.Distance(a, b);
            Vector3 along = Flat(b - a).normalized;
            Vector3 right = Right(along);
            float edge = UsableHalfWidth(person.From, person.To) + _radius * 0.8f;
            float here = Vector3.Dot(Flat(person.Position - a), along);

            for (int attempt = 0; attempt < PickAttempts; attempt++)
            {
                // Looks further back each time. Some people use the other side.
                float back = (float)_random.NextDouble() * (1f + attempt);
                float side = attempt % 3 == 2 ? -_side : _side;
                float distance = Mathf.Clamp(here - back, Mathf.Min(1f, length * 0.5f), length);
                person.Target = Vector3.Lerp(a, b, distance / length) + right * (side * edge);
                person.Facing = right * -side;
                if (IsFreeToStand(person.Id, person.Target, 0.7f * BodySize))
                    break;
            }
        }

        private bool IsFreeToStand(int id, Vector3 position, float space)
        {
            int cellX = _grid.ToCell(position.x);
            int cellZ = _grid.ToCell(position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _grid.First(x, z); other >= 0; other = _grid.Next(other))
                    {
                        if (!_grid.IsInCell(other, x, z) || other >= Count)
                            continue;
                        ref readonly Pedestrian person = ref _people[other];
                        bool isStaying = person.Activity == PedestrianActivity.GoingToSpot || person.Activity == PedestrianActivity.UsingPlace
                            || person.Activity == PedestrianActivity.Watching || person.Activity == PedestrianActivity.Reacting;
                        Vector3 taken = isStaying ? person.Target : person.Position;
                        if (person.Id != id && person.Activity != PedestrianActivity.Walking && Flat(taken - position).sqrMagnitude < space * space)
                            return false;
                    }
                }
            }
            return true;
        }

        private float PickDuration(in Pedestrian person)
        {
            NpcAction action = person.Brain != null && person.Brain.HasPlan ? person.Brain.CurrentAction.Source : null;
            PlaceType place = person.Place >= 0 ? _places[person.Place].Type : null;
            bool useAction = action != null && (action.HasOwnTime || place == null);
            float min = useAction ? action.MinSeconds : place.MinSeconds;
            float max = useAction ? action.MaxSeconds : place.MaxSeconds;
            return Mathf.Lerp(min, max, (float)_random.NextDouble());
        }

        private void Visit(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            person.Timer += dt;

            switch (person.Activity)
            {
                case PedestrianActivity.Talking:
                    KeepTalking(index, dt);
                    break;

                case PedestrianActivity.Watching:
                    KeepWatching(index, dt);
                    break;

                case PedestrianActivity.Reacting:
                    KeepReacting(index, dt);
                    break;

                case PedestrianActivity.Waiting:
                    PlaceVisits place = _places[person.Place];
                    if (!place.IsOpen(Hour))
                    {
                        CancelVisit(ref person);
                    }
                    else if (place.TryTakeSpot(person.Id, out int spot))
                    {
                        person.Target = place.GetSpot(spot);
                        person.Facing = place.SpotForward;
                        person.Timer = 0f;
                        person.Activity = PedestrianActivity.GoingToSpot;
                    }
                    else
                    {
                        MoveTo(index, place.GetQueueSpot(place.GetQueuePosition(person.Id)), place.QueueForward, dt);
                    }
                    break;

                case PedestrianActivity.GoingToSpot:
                    if (!MoveTo(index, person.Target, person.Facing, dt) && person.Timer < GiveUpWalkingAfter)
                        break;
                    if (person.IsOnDuty)
                    {
                        StartWork(ref person, _places[person.Place]);
                        break;
                    }
                    person.Timer = -PickDuration(person);
                    person.Activity = PedestrianActivity.UsingPlace;
                    break;

                case PedestrianActivity.UsingPlace:
                    person.Velocity = Vector3.zero;
                    person.Forward = Turn(person.Forward, person.Facing, TurnDegreesPerSecond * dt);
                    if (person.Timer >= 0f)
                        FinishVisit(ref person);
                    break;

                case PedestrianActivity.Working:
                    person.Forward = Turn(person.Forward, person.Facing, TurnDegreesPerSecond * dt);
                    if (!ShouldWork(person.Resident))
                        EndVisit(ref person);
                    break;
            }
        }

        // Walks straight to a point near the footpath. Returns true once there.
        private bool MoveTo(int index, Vector3 target, Vector3 facing, float dt)
        {
            ref Pedestrian person = ref _people[index];
            Vector3 toTarget = Flat(target - person.Position);
            float distance = toTarget.magnitude;
            if (distance <= ArriveDistance)
            {
                person.Position = target;
                person.Velocity = Vector3.zero;
                person.Forward = Turn(person.Forward, facing, TurnDegreesPerSecond * dt);
                return true;
            }

            Vector3 direction = toTarget / distance;
            Vector3 wanted = direction * Mathf.Min(GetPace(person), 0.15f + distance * 1.5f);
            // Close to the target, or after a while, people squeeze past instead of being pushed around for ever.
            if (distance > 0.6f && person.Timer < GiveWaySeconds)
                wanted += Vector3.ClampMagnitude(FindPush(index) * PushStrength, MaxPushSpeed * 0.5f);

            Vector3 position = person.Position + Accelerate(ref person, wanted, dt);
            if (distance < 0.3f)
                person.Forward = Turn(person.Forward, facing, TurnDegreesPerSecond * dt);
            position.y = Mathf.Lerp(person.Position.y, target.y, Mathf.Min(1f, person.Speed * dt / distance));
            person.Position = position;
            return false;
        }

        private Vector3 FindPush(int index)
        {
            Vector3 position = _people[index].Position;
            Vector3 push = Vector3.zero;
            float touch = _radius * 2f;
            int cellX = _grid.ToCell(position.x);
            int cellZ = _grid.ToCell(position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _grid.First(x, z); other >= 0; other = _grid.Next(other))
                    {
                        if (other == index || !_grid.IsInCell(other, x, z))
                            continue;
                        Vector3 away = Flat(position - _people[other].Position);
                        float distance = away.magnitude;
                        if (distance < touch && distance > 0.001f)
                            push += away / distance * (touch - distance);
                    }
                }
            }
            return push;
        }

        private void FinishVisit(ref Pedestrian person)
        {
            if (person.Brain != null && person.Brain.HasPlan)
                person.Brain.CompleteStep();
            EndVisit(ref person);
        }

        // Returns false if the person was only walking.
        private bool CancelVisit(ref Pedestrian person)
        {
            person.Brain?.Drop();
            if (person.Activity == PedestrianActivity.Walking)
            {
                ForgetPlace(ref person);
                return false;
            }

            EndVisit(ref person);
            return true;
        }

        private void EndVisit(ref Pedestrian person)
        {
            ForgetPlace(ref person);
            WalkOn(ref person);
        }

        // Back onto the path the person came along, and on from its end.
        private void WalkOn(ref Pedestrian person)
        {
            person.Activity = PedestrianActivity.Walking;
            person.BlockedTime = 0f;
            KeepLateral(ref person);
            PlanFrom(ref person, person.To);
        }

        private void ForgetPlace(ref Pedestrian person)
        {
            if (person.Place < 0)
                return;
            if (!person.IsOnDuty)
                _places[person.Place].Forget(person.Id);
            else if (person.Activity == PedestrianActivity.Working)
                _places[person.Place].EndWork();

            person.Place = -1;
            person.IsOnDuty = false;
            person.IsInside = false;
        }

        private void TurnBack(ref Pedestrian person)
        {
            (person.From, person.To) = (person.To, person.From);
            person.BlockedTime = 0f;
            KeepLateral(ref person);
            PlanFrom(ref person, person.To);
        }

        // The side offset is measured from the current path, so it must be measured again after changing path.
        private void KeepLateral(ref Pedestrian person)
        {
            Vector3 a = _graph.GetPosition(person.From);
            Vector3 along = Flat(_graph.GetPosition(person.To) - a).normalized;
            float halfWidth = UsableHalfWidth(person.From, person.To);
            person.Lateral = Mathf.Clamp(Vector3.Dot(Flat(person.Position - a), Right(along)), -halfWidth, halfWidth);
        }

        private void PlanFrom(ref Pedestrian person, int node)
        {
            ForgetPlace(ref person);
            person.RouteIndex = 0;
            int goal = person.IsLeaving ? PickExit(person, node)
                : IsGoingForEvent(person) ? person.EventNode
                : TryGoToWork(ref person) ? _places[person.Place].Node
                : person.Brain != null ? PickGoalFor(ref person, node)
                : TryPickPlace(ref person, node) ? _places[person.Place].Node
                : PickDestination(node);
            _graph.TryFindRoute(node, goal, person.Route);
        }

        private bool TryGoToWork(ref Pedestrian person)
        {
            if (person.Resident == null || !ShouldWork(person.Resident))
                return false;
            person.Brain?.Drop();
            person.Place = person.Resident.Job;
            person.IsOnDuty = true;
            return true;
        }

        private static bool IsWandering(in Pedestrian person) =>
            person.Brain != null && person.Place < 0 && !person.IsLeaving && !person.Brain.HasPlan;

        // Only a few people think in each step, so a big crowd never causes a slow frame.
        private bool TryThink(ref Pedestrian person, int node)
        {
            Brain brain = person.Brain;
            if (_thoughtsLeft <= 0 || !brain.IsReadyToThink(_time))
                return false;

            _thoughtsLeft--;
            _searchNode = node;
            brain.LetTimePass(CityHours);
            brain.Think(_time, _graph.GetPosition(node), _planner, this, _random);
            return brain.HasPlan;
        }

        // Where to walk for the next step of the plan. The same node means: do it here.
        private int PickGoalFor(ref Pedestrian person, int node)
        {
            Brain brain = person.Brain;
            if (!brain.HasPlan && !TryThink(ref person, node))
                return PickDestination(node);

            if (brain.CurrentAction.Source.WhileWalking)
            {
                if (person.DoingUntil <= 0d)
                    person.DoingUntil = _time + Mathf.Max(1f, PickDuration(person));
                return PickDestination(node);
            }

            PlaceType type = brain.CurrentAction.Source.Place;
            if (type == null)
                return node;

            _searchNode = node;
            int place = ((IPlaceFinder)this).FindPlace(type, _graph.GetPosition(node), out _);
            if (place < 0)
            {
                brain.Drop();
                return PickDestination(node);
            }

            person.Place = place;
            _places[place].Expect();
            return _places[place].Node;
        }

        private static bool IsDoingWhileWalking(in Pedestrian person) =>
            person.DoingUntil > 0d && person.Activity == PedestrianActivity.Walking && person.Brain != null && person.Brain.HasPlan
            && person.Brain.CurrentAction.Source.WhileWalking;

        private void KeepDoingWhileWalking(ref Pedestrian person)
        {
            if (!IsDoingWhileWalking(person))
            {
                person.DoingUntil = 0d;
                return;
            }
            if (_time < person.DoingUntil)
                return;
            person.DoingUntil = 0d;
            person.Brain.CompleteStep();
            PlanFrom(ref person, person.To);
        }

        private bool IsUsable(int place) =>
            _places[place].HasRoom && _places[place].IsOpen(Hour) && _graph.AreConnected(_searchNode, _places[place].Node);

        int IPlaceFinder.FindPlace(PlaceType type, Vector3 near, out Vector3 position)
        {
            position = near;
            if (!_placesByType.TryGetValue(type, out PlaceIndex index))
                return -1;

            // Not always the very nearest, or everyone would use the same one.
            index.FindNear(near, _isUsable, _nearPlaces);
            int best = -1;
            float bestScore = float.MaxValue;
            foreach (int place in _nearPlaces)
            {
                float appeal = Mathf.Max(0.05f, type.Popularity * _nodeCrowd[_places[place].Node]);
                float distance = Vector3.Distance(near, _graph.GetPosition(_places[place].Node));
                float score = (10f + distance) * Mathf.Lerp(0.6f, 1.4f, (float)_random.NextDouble()) / appeal;
                if (score >= bestScore)
                    continue;
                bestScore = score;
                best = place;
            }

            if (best >= 0)
                position = _graph.GetPosition(_places[best].Node);
            return best;
        }

        private bool TryPickPlace(ref Pedestrian person, int node)
        {
            if (_places.Length == 0 || _random.NextDouble() >= VisitChance)
                return false;

            // Compares a few random places and takes the one that is popular and not too far away.
            int best = -1;
            float bestScore = 0f;
            for (int attempt = 0; attempt < PickAttempts / 2; attempt++)
            {
                int candidate = _random.Next(_places.Length);
                PlaceVisits place = _places[candidate];
                if (place.Node == node || !place.HasRoom || !place.IsOpen(Hour) || !_graph.AreConnected(node, place.Node))
                    continue;

                float distance = Vector3.Distance(_graph.GetPosition(node), _graph.GetPosition(place.Node));
                float score = place.Type.Popularity * _nodeCrowd[place.Node] * (float)_random.NextDouble() / (20f + distance);
                if (score <= bestScore)
                    continue;
                bestScore = score;
                best = candidate;
            }

            if (best < 0)
                return false;
            person.Place = best;
            _places[best].Expect();
            return true;
        }

        private int PickDestination(int node)
        {
            for (int attempt = 0; attempt < PickAttempts; attempt++)
            {
                int candidate = PickNode();
                if (candidate != node && _graph.AreConnected(node, candidate))
                    return candidate;
            }
            return _graph.GetNeighbour(node, _random.Next(_graph.Degree(node)));
        }

        private int PickExit(in Pedestrian person, int node)
        {
            int home = person.Resident?.Home ?? -1;
            if (home >= 0 && _graph.AreConnected(node, home))
                return home;

            int best = node;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _graph.EntranceCount; i++)
            {
                int entrance = _graph.GetEntrance(i);
                float distance = (_graph.GetPosition(entrance) - _graph.GetPosition(node)).sqrMagnitude;
                if (distance < bestDistance && _graph.AreConnected(node, entrance))
                {
                    best = entrance;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private float UsableHalfWidth(int from, int to) => Mathf.Max(0f, _graph.GetWidth(from, to) * 0.5f - _radius);
        private float LaneOffset(in Pedestrian person, float halfWidth) => _side * person.Lane * halfWidth;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static Vector3 Right(Vector3 forward) => new Vector3(forward.z, 0f, -forward.x);

        // Speed and facing always change gradually, whatever the reason, so nobody jerks. Returns the movement for this step.
        private static Vector3 Accelerate(ref Pedestrian person, Vector3 wanted, float dt)
        {
            person.Velocity = Vector3.MoveTowards(person.Velocity, wanted, Acceleration * dt);
            if (person.Speed > 0.25f)
            {
                float angle = Vector3.Angle(person.Forward, person.Velocity);
                person.Forward = Turn(person.Forward, person.Velocity, Mathf.Min(angle * TurnSharpness, TurnDegreesPerSecond) * dt);
            }
            return person.Velocity * dt;
        }

        private static Vector3 Turn(Vector3 from, Vector3 to, float maxDegrees)
        {
            float current = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            float target = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(current, target, maxDegrees) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        private struct Avoidance
        {
            public bool HasBlocker;
            public float NearestAhead;
            public float SideStep;
            public float SpeedLimit;
            public Vector3 Push;
        }

        private readonly struct Obstacle
        {
            public readonly Vector3 Position;
            public readonly float Radius;

            public Obstacle(Vector3 position, float radius)
            {
                Position = position;
                Radius = radius;
            }
        }
    }
}
