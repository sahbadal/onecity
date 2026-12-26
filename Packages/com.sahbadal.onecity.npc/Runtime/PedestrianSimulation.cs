using System;
using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Moves pedestrians as plain data. It knows nothing about GameObjects, so people out of sight stay cheap.</summary>
    public sealed class PedestrianSimulation : IPlaceFinder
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
        private const float SqueezeSpeed = 0.35f;
        private const float TurnBackAfter = 5f;
        private const float ArriveDistance = 0.05f;
        private const float GiveWaySeconds = 4f;
        private const int PickAttempts = 16;
        private const float GiveUpWalkingAfter = 12f;
        private const int ThoughtsPerStep = 8;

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
        private IReadOnlyList<MindModel> _minds = Array.Empty<MindModel>();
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

        /// <summary>How often a person's next trip is to a place instead of just somewhere else, from 0 to 1. Not used by people with a mind.</summary>
        public float VisitChance { get; set; }

        public ref readonly Pedestrian this[int index] => ref _people[index];

        /// <param name="nodes">The graph node in front of each place.</param>
        public void SetPlaces(IReadOnlyList<Place> places, IReadOnlyList<int> nodes)
        {
            for (int i = 0; i < Count; i++)
                CancelVisit(ref _people[i]);

            _places = new PlaceVisits[places.Count];
            for (int i = 0; i < _places.Length; i++)
                _places[i] = new PlaceVisits(places[i], nodes[i]);

            _placesByType.Clear();
            for (int i = 0; i < _places.Length; i++)
            {
                if (!_placesByType.TryGetValue(_places[i].Type, out PlaceIndex index))
                    _placesByType.Add(_places[i].Type, index = new PlaceIndex());
                index.Add(i, _graph.GetPosition(nodes[i]));
            }
        }

        /// <summary>People added from now on get one of these at random. List a mind twice to make it twice as common.</summary>
        public void SetMinds(IReadOnlyList<MindModel> minds) => _minds = minds;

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
            if (person.Activity != PedestrianActivity.UsingPlace)
                return "";

            PlaceType place = person.Place >= 0 ? _places[person.Place].Type : null;
            isSitting = place != null && place.IsSeat;
            string animation = person.Brain != null && person.Brain.HasPlan ? person.Brain.CurrentAction.Source.Animation : "";
            return animation.Length > 0 || place == null ? animation : place.Animation;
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

        /// <summary>Adds a person at a node. Returns false if the node has no path.</summary>
        public bool TryAddAtNode(int node) => TryAdd(node, 0f);

        /// <summary>Adds a person part of the way along a path that starts at the node.</summary>
        public bool TryAddAlongPath(int node) => TryAdd(node, (float)_random.NextDouble());

        /// <summary>Removes a person. The last person takes over the freed index.</summary>
        public void RemoveAt(int index)
        {
            if (_people[index].IsLeaving)
                LeavingCount--;
            ForgetPlace(ref _people[index]);

            Count--;
            // Swap instead of clear so the route list is reused.
            (_people[index], _people[Count]) = (_people[Count], _people[index]);
        }

        /// <summary>Sends a person to an entrance. HasLeft becomes true when they get there.</summary>
        public void Leave(int index)
        {
            ref Pedestrian person = ref _people[index];
            if (person.IsLeaving)
                return;

            person.IsLeaving = true;
            LeavingCount++;
            if (!CancelVisit(ref person))
                PlanFrom(ref person, person.To);
        }

        public void CancelLeave(int index)
        {
            ref Pedestrian person = ref _people[index];
            if (!person.IsLeaving || person.HasLeft)
                return;

            person.IsLeaving = false;
            LeavingCount--;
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
                _grid.Clear(Count);
                for (int i = 0; i < Count; i++)
                    _grid.Add(i, _people[i].Position);
                for (int i = 0; i < Count; i++)
                    Move(i, step);
            }
        }

        private bool TryAdd(int node, float fraction)
        {
            int degree = _graph.Degree(node);
            if (degree == 0)
                return false;

            if (Count == _people.Length)
                Array.Resize(ref _people, Count * 2);

            ref Pedestrian person = ref _people[Count];
            List<int> route = person.Route ?? new List<int>(16);
            Brain brain = null;
            if (_minds.Count > 0)
            {
                brain = person.Brain ?? new Brain();
                brain.Reset(_minds[_random.Next(_minds.Count)], CityHours, _random);
            }
            int to = _graph.GetNeighbour(node, _random.Next(degree));
            Vector3 a = _graph.GetPosition(node);
            Vector3 b = _graph.GetPosition(to);
            Vector3 direction = Flat(b - a).normalized;

            person = new Pedestrian
            {
                Id = ++_lastId,
                Place = -1,
                Route = route,
                Brain = brain,
                From = node,
                To = to,
                PreferredSpeed = Mathf.Lerp(_minSpeed, _maxSpeed, (float)_random.NextDouble()),
                Lane = Mathf.Lerp(0.15f, 0.95f, (float)_random.NextDouble()),
                Forward = direction
            };

            person.Lateral = LaneOffset(person, UsableHalfWidth(node, to));
            person.Position = Vector3.Lerp(a, b, fraction) + Right(direction) * person.Lateral;
            person.Velocity = direction * person.PreferredSpeed;
            PlanFrom(ref person, to);
            Count++;
            return true;
        }

        private void Move(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            if (person.HasLeft)
                return;
            if (person.Activity != PedestrianActivity.Walking)
            {
                Visit(index, dt);
                return;
            }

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

            float wantedLateral = avoidance.HasBlocker ? offset + avoidance.SideStep : LaneOffset(person, halfWidth);
            wantedLateral = Mathf.Clamp(wantedLateral, -halfWidth, halfWidth);
            person.Lateral = Mathf.MoveTowards(person.Lateral, wantedLateral, SideStepSpeed * dt);

            Vector3 steerPoint = a + along * Mathf.Min(distance + SteerDistance, length + 0.1f) + right * person.Lateral;
            Vector3 direction = Flat(steerPoint - person.Position).normalized;
            float speedLimit = avoidance.SpeedLimit;
            if (person.BlockedTime > SqueezeAfter)
                speedLimit = Mathf.Max(speedLimit, SqueezeSpeed);

            // Slow down for sharp corners instead of turning on the spot.
            float facing = Vector3.Dot(person.Forward, direction);
            Vector3 wanted = direction * Mathf.Min(person.PreferredSpeed * Mathf.Clamp(facing, 0.3f, 1f), speedLimit);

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

            bool stuck = newDistance - distance < 0.2f * dt && avoidance.HasBlocker;
            person.BlockedTime = stuck ? person.BlockedTime + dt : Mathf.Max(0f, person.BlockedTime - dt);

            if (person.BlockedTime > TurnBackAfter)
                TurnBack(ref person);
            else if (newDistance >= length - Mathf.Min(halfWidth, length * 0.4f))
                ReachNode(ref person);
        }

        private Avoidance Avoid(int index, Vector3 along, Vector3 right, float offset, float halfWidth)
        {
            var result = new Avoidance { SpeedLimit = float.MaxValue, NearestAhead = LookAhead };
            ref readonly Pedestrian self = ref _people[index];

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
                        if (person.HasLeft)
                            continue;
                        AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                            person.Position, person.Velocity, _radius, 0.5f, self.PreferredSpeed);
                    }

                    for (int other = _fixedGrid.First(x, z); other >= 0; other = _fixedGrid.Next(other))
                    {
                        if (!_fixedGrid.IsInCell(other, x, z))
                            continue;
                        ref readonly Obstacle obstacle = ref _fixedObstacles[other];
                        AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                            obstacle.Position, Vector3.zero, obstacle.Radius, 1f, self.PreferredSpeed);
                    }
                }
            }

            foreach (Obstacle obstacle in _obstacles)
            {
                AvoidOne(ref result, self.Position, along, right, offset, halfWidth,
                    obstacle.Position, Vector3.zero, obstacle.Radius, 1f, self.PreferredSpeed);
            }

            return result;
        }

        private void AvoidOne(ref Avoidance result, Vector3 position, Vector3 along, Vector3 right, float offset,
            float halfWidth, Vector3 otherPosition, Vector3 otherVelocity, float otherRadius, float pushShare,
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

            float touch = _radius + otherRadius;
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

        private void ReachNode(ref Pedestrian person)
        {
            int node = person.To;
            person.RouteIndex++;

            if (person.RouteIndex >= person.Route.Count)
            {
                Arrive(ref person, node);
                return;
            }

            if (IsWandering(person) && TryThink(ref person, node))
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
            else if (person.Place >= 0)
                StartVisit(ref person);
            else if (person.Brain != null && person.Brain.HasPlan)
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
            if (!place.Type.IsOpen(Hour))
            {
                person.Brain?.Drop();
                ContinueFrom(ref person, place.Node);
                return;
            }

            person.Activity = PedestrianActivity.Waiting;
            person.Timer = 0f;
            place.Arrive(person.Id);
        }

        // Steps to a free place at the edge of the footpath first, out of everyone's way.
        private void StartActionHere(ref Pedestrian person)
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
                if (IsFreeToStand(person.Id, person.Target))
                    break;
            }

            person.Timer = 0f;
            person.Activity = PedestrianActivity.GoingToSpot;
        }

        private bool IsFreeToStand(int id, Vector3 position)
        {
            const float space = 0.7f;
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
                        bool isStaying = person.Activity == PedestrianActivity.GoingToSpot || person.Activity == PedestrianActivity.UsingPlace;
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
                case PedestrianActivity.Waiting:
                    PlaceVisits place = _places[person.Place];
                    if (!place.Type.IsOpen(Hour))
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
                    person.Timer = -PickDuration(person);
                    person.Activity = PedestrianActivity.UsingPlace;
                    break;

                case PedestrianActivity.UsingPlace:
                    person.Velocity = Vector3.zero;
                    person.Forward = Turn(person.Forward, person.Facing, TurnDegreesPerSecond * dt);
                    if (person.Timer >= 0f)
                        FinishVisit(ref person);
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
            Vector3 wanted = direction * Mathf.Min(person.PreferredSpeed, 0.15f + distance * 1.5f);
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
            person.Activity = PedestrianActivity.Walking;
            person.BlockedTime = 0f;
            ContinueFrom(ref person, person.Node);
        }

        private void ForgetPlace(ref Pedestrian person)
        {
            if (person.Place < 0)
                return;
            _places[person.Place].Forget(person.Id);
            person.Place = -1;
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
            int goal = person.IsLeaving ? PickExit(node)
                : person.Brain != null ? PickGoalFor(ref person, node)
                : TryPickPlace(ref person, node) ? _places[person.Place].Node
                : PickDestination(node);
            _graph.TryFindRoute(node, goal, person.Route);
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

        private bool IsUsable(int place) =>
            _places[place].HasRoom && _places[place].Type.IsOpen(Hour) && _graph.AreConnected(_searchNode, _places[place].Node);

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
                if (place.Node == node || !place.HasRoom || !place.Type.IsOpen(Hour) || !_graph.AreConnected(node, place.Node))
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

        private int PickExit(int node)
        {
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
