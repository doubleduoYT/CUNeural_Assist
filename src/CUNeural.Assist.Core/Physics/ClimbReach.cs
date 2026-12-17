using System.Collections.Generic;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Physics
{
    public struct GrabWindow
    {
        public bool Found;
        public int SampleIndex;
        public float Time;
        public int ClimbableId;
        public float Distance;
    }

    /// <summary>
    /// Geometry of the game's grab rule (docs/phase0-research.md 2.4):
    /// the game picks the single closest climbable by distance to its AABB, then grabs only if the
    /// distance from the body to that climbable's path is below <see cref="GameGrabRadius"/>, the body is
    /// standing, the jump cooldown has expired and that climbable was not grabbed in the last
    /// <see cref="GameRegrabCooldown"/> seconds.
    /// </summary>
    public static class ClimbReach
    {
        public const float GameGrabRadius = 1.0f;
        public const float GameRegrabCooldown = 1.25f;

        public static float DistanceToAabb(Vec2 p, Vec2 min, Vec2 max)
        {
            float cx = MathUtil.Clamp(p.X, min.X, max.X);
            float cy = MathUtil.Clamp(p.Y, min.Y, max.Y);
            return Vec2.Distance(p, new Vec2(cx, cy));
        }

        public static float DistanceToPolyline(Vec2 p, IReadOnlyList<Vec2> path)
        {
            // The game iterates segments only, so a path with fewer than two points is never grabbable.
            if (path == null || path.Count < 2) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 0; i < path.Count - 1; i++)
            {
                float d = DistanceToSegment(p, path[i], path[i + 1]);
                if (d < best) best = d;
            }
            return best;
        }

        public static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = ab.SqrMagnitude;
            if (len2 < 1e-12f) return Vec2.Distance(p, a);
            float t = MathUtil.Clamp01(Vec2.Dot(p - a, ab) / len2);
            return Vec2.Distance(p, a + ab * t);
        }

        /// <summary>The climbable the game would consider at <paramref name="p"/> (closest AABB), or null.</summary>
        public static ClimbableInfo GameCandidate(Vec2 p, IReadOnlyList<ClimbableInfo> climbables)
        {
            ClimbableInfo best = null;
            float bestD = float.PositiveInfinity;
            if (climbables == null) return null;
            foreach (var c in climbables)
            {
                float d = DistanceToAabb(p, c.BoundsMin, c.BoundsMax);
                if (d < bestD)
                {
                    bestD = d;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>
        /// Would holding "up" at position <paramref name="p"/> grab something, given the snapshot's gates?
        /// <paramref name="extraTime"/> ages the re-grab timers (for predicted future samples).
        /// </summary>
        public static bool CanGrabAt(Vec2 p, IReadOnlyList<ClimbableInfo> climbables, float extraTime, out ClimbableInfo target, out float distance)
        {
            target = GameCandidate(p, climbables);
            distance = float.PositiveInfinity;
            if (target == null) return false;
            if (target.SecondsSinceLastGrab + extraTime <= GameRegrabCooldown) return false;
            distance = DistanceToPolyline(p, target.Path);
            return distance < GameGrabRadius;
        }

        /// <summary>
        /// First predicted sample at which the game's grab rule would succeed, using a safety margin
        /// (grab radius shrunk by <paramref name="margin"/>) to absorb prediction error.
        /// Body-state gates (standing, jump cooldown) are the caller's responsibility.
        /// </summary>
        public static GrabWindow FirstGrab(IReadOnlyList<TrajectorySample> trajectory, IReadOnlyList<ClimbableInfo> climbables, float margin = 0.15f)
        {
            var w = new GrabWindow { SampleIndex = -1, Time = float.NaN, Distance = float.PositiveInfinity };
            if (trajectory == null) return w;
            for (int i = 0; i < trajectory.Count; i++)
            {
                var s = trajectory[i];
                if (CanGrabAt(s.Position, climbables, s.Time, out var c, out float d) && d < GameGrabRadius - margin)
                {
                    w.Found = true;
                    w.SampleIndex = i;
                    w.Time = s.Time;
                    w.ClimbableId = c.Id;
                    w.Distance = d;
                    return w;
                }
            }
            return w;
        }
    }
}
