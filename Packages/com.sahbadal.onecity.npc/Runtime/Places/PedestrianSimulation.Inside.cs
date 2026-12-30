using UnityEngine;

namespace OneCity.Npc
{
    // People who go into a shop. Without a Place Inside they are out of sight for a while, otherwise they walk around in there.
    public sealed partial class PedestrianSimulation
    {
        private const float InsidePace = 0.75f;
        private const float WayPointReach = 0.4f;
        private const int MaxLooks = 3;
        private const float PayChance = 0.4f;
        private const float SitChance = 0.8f;
        private const float MinPaySeconds = 3f;
        private const float MaxPaySeconds = 7f;

        internal enum InsideStage
        {
            ToDoor,
            OutOfSight,
            ToStop,
            InLine,
            AtStop,
            ToExit
        }

        // Who buys something goes in. Of the others some only look through the window.
        private bool WantsInside(in Pedestrian person, PlaceVisits place)
        {
            if (!place.HasRoomInside)
                return false;
            return IsBuying(person) || _random.NextDouble() < place.Type.InsideShare;
        }

        private static bool IsBuying(in Pedestrian person) =>
            person.Brain != null && person.Brain.HasPlan && person.Brain.CurrentAction.Source.UsesUp.Count > 0;

        private void GoInside(ref Pedestrian person, PlaceVisits place)
        {
            place.Enter(person.Id);
            person.WillPay = IsBuying(person) || _random.NextDouble() < PayChance;
            person.LooksLeft = _random.Next(1, MaxLooks + 1);
            StartInside(ref person, place);
        }

        private static void StartInside(ref Pedestrian person, PlaceVisits place)
        {
            person.Activity = PedestrianActivity.Inside;
            person.Stage = InsideStage.ToDoor;
            person.Stop = -1;
            person.WayAt = -1;
            person.Timer = 0f;
            person.Target = place.Door;
        }

        private void VisitInside(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            PlaceVisits place = _places[person.Place];
            if (person.IsWithPlayer && person.Stage != InsideStage.OutOfSight)
            {
                person.Velocity = Vector3.zero;
                if (!IsSeated(person))
                    FacePlayer(ref person, dt);
                return;
            }

            InsideVisits inside = place.Inside;
            switch (person.Stage)
            {
                case InsideStage.ToDoor:
                    if (!MoveTo(index, place.Door, -place.WorkerForward, dt) && person.Timer < GiveUpWalkingAfter)
                        break;
                    if (inside != null)
                    {
                        person.WayAt = 0;
                        PickNextStop(ref person, place);
                        break;
                    }
                    person.Stage = InsideStage.OutOfSight;
                    person.IsInside = true;
                    person.Velocity = Vector3.zero;
                    bool hasOwnTime = person.Brain != null && person.Brain.HasPlan && person.Brain.CurrentAction.Source.HasOwnTime;
                    person.Timer = -(hasOwnTime ? PickDuration(person)
                        : Mathf.Lerp(place.Type.MinInsideSeconds, place.Type.MaxInsideSeconds, (float)_random.NextDouble()));
                    break;

                case InsideStage.OutOfSight:
                    if (person.Timer < 0f)
                        break;
                    person.IsInside = false;
                    person.Forward = place.WorkerForward;
                    FinishVisit(ref person);
                    break;

                case InsideStage.ToStop:
                    if (!WalkWay(index, inside, inside.GetNearestWay(person.Stop), dt))
                        break;
                    if (!MoveTo(index, inside.GetPosition(person.Stop), inside.GetForward(person.Stop), dt) && person.Timer < GiveUpWalkingAfter)
                        break;
                    if (person.IsOnDuty)
                    {
                        PutAtWorkStop(ref person, inside, person.Stop);
                        StartWork(ref person, place);
                        break;
                    }
                    person.Stage = InsideStage.AtStop;
                    person.Timer = -Mathf.Lerp(place.Type.MinSeconds, place.Type.MaxSeconds, (float)_random.NextDouble())
                        * (inside.GetKind(person.Stop) == InsideStopKind.Sit ? 2.5f : 1f);
                    break;

                case InsideStage.InLine:
                    if (!WalkWay(index, inside, inside.GetNearestWay(person.Stop), dt))
                        break;
                    int position = inside.GetLinePosition(person.Stop, person.Id);
                    bool isThere = MoveTo(index, inside.GetLineSpot(person.Stop, position), inside.GetForward(person.Stop), dt);
                    if (position > 0 || !isThere)
                        break;
                    person.Stage = InsideStage.AtStop;
                    person.Timer = -Mathf.Lerp(MinPaySeconds, MaxPaySeconds, (float)_random.NextDouble());
                    break;

                case InsideStage.AtStop:
                    person.Velocity = Vector3.zero;
                    person.Forward = Turn(person.Forward, inside.GetForward(person.Stop), TurnDegreesPerSecond * dt);
                    if (person.Timer >= 0f)
                        PickNextStop(ref person, place);
                    break;

                case InsideStage.ToExit:
                    if (!WalkWay(index, inside, 0, dt))
                        break;
                    person.WayAt = -1;
                    if (person.IsLeaving || person.IsOnDuty)
                        EndVisit(ref person);
                    else
                        FinishVisit(ref person);
                    break;
            }
        }

        // Shelves first, then the counter, then perhaps a chair.
        private void PickNextStop(ref Pedestrian person, PlaceVisits place)
        {
            InsideVisits inside = place.Inside;
            int last = person.Stop;
            bool hasPaid = last >= 0 && inside.GetKind(last) == InsideStopKind.Pay;
            inside.Forget(person.Id);
            person.Timer = 0f;
            if (person.IsOnDuty)
            {
                // Someone else may have been faster.
                person.Stop = Mathf.Max(inside.FindWorkStop(place.WorkersPresent), inside.FindWorkStop(0));
                person.Stage = InsideStage.ToStop;
                return;
            }

            person.Stage = InsideStage.ToStop;
            bool isOpen = place.IsOpen(Hour);
            if (isOpen && person.LooksLeft-- > 0 && (person.Stop = inside.Take(InsideStopKind.Look, person.Id, last, _random)) >= 0)
                return;
            person.LooksLeft = 0;
            if (isOpen && person.WillPay && (person.Stop = inside.JoinLine(person.Id)) >= 0)
            {
                person.WillPay = false;
                person.Stage = InsideStage.InLine;
                return;
            }
            if (isOpen && hasPaid && _random.NextDouble() < SitChance && (person.Stop = inside.Take(InsideStopKind.Sit, person.Id, last, _random)) >= 0)
                return;

            // From the counter on, what was bought is in the hand.
            if (hasPaid && person.Brain != null && person.Brain.HasPlan)
                person.Brain.CompleteStep();
            person.HasFinished = hasPaid;
            person.Stop = -1;
            person.Stage = InsideStage.ToExit;
        }

        // Walks from point to point without stopping. Returns true once at the wanted point.
        private bool WalkWay(int index, InsideVisits inside, int goal, float dt)
        {
            ref Pedestrian person = ref _people[index];
            if (person.WayAt == goal)
                return true;

            int next = person.WayAt + (goal > person.WayAt ? 1 : -1);
            Vector3 target = inside.GetWay(next);
            Vector3 toTarget = Flat(target - person.Position);
            float distance = toTarget.magnitude;
            if (distance < WayPointReach * BodySize || person.Timer > GiveUpWalkingAfter)
            {
                person.WayAt = next;
                person.Timer = 0f;
                return next == goal;
            }

            Vector3 wanted = toTarget / distance * (GetPace(person) * InsidePace);
            if (person.Timer < GiveWaySeconds)
                wanted += Vector3.ClampMagnitude(FindPush(index) * PushStrength, MaxPushSpeed * BodySize * 0.5f);
            Vector3 position = person.Position + Accelerate(ref person, wanted, dt);
            position.y = Mathf.Lerp(person.Position.y, target.y, Mathf.Min(1f, person.Speed * dt / distance));
            person.Position = position;
            return false;
        }

        // Nobody walks through a wall: whoever is deep inside goes to the door first. Returns false for all others.
        private bool GoToExit(ref Pedestrian person)
        {
            if (person.WayAt < 0 || person.Place < 0)
                return false;
            PlaceVisits place = _places[person.Place];
            if (person.Activity == PedestrianActivity.Working)
                place.EndWork();
            place.Inside.Forget(person.Id);
            person.Activity = PedestrianActivity.Inside;
            person.Stage = InsideStage.ToExit;
            person.Stop = -1;
            person.Timer = 0f;
            return true;
        }

        private string GetInsideAnimation(in Pedestrian person, out bool isSitting)
        {
            isSitting = IsSeated(person);
            return person.Stage == InsideStage.AtStop ? _places[person.Place].Inside.GetAnimation(person.Stop) : "";
        }
    }
}
