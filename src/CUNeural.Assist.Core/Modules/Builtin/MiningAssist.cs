using System;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;

namespace CUNeural.Assist.Core.Modules.Builtin
{
    public sealed class MiningAssist : AssistModule
    {
        public override string Id => "mining_assist";
        public override InputPriority Priority => InputPriority.Physical;
        private string tool;
        private float previousCooldown, previousSpeed;
        private double until, pendingUntil;
        private float pendingKick;
        private float brakeScale = 1;
        private int lastBrake;
        private bool previousTerrain;
        private int direction;
        private Vec2 pointer;
        public override string Status => direction == 0 ? "idle" : "braking";

        public static float RecoilX(string id, Vec2 aim, float mass, float multiplier)
        {
            float impulse = id == "woodpickaxe" ? 280 :
                id == "pickaxe" || id == "titaniumpickaxe" ? 300 : float.NaN;
            if (!aim.IsFinite || aim.SqrMagnitude < 1e-6f || !(mass > 0) || !(multiplier > 0))
                return float.NaN;
            return -aim.Normalized.X * impulse * multiplier / mass;
        }

        public override void OnSuspended()
        {
            direction = 0;
            tool = null;
            pendingKick = 0;
            previousTerrain = false;
            lastBrake = 0; brakeScale = 1;
        }

        public override void Tick(GameSnapshot s, ModuleContext ctx)
        {
            // Use the observed swing multiplier when available. Velocity governs braking.
            float recoil = RecoilX(s.ActiveItem.Id, s.AimWorld - s.SwingOrigin, s.Mass, s.SwingMultiplier);
            if (s.ReversedControls || !s.Grounded || !s.Standing || !s.Conscious || s.Climbing || s.GameplayUiOpen ||
                s.Minigame.Active || !s.ActiveItem.Present || !MathUtil.IsFinite(recoil) ||
                !MathUtil.IsFinite(s.AttackCooldown) || !s.Velocity.IsFinite ||
                !s.PointerScreen.IsFinite || !(s.MoveForce > 0) || !(s.FixedDeltaTime > 0) ||
                !ctx.IsPlayerLocked(InputChannel.Use))
            { OnSuspended(); return; }
            foreach (var channel in InputChannels.All)
                if (channel != InputChannel.Use && ctx.IsPlayerLocked(channel))
                { OnSuspended(); return; }

            float vx = s.Velocity.X;
            if (tool != s.ActiveItem.Id) OnSuspended();
            else if (previousTerrain && s.AttackCooldown > previousCooldown && Math.Abs(previousSpeed) < 0.4f)
            {
                pendingKick = recoil;
                pendingUntil = ctx.Now + 0.09;
            }
            // An attack can be observed one update before physics integrates its impulse.
            if (pendingKick != 0 && ctx.Now <= pendingUntil && Math.Abs(pendingKick) > 0.4f &&
                (vx - previousSpeed) * Math.Sign(pendingKick) > 0.4f)
            {
                direction = -Math.Sign(pendingKick);
                pendingKick = 0;
                until = ctx.Now + 0.18 * ctx.Strength;
            }
            previousTerrain = s.TerrainStrike;
            tool = s.ActiveItem.Id;
            previousCooldown = s.AttackCooldown;

            // Release before one more force step could reverse motion. Never chase position.
            float step = s.MoveForce / s.Mass * s.FixedDeltaTime;
            if (lastBrake != 0 && step > 0 && vx != previousSpeed)
            {
                float response = (vx - previousSpeed) * lastBrake / step;
                if (response > 0) brakeScale += 0.25f * (Math.Min(3, response) - brakeScale);
            }
            lastBrake = 0;
            float stop = Math.Max(0.2f, step * Math.Max(1,brakeScale));
            previousSpeed = vx;
            if (direction == 0 || ctx.Now >= until || -vx * direction <= stop ||
                recoil * direction >= 0)
                direction = 0;
            else
            {
                lastBrake = direction;
                ctx.Axis(InputChannel.MoveX, direction, "pickaxe recoil");
                if (Vec2.Distance(pointer, s.PointerScreen) > 2 && pointer.X > 0 && pointer.Y > 0 &&
                    pointer.X < s.ScreenWidth && pointer.Y < s.ScreenHeight)
                    ctx.Pointer(pointer, "restore mining aim");
                return;
            }
            pointer = s.PointerScreen;
        }
    }
}
