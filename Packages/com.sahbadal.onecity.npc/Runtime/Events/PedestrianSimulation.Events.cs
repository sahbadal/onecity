using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public sealed partial class PedestrianSimulation
    {
        private const int MaxEvents = 64;
        private const float EventCheckSeconds = 0.3f;
        private const float ComeBackSeconds = 5f;
        private const float GatherDistance = 16f;
        private const int PeoplePerGatherNode = 6;
        private const float MaxShelterDistance = 150f;
        // People run at least this far from an event in the whole city.
        private const float RunFromEverywhere = 30f;

        private readonly List<RunningEvent> _events = new List<RunningEvent>();

        /// <summary>How many people should be out because of the events now. 1 is a normal day.</summary>
        public float EventCrowd
        {
            get
            {
                float crowd = 1f;
                foreach (RunningEvent running in _events)
                {
                    if (running.Source.IsEverywhere)
                        crowd *= running.Source.Crowd;
                }
                return crowd;
            }
        }

        /// <summary>How many more people should be out because of the events now.</summary>
        internal int ExtraPeople
        {
            get
            {
                int extra = 0;
                foreach (RunningEvent running in _events)
                    extra += running.Source.ExtraPeople;
                return extra;
            }
        }

        /// <summary>An event that still waits for people who come only for it, or null.</summary>
        internal RunningEvent FindEventWithoutGuests() => _events.Find(running => running.Guests < running.Source.ExtraPeople);

        /// <summary>This person has come out for the event and goes straight to it.</summary>
        internal void Invite(int index, RunningEvent running)
        {
            ref Pedestrian person = ref _people[index];
            person.GuestOf = running;
            running.Guests++;
            person.Noticed |= running.Bit;
            person.PendingEvent = running;
            person.EventTime = _time;
        }

        /// <summary>How popular the local events make this point. 1 = as always.</summary>
        internal float GetEventCrowd(Vector3 position)
        {
            float crowd = 1f;
            foreach (RunningEvent running in _events)
            {
                if (!running.Source.IsEverywhere && running.Reaches(position, 1f))
                    crowd *= running.Source.Crowd;
            }
            return crowd;
        }

        /// <param name="seconds">0 = until it is stopped.</param>
        internal RunningEvent StartEvent(CrowdEvent source, Vector3 position, float seconds)
        {
            int slot = 0;
            while (slot < MaxEvents && _events.Exists(running => running.Slot == slot))
                slot++;
            if (slot == MaxEvents)
                return null;

            var started = new RunningEvent(source, position, _time, seconds > 0f ? _time + seconds : double.MaxValue, slot);
            FindGatherNodes(started);
            _events.Add(started);
            return started;
        }

        internal void StopEvent(RunningEvent running)
        {
            if (running == null || running.IsOver)
                return;
            running.IsOver = true;
            _events.Remove(running);
            for (int i = 0; i < Count; i++)
            {
                _people[i].Noticed &= ~running.Bit;
                _people[i].RanFrom &= ~running.Bit;
                if (_people[i].GuestOf == running)
                    _people[i].GuestOf = null;
                if (_people[i].Event == running)
                    _people[i].EventTime = _time + _random.NextDouble() * ComeBackSeconds;
            }
        }

        private void EndOldEvents()
        {
            for (int i = _events.Count - 1; i >= 0; i--)
            {
                if (_time >= _events[i].EndTime)
                    StopEvent(_events[i]);
            }
        }

        private void FindGatherNodes(RunningEvent running)
        {
            // A larger crowd needs a larger circle.
            float reach = GatherDistance + Mathf.Sqrt(running.Source.ExtraPeople) * 1.5f;
            if (!running.Source.IsEverywhere)
                reach = Mathf.Min(reach, running.Source.Radius);
            for (int node = 0; node < _graph.NodeCount; node++)
            {
                if (Vector3.Distance(_graph.GetPosition(node), running.Position) <= reach && FindFootpathFrom(node) >= 0)
                    running.Nodes.Add(node);
            }
            running.RoomLeft = running.Nodes.Count == 0 ? 0 : Mathf.Max(running.Nodes.Count * PeoplePerGatherNode, running.Source.ExtraPeople);
        }

        // A neighbour that is not on the other side of the road, or -1.
        private int FindFootpathFrom(int node)
        {
            for (int i = 0; i < _graph.Degree(node); i++)
            {
                int neighbour = _graph.GetNeighbour(node, i);
                if (!_graph.IsCrossing(node, neighbour))
                    return neighbour;
            }
            return -1;
        }

        private void NoticeEvents(int index)
        {
            ref Pedestrian person = ref _people[index];
            if (person.HasLeft || person.IsFleeing || person.ReactAt > 0d || person.Activity == PedestrianActivity.Watching)
                return;
            if (person.Event == null && person.PendingEvent == null && _events.Count == 0)
                return;

            if (person.Event != null && person.Event.IsOver)
            {
                if (_time >= person.EventTime)
                    FinishEvent(ref person);
                return;
            }

            if (person.PendingEvent != null)
            {
                RespondWhenReady(index);
                return;
            }

            if (person.IsIndoors || _time < person.NextEventCheck)
                return;
            person.NextEventCheck = _time + EventCheckSeconds;

            RunningEvent found = null;
            int importance = person.Event?.Source.Importance ?? -1;
            foreach (RunningEvent running in _events)
            {
                if (running.Source.Importance <= importance || (person.Noticed & running.Bit) != 0)
                    continue;
                // Someone who ran away reacts again only when coming close.
                if (!running.Reaches(person.Position, (person.RanFrom & running.Bit) != 0 ? 0.6f : 1f))
                    continue;
                found = running;
                importance = running.Source.Importance;
            }
            if (found == null)
                return;

            person.Noticed |= found.Bit;
            person.PendingEvent = found;
            person.EventTime = _time + PickReactionTime(found, person.Position);
        }

        private double PickReactionTime(RunningEvent running, Vector3 position)
        {
            float seconds = running.Source.ReactionSeconds;
            // Whoever comes later already knows, for example that it rains.
            if (_time > running.StartTime + seconds)
                return 0.1d;
            float chance = (float)_random.NextDouble();
            float share = running.Source.IsEverywhere ? chance : Vector3.Distance(position, running.Position) / running.Source.Radius * 0.6f + chance * 0.4f;
            return 0.1d + share * seconds;
        }

        private void RespondWhenReady(int index)
        {
            ref Pedestrian person = ref _people[index];
            if (_time < person.EventTime)
                return;

            RunningEvent running = person.PendingEvent;
            if (running.IsOver || person.IsIndoors)
            {
                person.Noticed &= ~running.Bit;
                person.PendingEvent = null;
                return;
            }
            // Nobody stops in the middle of the road.
            if (person.Activity == PedestrianActivity.Walking && _graph.IsCrossing(person.From, person.To))
                return;

            person.PendingEvent = null;
            CrowdEvent.Response response = person.GuestOf == running ? running.PickGuestResponse(_random) : running.PickResponse(_random);
            if (response != null)
                Respond(index, running, response);
        }

        private void Respond(int index, RunningEvent running, CrowdEvent.Response response)
        {
            ref Pedestrian person = ref _people[index];
            CrowdBehaviour behaviour = response.Behaviour;
            bool isFrightened = behaviour == CrowdBehaviour.RunAway || behaviour == CrowdBehaviour.StopHere;
            if (person.Activity == PedestrianActivity.Working && !isFrightened)
            {
                // Asks again later, because the work day may end first.
                person.Noticed &= ~running.Bit;
                return;
            }
            // Duty and the way home go on, but with the umbrella and the hurry.
            if ((person.IsOnDuty || person.IsLeaving) && !isFrightened)
                behaviour = CrowdBehaviour.CarryOn;

            LetGoOfEvent(ref person);
            person.Response = response;
            person.LastResponse = response;
            person.ReactionCount++;
            if (!running.Source.AllowsTalking || behaviour != CrowdBehaviour.CarryOn)
                StopTalking(ref person);
            // Friends go through the rain together, but in danger everybody acts alone.
            if (behaviour != CrowdBehaviour.CarryOn)
                LeaveFriends(ref person);

            switch (behaviour)
            {
                case CrowdBehaviour.RunAway:
                    person.RanFrom |= running.Bit;
                    person.Noticed &= ~running.Bit;
                    person.Response = null;
                    person.DangerPosition = running.Position;
                    person.DangerRadius = running.Source.IsEverywhere ? RunFromEverywhere : running.Source.Radius;
                    Flee(ref person);
                    return;

                case CrowdBehaviour.GoHome:
                    person.Event = running;
                    person.EventGoal = CrowdBehaviour.CarryOn;
                    Leave(index, false);
                    return;

                case CrowdBehaviour.StopHere:
                    person.Event = running;
                    person.EventGoal = behaviour;
                    StopForEvent(ref person, person.Activity == PedestrianActivity.Walking);
                    return;

                case CrowdBehaviour.TakeShelter:
                    if (TryReserveShelter(ref person))
                    {
                        GoFor(ref person, running, behaviour, _places[person.Shelter].Node);
                        return;
                    }
                    break;

                case CrowdBehaviour.Gather:
                    if (running.RoomLeft > 0 && TryPickGatherNode(person, running, out int node))
                    {
                        running.RoomLeft--;
                        GoFor(ref person, running, behaviour, node);
                        return;
                    }
                    break;
            }

            person.Event = running;
            person.EventGoal = CrowdBehaviour.CarryOn;
        }

        private void GoFor(ref Pedestrian person, RunningEvent running, CrowdBehaviour goal, int node)
        {
            person.Event = running;
            person.EventGoal = goal;
            person.EventNode = node;
            person.Brain?.Drop();
            bool wasWalking = person.Activity == PedestrianActivity.Walking;
            ForgetPlace(ref person);
            if (!wasWalking)
            {
                WalkOn(ref person);
                return;
            }

            Vector3 target = _graph.GetPosition(node);
            if (Vector3.Distance(_graph.GetPosition(person.From), target) < Vector3.Distance(_graph.GetPosition(person.To), target))
                TurnBack(ref person);
            else
                PlanFrom(ref person, person.To);
        }

        private static bool IsGoingForEvent(in Pedestrian person) =>
            person.Event != null && !person.IsLeaving
            && (person.EventGoal == CrowdBehaviour.TakeShelter || person.EventGoal == CrowdBehaviour.Gather);

        // At the end of the way to a shelter or to the middle of the event.
        private void ArriveForEvent(ref Pedestrian person, int node)
        {
            if (person.EventGoal == CrowdBehaviour.TakeShelter)
            {
                PlaceVisits place = _places[person.Shelter];
                person.Target = place.GetShelterSpot(person.ShelterSpot);
                person.Facing = -place.SpotForward;
                person.Timer = 0f;
                person.Activity = PedestrianActivity.Reacting;
                return;
            }

            if (_graph.IsCrossing(person.From, person.To))
            {
                person.From = node;
                person.To = FindFootpathFrom(node);
            }
            StopForEvent(ref person, true);
        }

        private void StopForEvent(ref Pedestrian person, bool stepAside)
        {
            person.Brain?.Drop();
            ForgetPlace(ref person);
            if (stepAside)
                FindSpotAtEdge(ref person);
            else
                person.Target = person.Position;

            Vector3 toEvent = Flat(person.Event.Position - person.Target);
            if (!person.Event.Source.IsEverywhere && toEvent.sqrMagnitude > 0.01f)
                person.Facing = toEvent.normalized;
            else if (!stepAside)
                person.Facing = person.Forward;

            CrowdEvent.Response response = person.Response;
            float seconds = Mathf.Lerp(Mathf.Min(response.MinSeconds, response.MaxSeconds), response.MaxSeconds, (float)_random.NextDouble());
            person.Timer = 0f;
            person.StaySeconds = seconds > 0f ? seconds : float.MaxValue;
            person.Activity = PedestrianActivity.Reacting;
        }

        private void KeepReacting(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            if (person.IsInside)
                return;

            bool isThere = MoveTo(index, person.Target, person.Facing, dt) || person.Timer > GiveUpWalkingAfter;
            if (person.EventGoal == CrowdBehaviour.TakeShelter)
            {
                if (isThere && _places[person.Shelter].Type.Shelter == ShelterKind.GoInside)
                {
                    person.Velocity = Vector3.zero;
                    person.IsInside = true;
                }
                return;
            }

            if (person.Timer >= person.StaySeconds)
                FinishEvent(ref person);
        }

        private bool TryReserveShelter(ref Pedestrian person)
        {
            int best = -1;
            float bestDistance = MaxShelterDistance;
            for (int i = 0; i < _places.Length; i++)
            {
                PlaceVisits place = _places[i];
                if (!place.HasShelter || (place.Type.Shelter == ShelterKind.GoInside && !place.IsOpen(Hour)))
                    continue;
                float distance = Vector3.Distance(person.Position, _graph.GetPosition(place.Node));
                if (distance >= bestDistance || !_graph.AreConnected(person.To, place.Node))
                    continue;
                best = i;
                bestDistance = distance;
            }

            person.Shelter = best;
            if (best >= 0)
                person.ShelterSpot = _places[best].TakeShelter(person.Id);
            return best >= 0;
        }

        private bool TryPickGatherNode(in Pedestrian person, RunningEvent running, out int node)
        {
            node = -1;
            for (int attempt = 0; attempt < PickAttempts && running.Nodes.Count > 0; attempt++)
            {
                node = running.Nodes[_random.Next(running.Nodes.Count)];
                if (_graph.AreConnected(person.To, node))
                    return true;
            }
            return false;
        }

        // Back to normal life.
        private void FinishEvent(ref Pedestrian person)
        {
            bool wasGoing = IsGoingForEvent(person);
            ReleaseEvent(ref person);
            if (person.Activity == PedestrianActivity.Reacting)
                WalkOn(ref person);
            else if (wasGoing && person.Activity == PedestrianActivity.Walking)
                PlanFrom(ref person, person.To);
        }

        // For something more important. The event may be noticed again afterwards.
        private void LetGoOfEvent(ref Pedestrian person)
        {
            if (person.PendingEvent != null)
                person.Noticed &= ~person.PendingEvent.Bit;
            person.PendingEvent = null;
            if (person.Event == null)
                return;
            if (!person.Event.IsOver)
                person.Noticed &= ~person.Event.Bit;
            ReleaseEvent(ref person);
            if (person.Activity != PedestrianActivity.Reacting)
                return;
            person.Activity = PedestrianActivity.Walking;
            person.BlockedTime = 0f;
            KeepLateral(ref person);
        }

        private void ReleaseEvent(ref Pedestrian person)
        {
            if (person.Event == null)
                return;
            if (person.EventGoal == CrowdBehaviour.TakeShelter)
            {
                _places[person.Shelter].LeaveShelter(person.Id);
                if (person.Activity == PedestrianActivity.Reacting)
                    person.IsInside = false;
            }
            if (person.EventGoal == CrowdBehaviour.Gather)
                person.Event.RoomLeft++;
            person.Event = null;
            person.Response = null;
            person.EventGoal = CrowdBehaviour.CarryOn;
        }
    }
}
