using UnityEngine;

namespace OneCity.Npc
{
    // How people get past each other. They look at everybody ahead, guess where each will be when they meet,
    // and drift early towards the freest line. Stopping is the last choice.
    public sealed partial class PedestrianSimulation
    {
        private const float LookAhead = 6f;
        private const float DecideSeconds = 0.12f;
        private const int MaxBlockers = 24;
        private const int MaxLines = 13;
        private const float LineSpacing = 0.3f;
        private const float DriftSpeed = 0.8f;
        private const float PersonalSpace = 0.2f;
        private const float WantOwnLine = 0.12f;
        private const float WantSameLine = 0.3f;
        private const float WantWalkingSide = 0.25f;
        private const float WantFreeLine = 1f;
        private const float SlowDownDistance = 1.5f;
        private const float BrakeDistance = 0.7f;
        private const float CarefulPace = 0.8f;

        private readonly Blocker[] _blockers = new Blocker[MaxBlockers];
        private int _blockerCount;

        // Everything is measured along and across the path that the person walks on.
        private struct Blocker
        {
            public float Ahead;
            public float Lateral;
            public float LateralSpeed;
            public float Speed;
            public float Touch;
            public bool IsThing;
        }

        private Vector3 LookAround(int index, Vector3 along, Vector3 right, float offset, float maxAhead, bool decides)
        {
            ref readonly Pedestrian self = ref _people[index];
            float squeeze = Mathf.Lerp(1f, SqueezedSize, GetSqueeze(self));
            float radius = _radius * squeeze;
            Vector3 push = Vector3.zero;
            _blockerCount = 0;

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
                        Vector3 toOther = person.Position - self.Position;
                        // Shoulder to shoulder in a jam. Without this, a crowded corner could lock up for good.
                        float touch = radius * 2f;
                        if (toOther.sqrMagnitude > touch * touch && (!decides || Vector3.Dot(toOther, along) <= 0f))
                            continue;
                        if (AreFriends(self, person))
                            continue;
                        push += PushFrom(toOther, touch, right) * 0.5f;
                        if (decides)
                            Notice(toOther, person.Velocity, touch, along, right, offset, maxAhead, false);
                    }

                    // Two flower pots with a small gap in the only way through: brushing past them is better than standing there.
                    for (int other = _fixedGrid.First(x, z); other >= 0; other = _fixedGrid.Next(other))
                    {
                        if (!_fixedGrid.IsInCell(other, x, z))
                            continue;
                        ref readonly Obstacle obstacle = ref _fixedObstacles[other];
                        Vector3 toOther = obstacle.Position - self.Position;
                        float touch = radius + obstacle.Radius * squeeze;
                        push += PushFrom(toOther, touch, right);
                        if (decides)
                            Notice(toOther, Vector3.zero, touch, along, right, offset, maxAhead, true);
                    }
                }
            }

            foreach (Obstacle obstacle in _obstacles)
            {
                Vector3 toOther = obstacle.Position - self.Position;
                push += PushFrom(toOther, _radius + obstacle.Radius, right);
                if (decides)
                    Notice(toOther, obstacle.Velocity, _radius + obstacle.Radius, along, right, offset, maxAhead, !obstacle.IsPlayer);
            }
            return push;
        }

        private Vector3 PushFrom(Vector3 toOther, float touch, Vector3 right)
        {
            if (Mathf.Abs(toOther.y) > 2f)
                return Vector3.zero;
            toOther.y = 0f;
            float sqrDistance = toOther.sqrMagnitude;
            if (sqrDistance >= touch * touch)
                return Vector3.zero;
            float distance = Mathf.Sqrt(sqrDistance);
            return (distance > 0.001f ? toOther / -distance : right * _side) * (touch - distance);
        }

        private void Notice(Vector3 toOther, Vector3 velocity, float touch, Vector3 along, Vector3 right, float offset, float maxAhead, bool isThing)
        {
            float ahead = Vector3.Dot(toOther, along);
            if (ahead <= 0f || ahead > maxAhead + touch || Mathf.Abs(toOther.y) > 2f)
                return;

            // With too many people around, the farthest matters least.
            int slot = _blockerCount;
            if (slot == MaxBlockers)
            {
                slot = 0;
                for (int i = 1; i < MaxBlockers; i++)
                {
                    if (_blockers[i].Ahead > _blockers[slot].Ahead)
                        slot = i;
                }
                if (_blockers[slot].Ahead <= ahead)
                    return;
            }
            else
            {
                _blockerCount++;
            }

            _blockers[slot] = new Blocker
            {
                Ahead = ahead,
                Lateral = offset + Vector3.Dot(toOther, right),
                LateralSpeed = Vector3.Dot(velocity, right),
                Speed = Vector3.Dot(velocity, along),
                Touch = touch,
                IsThing = isThing
            };
        }

        // Compares some lines across the footpath and keeps the best one, with the speed that is safe on it.
        private void ChooseLine(ref Pedestrian person, float offset, float halfWidth, float ownLine)
        {
            float pace = Mathf.Max(0.1f, GetPace(person));
            if (_blockerCount == 0)
            {
                person.Line = ownLine;
                person.SafeSpeed = float.MaxValue;
                return;
            }

            float best = float.MaxValue;
            float line = ownLine;
            Consider(ownLine, person.Line, offset, ownLine, pace, ref best, ref line);
            Consider(Mathf.Clamp(person.Line, -halfWidth, halfWidth), person.Line, offset, ownLine, pace, ref best, ref line);
            int count = Mathf.Clamp(Mathf.CeilToInt(halfWidth * 2f / (LineSpacing * BodySize)) + 1, 2, MaxLines);
            for (int i = 0; i < count; i++)
                Consider(Mathf.Lerp(-halfWidth, halfWidth, i / (count - 1f)), person.Line, offset, ownLine, pace, ref best, ref line);

            person.Line = line;
            person.SafeSpeed = FindSafeSpeed(line, offset, pace);
        }

        private void Consider(float line, float current, float offset, float ownLine, float pace, ref float best, ref float bestLine)
        {
            float cost = (Mathf.Abs(line - ownLine) * WantOwnLine + Mathf.Abs(line - current) * WantSameLine) / BodySize;
            for (int i = 0; i < _blockerCount && cost < best; i++)
            {
                ref readonly Blocker blocker = ref _blockers[i];
                if (!TryMeet(blocker, line, offset, pace, out float time, out float apart))
                    continue;
                float urgency = 1f / (0.4f + time);
                float clearance = blocker.Touch + PersonalSpace * BodySize;
                float overlap = clearance - Mathf.Abs(apart);
                if (overlap > 0f)
                    cost += overlap / clearance * urgency * 3f;
                // Also right in front of something, where there is no time left, a free line is worth going to.
                float later = clearance - Mathf.Abs(line - blocker.Lateral);
                if (later > 0f)
                    cost += later / clearance * urgency * WantFreeLine;
                // Both keep to their walking side, so they do not dance in front of each other.
                if (!blocker.IsThing && blocker.Speed < 0f && apart * _side < 0f && -apart * _side < clearance * 1.5f)
                    cost += WantWalkingSide * urgency;
            }
            if (cost >= best)
                return;
            best = cost;
            bestLine = line;
        }

        // Where both will be, side by side, when they get to each other.
        private bool TryMeet(in Blocker blocker, float line, float offset, float pace, out float time, out float apart)
        {
            float closing = pace - blocker.Speed;
            float gap = Mathf.Max(0f, blocker.Ahead - blocker.Touch);
            time = 0f;
            apart = 0f;
            if (closing < 0.05f && gap > 0f)
                return false;
            time = closing < 0.05f ? 0f : gap / closing;
            if (time > 5f)
                return false;
            float own = Mathf.MoveTowards(offset, line, DriftSpeed * BodySize * time);
            // Nobody keeps moving sideways for long.
            float other = blocker.Lateral + blocker.LateralSpeed * Mathf.Min(time, 0.8f);
            apart = own - other;
            return true;
        }

        private float FindSafeSpeed(float line, float offset, float pace)
        {
            float safe = float.MaxValue;
            for (int i = 0; i < _blockerCount; i++)
            {
                ref readonly Blocker blocker = ref _blockers[i];
                if (!TryMeet(blocker, line, offset, pace, out _, out float apart))
                    continue;
                float overlap = blocker.Touch - Mathf.Abs(apart);
                if (overlap <= 0f)
                    continue;
                float gap = Mathf.Max(0f, blocker.Ahead - blocker.Touch);
                float limit = Mathf.Max(0f, blocker.Speed) + gap * SlowDownDistance;
                // Brushing past with a shoulder needs only a little care.
                float share = Mathf.Clamp01(overlap / blocker.Touch * 2f);
                // Farther away there is still time to find a way past, so nobody brakes for it yet.
                float near = blocker.IsThing ? 1f : Mathf.Clamp01(1.6f - gap / (BrakeDistance * BodySize));
                safe = Mathf.Min(safe, Mathf.Lerp(Mathf.Max(limit, pace * CarefulPace), limit, share * near));
            }
            return safe;
        }
    }
}
