using System;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Safety;

namespace CUNeural.Runtime.Input
{
    // The host owns the sole output path. Only Navigator supplies a destination controller.
    public sealed class NavigationClient : IInputClient
    {
        public const string Owner = "cuneural_navigator";
        public string ClientId => Owner;
        public InhibitReason ClientInhibit => InhibitReason.None;
        private readonly Func<(int x,int y,bool jump)> next;
        private readonly Action cancel;
        public NavigationClient(Func<(int,int,bool)> next, Action cancel)
        {
            this.next = next ?? throw new ArgumentNullException(nameof(next));
            this.cancel = cancel ?? throw new ArgumentNullException(nameof(cancel));
        }
        public void Suspend() => cancel();
        public ClientTickResult Tick(GameSnapshot s, InputArbiter a, double now)
        {
            if (!s.Conscious || !s.Standing || s.GameplayUiOpen || s.Minigame.Active || s.ReversedControls ||
                a.IsLocked(InputChannel.MoveX,now) || a.IsLocked(InputChannel.MoveY,now) ||
                a.IsLocked(InputChannel.Jump,now) || a.IsLocked(InputChannel.Ragdoll,now) ||
                a.IsLocked(InputChannel.Use,now) || a.IsLocked(InputChannel.Interact,now))
            { cancel(); return ClientTickResult.Ok; }
            var keys = next();
            void Send(InputChannel c,int v)
            {
                if (v != 0) a.Submit(new InputRequest(Owner,InputPriority.Navigation,c,v,Vec2.Zero,"route"));
            }
            Send(InputChannel.MoveX, keys.x);
            Send(InputChannel.MoveY, keys.y);
            Send(InputChannel.Jump,keys.jump ? 1 : 0);
            return ClientTickResult.Ok;
        }
    }
}
