using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.Physics;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Modules.Builtin
{
    /// Request a grab only while the nearest climbable is already within reach.
    /// The host must supply a known jump cooldown and register this module explicitly.
    public sealed class FallAssist : AssistModule
    {
        public override string Id => "fall_assist";
        public override InputPriority Priority => InputPriority.Survival;

        public override void Tick(GameSnapshot s, ModuleContext ctx)
        {
            if (!s.Standing || s.Grounded || s.Climbing || s.Minigame.Active ||
                !s.Position.IsFinite || !s.Velocity.IsFinite || s.Velocity.Y >= 0 ||
                !MathUtil.IsFinite(s.JumpCooldown) || s.JumpCooldown > 0 ||
                ctx.IsPlayerLocked(InputChannel.Jump) || ctx.IsPlayerLocked(InputChannel.MoveY))
                return;

            // Current vertical speed is a proxy for impact on a flat surface.
            var risk = FallRiskModel.Assess(-s.Velocity.Y, s.JumpSpeed);
            if (!risk.Known || risk.Tier == FallTier.None) return;

            if (ClimbReach.CanGrabAt(s.Position, s.Climbables, 0f, out var target, out float distance)
                && target.SecondsSinceLastGrab > ClimbReach.GameRegrabCooldown
                && distance < ClimbReach.GameGrabRadius - 0.15f)
                ctx.Axis(InputChannel.MoveY, 1f, "fall: grab within reach");
        }
    }
}
