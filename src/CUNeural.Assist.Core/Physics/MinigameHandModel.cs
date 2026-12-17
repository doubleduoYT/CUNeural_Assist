using CUNeural.Assist.Core.Math;

namespace CUNeural.Assist.Core.Physics
{
    /// <summary>
    /// Independent re-implementation of the minigame hand dynamics described in
    /// docs/phase0-research.md 2.3 (identical in official 1.0.1 and the mobile port):
    /// <code>
    /// k = 0.25·c, a = (4 + 0.3·STR)·c   (c = consciousness / 100), dt = 1/60
    /// v ← lerp(v, clampMag((target − hand)·k, 75), a·dt)
    /// v ← lerp(v, 0, 1.5·dt)
    /// hand ← clamp(hand + v·dt·120, ±524)   (velocity component zeroed when clamped)
    /// </code>
    /// The target is the pointer mapped into window units plus a tremor offset that this model does
    /// not reproduce (the assist must not read the game's noise generator; see the design decision
    /// in the research notes). Simulated runs of this model are <c>mock</c> data.
    /// </summary>
    public sealed class MinigameHandModel
    {
        public const float WindowHalfSize = 524f;
        public const float PhysicsRate = 60f;
        public const float MaxStep = 75f;

        public Vec2 Position;
        public Vec2 Velocity;

        /// <summary>Body.consciousness (0..100).</summary>
        public float Consciousness = 100f;
        /// <summary>Strength skill on the game's 0..10 scale (skills.STRFrom10).</summary>
        public float StrengthFrom10;

        public float Gain => 0.25f * Consciousness * 0.01f;
        public float Response => (4f + StrengthFrom10 * 0.3f) * Consciousness * 0.01f;

        public static Vec2 ClampToWindow(Vec2 v)
        {
            if (!v.IsFinite) return Vec2.Zero;
            return new Vec2(MathUtil.Clamp(v.X, -WindowHalfSize, WindowHalfSize), MathUtil.Clamp(v.Y, -WindowHalfSize, WindowHalfSize));
        }

        /// <summary>Advance one 1/60 s physics step towards <paramref name="target"/> (window units).</summary>
        public void Step(Vec2 target)
        {
            const float dt = 1f / PhysicsRate;
            Constrain();
            target = ClampToWindow(target);
            var desired = Vec2.ClampMagnitude((target - Position) * Gain, MaxStep);
            Velocity = Vec2.Lerp(Velocity, desired, Response * dt);
            Velocity = Vec2.Lerp(Velocity, Vec2.Zero, dt * 1.5f);
            Position = Position + Velocity * (dt * 120f);
            Constrain();
        }

        private void Constrain()
        {
            if (!Position.IsFinite)
            {
                Position = Vec2.Zero;
                Velocity = Vec2.Zero;
                return;
            }
            var c = ClampToWindow(Position);
            float vx = c.X != Position.X ? 0f : Velocity.X;
            float vy = c.Y != Position.Y ? 0f : Velocity.Y;
            Velocity = new Vec2(vx, vy);
            Position = c;
        }

        /// <summary>Screen pixels → window units, as the game maps the pointer.</summary>
        public static Vec2 ScreenToWindow(Vec2 screen, Vec2 windowCenterScreen, float uiScale)
        {
            float s = uiScale > 0.001f ? uiScale : 0.001f;
            return (screen - windowCenterScreen) / s;
        }

        /// <summary>Window units → screen pixels (inverse of <see cref="ScreenToWindow"/>).</summary>
        public static Vec2 WindowToScreen(Vec2 window, Vec2 windowCenterScreen, float uiScale)
        {
            float s = uiScale > 0.001f ? uiScale : 0.001f;
            return windowCenterScreen + window * s;
        }
    }
}
