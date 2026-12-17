using System.Collections.Generic;
using CUNeural.Assist.Core.Math;

namespace CUNeural.Assist.Core.State
{
    /// <summary>
    /// Where a snapshot came from. Mirrors CUNeural's mandatory <c>data_source</c> rule:
    /// simulated/mock data must never be mixed with real-game data.
    /// </summary>
    public enum DataSource
    {
        Actual,
        Mock,
    }

    /// <summary>
    /// One frame of game state, read by a backend (in-process game adapter, or a future
    /// screen-based backend) behind a common interface. Every field is a plain value; modules
    /// never hold references to game objects. Fields a backend cannot observe keep their
    /// documented "unknown" value (NaN for floats) and modules must treat them as unknown,
    /// never guess them.
    /// </summary>
    public sealed class GameSnapshot
    {
        public DataSource Source = DataSource.Mock;
        public long Frame;
        /// <summary>Unscaled real time (s).</summary>
        public double UnscaledTime;
        /// <summary>Game time scale (C:U has speed-up modes).</summary>
        public float TimeScale = 1f;
        public float FixedDeltaTime = 0.02f;

        // ---- validity / global gates ----
        /// <summary>False if the backend could not read the state this frame.</summary>
        public bool Valid;
        public string InvalidReason = string.Empty;
        public bool Paused;
        /// <summary>Console/chat text entry or pause menu open (hard inhibit).</summary>
        public bool TextEntryOrMenuOpen;
        /// <summary>Wound view, crafting panel or radial inventory open (soft; modules decide).</summary>
        public bool GameplayUiOpen;
        /// <summary>Any online session (plaza, exploration, direct multiplayer).</summary>
        public bool Online;
        public bool HasFocus = true;

        // ---- body ----
        public bool Alive;
        public bool Conscious;
        public bool Standing;
        public bool Grounded;
        public bool Climbing;
        public bool FacingRight;
        public Vec2 Position;
        public Vec2 Velocity;
        /// <summary>World gravity (Physics2D.gravity) times the body's gravity scale.</summary>
        public Vec2 Gravity = new Vec2(0f, -9.81f);
        public float LinearDrag;
        public float Mass = float.NaN;
        /// <summary>Body.jumpSpeed: unit of the impact damage thresholds.</summary>
        public float JumpSpeed = float.NaN;
        public float MaxSpeed = float.NaN;
        public float Stamina = float.NaN;
        public float Energy = float.NaN;
        public float Consciousness = float.NaN;
        public float AveragePain = float.NaN;
        public float StrengthSkill = float.NaN;
        public float AttackCooldown = float.NaN;
        public float JumpCooldown = float.NaN;
        public int HandSlot;
        /// <summary>Item ids in hand slots 0 and 1 (null/empty if empty).</summary>
        public string[] HeldItemIds = new string[2];
        /// <summary>Aim position in world space (Body.targetLookPos).</summary>
        public Vec2 AimWorld;
        /// <summary>Current pointer in screen pixels as the game sees it.</summary>
        public Vec2 PointerScreen;
        public int ScreenWidth;
        public int ScreenHeight;

        /// <summary>Applied movement input as the body sees it (Body.moveDir), for loopback tests.</summary>
        public Vec2 BodyMoveDir;

        // ---- surroundings ----
        public readonly List<ClimbableInfo> Climbables = new List<ClimbableInfo>();

        // ---- minigame ----
        public MinigameState Minigame = new MinigameState();
    }

    /// <summary>A climbable (rope/ladder) as the game's grab rule sees it.</summary>
    public sealed class ClimbableInfo
    {
        public int Id;
        /// <summary>AABB used by the game to pick the closest climbable.</summary>
        public Vec2 BoundsMin;
        public Vec2 BoundsMax;
        /// <summary>World-space path points; grab distance is measured to this path.</summary>
        public readonly List<Vec2> Path = new List<Vec2>();
        /// <summary>Seconds since this climbable was last grabbed (game blocks re-grab for 1.25 s).</summary>
        public float SecondsSinceLastGrab = float.PositiveInfinity;
    }

    public sealed class MinigameState
    {
        public bool Active;
        /// <summary>Game class name, e.g. "BandageMinigame".</summary>
        public string TypeName = string.Empty;
        /// <summary>Hand position in minigame window units (±524).</summary>
        public Vec2 HandPos;
        public Vec2 HandVelocity;
        public bool HandClicking;
        public bool CanExit;
        /// <summary>Window centre in screen pixels and UI scale, to map window units ↔ screen.</summary>
        public Vec2 WindowCenterScreen;
        public float UiScale = 1f;
        public float HandShakeForce = 1f;
    }
}
