using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Someone who talks with the player stands still and looks at the player. Everything else waits.
    public sealed partial class PedestrianSimulation
    {
        private const float StrongNeed = 0.6f;

        internal int FindIndex(int id)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_people[i].Id == id)
                    return i;
            }
            return -1;
        }

        internal bool CanTalkToPlayer(int index)
        {
            ref readonly Pedestrian person = ref _people[index];
            return !person.IsInside && !person.HasLeft && !person.IsFleeing && person.ReactAt <= 0d;
        }

        internal bool IsOnCrossing(int index) => _people[index].Activity == PedestrianActivity.Walking && _graph.IsCrossing(_people[index].From, _people[index].To);

        /// <summary>Call again whenever the player has moved.</summary>
        internal void TalkWithPlayer(int index, Vector3 player, bool isSpeaking)
        {
            ref Pedestrian person = ref _people[index];
            person.StareUntil = 0d;
            person.PlayerPosition = player;
            person.IsSpeaking = isSpeaking;
            if (person.IsWithPlayer)
                return;
            person.IsWithPlayer = true;
            // The friend who leads waits too.
            if (person.Leader != 0 && TryFindLeader(ref person, out int leader))
                _people[leader].WaitsFor = person.Id;
        }

        internal void StopTalkWithPlayer(int index) => LeavePlayer(ref _people[index]);

        private void LeavePlayer(ref Pedestrian person)
        {
            if (!person.IsWithPlayer)
                return;
            person.IsWithPlayer = false;
            person.IsSpeaking = false;
            person.TalkAgainAt = _time + 20d;
            person.BlockedTime = 0f;
            if (person.Activity == PedestrianActivity.Walking)
                KeepLateral(ref person);
        }

        // Returns false if the person moves on, for example to get off the road first.
        private bool StandStill(ref Pedestrian person, float dt)
        {
            if (person.WaitsFor != 0)
            {
                int friend = FindIndex(person.WaitsFor);
                if (friend < 0 || !_people[friend].IsWithPlayer)
                    person.WaitsFor = 0;
                else
                    person.PlayerPosition = _people[friend].PlayerPosition;
            }
            if (!person.IsWithPlayer && person.WaitsFor == 0 && !IsStaring(person))
                return false;
            if (person.Activity != PedestrianActivity.Walking || person.IsFleeing || _graph.IsCrossing(person.From, person.To))
                return false;

            person.Velocity = Vector3.MoveTowards(person.Velocity, Vector3.zero, Acceleration * BodySize * dt);
            person.Position += person.Velocity * dt;
            person.BlockedTime = 0f;
            FacePlayer(ref person, dt);
            return true;
        }

        private static void FacePlayer(ref Pedestrian person, float dt)
        {
            Vector3 toPlayer = Flat(person.PlayerPosition - person.Position);
            if (toPlayer.sqrMagnitude > 0.01f)
                person.Forward = Turn(person.Forward, toPlayer, TurnDegreesPerSecond * dt);
        }

        private bool IsSeated(in Pedestrian person)
        {
            if (person.Place < 0)
                return false;
            if (person.Activity == PedestrianActivity.Inside)
                return person.Stage == InsideStage.AtStop && _places[person.Place].Inside.GetKind(person.Stop) == InsideStopKind.Sit;
            return person.Activity == PedestrianActivity.UsingPlace && _places[person.Place].Type.IsSeat;
        }

        // Standing with the player, hands free.
        private bool IsFacingPlayer(in Pedestrian person) =>
            (person.IsWithPlayer || IsStaring(person)) && person.Speed < 0.1f && !IsSeated(person)
            && person.Activity != PedestrianActivity.Working && person.Activity != PedestrianActivity.Waiting && person.Activity != PedestrianActivity.Talking;

        /// <summary>Collects everything that is true for this person now, in simple words. Speech Lines use them.</summary>
        internal void CollectFacts(int index, HashSet<string> facts)
        {
            facts.Clear();
            ref readonly Pedestrian person = ref _people[index];
            void Add(string fact) => facts.Add(SpeechLines.Simplify(fact));

            Add(Hour < 4f ? "Night" : Hour < 12f ? "Morning" : Hour < 17f ? "Afternoon" : Hour < 21f ? "Evening" : "Night");
            Add(person.Activity.ToString());
            foreach (RunningEvent running in _events)
            {
                if (!running.IsOver && running.Reaches(person.Position, 1.2f))
                    Add(running.Source.name);
            }
            if (person.Event != null)
            {
                Add(person.Event.Source.name);
                Add(person.EventGoal.ToString());
            }
            if (person.IsFleeing || person.ReactAt > 0d)
                Add("Scared");
            if (person.IsLeaving)
                Add("Going Home");
            if (IsOnCrossing(index))
                Add("Crossing");
            if (person.Leader != 0 || person.Friends > 0)
                Add("With Friend");
            if (person.IsOnDuty && person.Activity != PedestrianActivity.Working)
                Add("Going To Work");
            if (IsSeated(person))
                Add("Sitting");
            if (person.Place >= 0)
                Add(_places[person.Place].Type.name.Replace("Place_", ""));
            if (person.Resident == null)
                return;

            Add(person.Resident.IsWoman ? "Woman" : "Man");
            Add(person.Resident.Kind.Replace("Mind_", ""));
            if (person.Resident.HasJob)
                Add("Has Job");
            Brain brain = person.Brain;
            if (brain == null)
                return;
            bool isFine = true;
            for (int i = 0; i < brain.Mind.Needs.Length; i++)
            {
                if (brain.GetNeed(i) < StrongNeed)
                    continue;
                isFine = false;
                Add(brain.Mind.Needs[i].Name);
            }
            if (isFine)
                Add("Fine");
            if (!brain.HasPlan)
                return;
            Add(brain.CurrentAction.Source.name);
            bool isDoing = person.Activity == PedestrianActivity.UsingPlace || person.Activity == PedestrianActivity.Inside || IsDoingWhileWalking(person);
            Add(isDoing ? "Doing" : "On The Way");
        }
    }
}
