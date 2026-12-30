using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public enum PedestrianActivity
    {
        Walking,
        Waiting,
        GoingToSpot,
        UsingPlace,
        Working,
        Talking,
        Watching,
        Reacting,
        Accompanying,
        Inside
    }

    public struct Pedestrian
    {
        public Vector3 Position { get; internal set; }
        public Vector3 Forward { get; internal set; }
        public Vector3 Velocity { get; internal set; }
        public float Speed => Velocity.magnitude;
        public bool IsLeaving { get; internal set; }
        public bool HasLeft { get; internal set; }

        public PedestrianActivity Activity { get; internal set; }

        /// <summary>Index of the place this person is going to or using, or -1.</summary>
        public int Place { get; internal set; }

        /// <summary>Who this is. Null for a passer-by without a home or job.</summary>
        public Resident Resident { get; internal set; }

        /// <summary>Needs, goal and plan. Null when no minds are used.</summary>
        public Brain Brain => Resident?.Brain;

        /// <summary>On the way to work or working.</summary>
        public bool IsOnDuty { get; internal set; }

        /// <summary>In a building, so not visible and not in anyone's way.</summary>
        public bool IsInside { get; internal set; }

        public bool IsFleeing { get; internal set; }

        /// <summary>Behind a door, seen or not. Nothing that happens in the street matters there.</summary>
        public bool IsIndoors => IsInside || WayAt >= 0;

        /// <summary>Talking with the player.</summary>
        public bool IsWithPlayer { get; internal set; }

        /// <summary>What this person is doing, in words.</summary>
        public string Describe()
        {
            if (IsFleeing)
                return "Running away!";
            if (IsWithPlayer)
                return "Talking to you";
            if (IsLeaving)
                return "Going home";
            if (Event != null && EventGoal == CrowdBehaviour.TakeShelter)
                return Activity == PedestrianActivity.Reacting ? $"{Event.Source.name}: in shelter" : $"{Event.Source.name}: looking for shelter";
            if (Event != null && EventGoal == CrowdBehaviour.Gather && Activity == PedestrianActivity.Walking)
                return $"{Event.Source.name}: going there";
            if (Event != null && Activity == PedestrianActivity.Reacting)
                return $"{Event.Source.name}: {(Response.Animation.Length > 0 ? Response.Animation : "watching")}";
            if (IsOnDuty && Activity != PedestrianActivity.Working)
                return "Going to work";
            if (Leader != 0 && Activity == PedestrianActivity.Walking)
                return "Walking with a friend";
            string action = Brain != null && Brain.HasPlan ? Brain.Mind.GetActionName(Brain.Plan[Brain.CurrentStep]) : null;
            switch (Activity)
            {
                case PedestrianActivity.Talking: return "Talking";
                case PedestrianActivity.Accompanying: return "With a friend";
                case PedestrianActivity.Watching: return "Watching what is going on";
                case PedestrianActivity.Working: return IsInside ? "Working inside" : "Working";
                case PedestrianActivity.Waiting: return "Waiting in line";
                case PedestrianActivity.Inside: return action != null ? $"Inside: {action}" : "Looking around inside";
                case PedestrianActivity.GoingToSpot: return "Stepping up";
                case PedestrianActivity.UsingPlace: return action ?? "Busy";
                default: return action == null ? "Strolling" : Brain.CurrentAction.Source.WhileWalking ? action : $"On the way: {action}";
            }
        }

        /// <summary>The Crowd Event that this person reacts to, or null.</summary>
        public CrowdEvent CurrentEvent => Event?.Source;

        /// <summary>What this person does about the event, or null.</summary>
        public CrowdEvent.Response Response { get; internal set; }

        internal PedestrianSimulation.InsideStage Stage;
        internal int WayAt;
        internal int Stop;
        internal int LooksLeft;
        internal bool WillPay;
        internal bool HasFinished;
        internal bool IsSpeaking;
        internal Vector3 Before;
        internal double StareUntil;
        internal double NextContact;
        internal double LastBump;
        internal int BumpCount;
        internal Vector3 PlayerPosition;
        internal int WaitsFor;
        internal RunningEvent Event;
        internal RunningEvent PendingEvent;
        internal RunningEvent GuestOf;
        internal CrowdBehaviour EventGoal;
        internal int EventNode;
        internal double EventTime;
        internal double NextEventCheck;
        internal float StaySeconds;
        internal int Leader;
        internal int LeaderIndex;
        internal int Friends;
        internal float FriendSide;
        internal float FriendPace;
        internal float FriendLateral;
        internal Vector3 FriendSpot;
        internal double DoingUntil;
        internal ulong Noticed;
        internal ulong RanFrom;
        internal int ReactionCount;
        internal CrowdEvent.Response LastResponse;
        internal int Shelter;
        internal int ShelterSpot;
        internal Conversation Talk;
        internal double NextMeeting;
        internal double TalkAgainAt;
        internal double ReactAt;
        internal double FleeUntil;
        internal int LastDanger;
        internal Vector3 DangerPosition;
        internal float DangerRadius;
        internal Vector3 Target;
        internal Vector3 Facing;
        internal int Node;
        internal int Id;
        internal float Timer;
        internal List<int> Route;
        internal int RouteIndex;
        internal int From;
        internal int To;
        internal float PreferredSpeed;
        internal float Lane;
        internal float Lateral;
        internal float Line;
        internal float SafeSpeed;
        internal double NextDecision;
        internal float BlockedTime;
    }
}
