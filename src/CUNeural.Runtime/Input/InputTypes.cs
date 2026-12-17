using System;
using CUNeural.Runtime.Math;

namespace CUNeural.Runtime.Input
{
    /// <summary>
    /// Independent input channels. They map onto the game's real controls
    /// (see docs/phase0-research.md 2.1): C:U has one aim pointer and an active hand slot,
    /// not two free hands, so "left/right hand" becomes Aim + Use + SwitchHand.
    /// </summary>
    public enum InputChannel
    {
        /// <summary>Horizontal movement axis (left/right binds). Value in [-1, 1].</summary>
        MoveX = 0,
        /// <summary>Vertical axis (up = climb/grab, down = crouch/descend). Value in [-1, 1].</summary>
        MoveY = 1,
        /// <summary>Jump bind. Button.</summary>
        Jump = 2,
        /// <summary>Aim pointer in screen pixels (drives targetLookPos and the minigame hand).</summary>
        Aim = 3,
        /// <summary>"attack" bind (Mouse0): use item in active hand / minigame click. Button.</summary>
        Use = 4,
        /// <summary>"iteminteract" bind (Mouse1). Button.</summary>
        Interact = 5,
        /// <summary>"switchhands" bind. Button (edge-triggered by the game).</summary>
        SwitchHand = 6,
        /// <summary>"ragdoll" bind (posture). Button.</summary>
        Ragdoll = 7,
    }

    public static class InputChannels
    {
        public const int Count = 8;

        public static readonly InputChannel[] All =
        {
            InputChannel.MoveX, InputChannel.MoveY, InputChannel.Jump, InputChannel.Aim,
            InputChannel.Use, InputChannel.Interact, InputChannel.SwitchHand, InputChannel.Ragdoll,
        };

        public static bool IsAxis(InputChannel c) => c == InputChannel.MoveX || c == InputChannel.MoveY;
        public static bool IsPointer(InputChannel c) => c == InputChannel.Aim;
        public static bool IsButton(InputChannel c) => !IsAxis(c) && !IsPointer(c);
    }

    /// <summary>
    /// Arbitration priority; lower value wins. Order follows the specification:
    /// player/emergency stop > survival > minigame/interaction > physical assistance > navigation > efficiency.
    /// <see cref="Navigation"/> is reserved for CUNeural_Navigator clients: CUNeural_Assist modules are
    /// refused at registration if they declare it (destination movement is out of Assist's scope), and a
    /// Survival or Physical request from Assist always overrides Navigator input.
    /// </summary>
    public enum InputPriority
    {
        /// <summary>Reserved for the player. Modules can never submit at this priority.</summary>
        Player = 0,
        Survival = 1,
        Interaction = 2,
        Physical = 3,
        Navigation = 4,
        Efficiency = 5,
    }

    /// <summary>One module's request for one channel for the current frame only.</summary>
    public readonly struct InputRequest
    {
        public readonly string ModuleId;
        public readonly InputPriority Priority;
        public readonly InputChannel Channel;
        /// <summary>Axis value in [-1,1] or button state (&gt; 0.5 = pressed).</summary>
        public readonly float Value;
        /// <summary>Screen-pixel point for pointer channels.</summary>
        public readonly Vec2 Point;
        public readonly string Reason;

        public InputRequest(string moduleId, InputPriority priority, InputChannel channel, float value, Vec2 point, string reason)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("moduleId required", nameof(moduleId));
            if (priority == InputPriority.Player) throw new ArgumentException("Modules cannot submit at Player priority", nameof(priority));
            ModuleId = moduleId;
            Priority = priority;
            Channel = channel;
            Value = value;
            Point = point;
            Reason = reason ?? string.Empty;
        }

        public bool Pressed => Value > 0.5f;
    }

    /// <summary>Resolved assist output for one channel.</summary>
    public struct ChannelOutput
    {
        public bool Active;
        public float Value;
        public Vec2 Point;
        public string Owner;
        public InputPriority Priority;
        public string Reason;

        public bool Pressed => Active && Value > 0.5f;
    }

    /// <summary>Per-frame record of which channels the player is touching directly.</summary>
    public sealed class PlayerActivity
    {
        private readonly bool[] _active = new bool[InputChannels.Count];

        /// <summary>Any player input anywhere (e.g. a new touch on mobile). Treated as touching all channels.</summary>
        public bool Global { get; set; }

        public bool this[InputChannel c]
        {
            get => Global || _active[(int)c];
            set => _active[(int)c] = value;
        }

        public bool Any
        {
            get
            {
                if (Global) return true;
                for (int i = 0; i < _active.Length; i++) if (_active[i]) return true;
                return false;
            }
        }

        public void Clear()
        {
            Global = false;
            Array.Clear(_active, 0, _active.Length);
        }
    }
}
