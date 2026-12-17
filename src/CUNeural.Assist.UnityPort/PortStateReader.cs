// CUNeural_Assist — mobile-port adapter (Casualties: Unknown Mobile, HGSoft).
// Compiled as part of the port's Unity project. Reads only public game members
// (see docs/phase0-research.md); never writes game state.
using System;
using System.Collections.Generic;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using UnityEngine;

namespace CUNeural.Assist.UnityPort
{
    /// <summary>Fills a <see cref="GameSnapshot"/> from the running game without allocating per frame.</summary>
    public sealed class PortStateReader : IObservationSource
    {
        /// <summary>Only climbables whose AABB is within this distance are copied (cost bound).</summary>
        public float ClimbableScanRadius = 30f;

        private readonly List<ClimbableInfo> _pool = new List<ClimbableInfo>();

        public void Read(GameSnapshot s)
        {
            s.Source = DataSource.Actual;
            s.Frame = Time.frameCount;
            s.GameTime = Time.timeAsDouble;
            s.GroundProbes.Clear();
            s.FeetOffsetY = s.MoveForce = s.ActualMaxSpeed = float.NaN;
            s.UnscaledTime = Time.unscaledTimeAsDouble;
            s.TimeScale = Time.timeScale;
            s.FixedDeltaTime = Time.fixedDeltaTime;
            s.HasFocus = Application.isFocused;
            s.ScreenWidth = Screen.width;
            s.ScreenHeight = Screen.height;
            s.Climbables.Clear();
            s.Minigame.Active = false;
            s.Valid = false;
            s.InvalidReason = string.Empty;

            try
            {
                ReadInto(s);
            }
            catch (Exception e)
            {
                s.Valid = false;
                s.InvalidReason = "read error: " + e.GetType().Name;
            }
        }

        private void ReadInto(GameSnapshot s)
        {
            PlayerCamera pc = PlayerCamera.main;
            if (pc == null) { s.InvalidReason = "no PlayerCamera"; return; }
            Body body = pc.body;
            if (body == null || body.rb == null) { s.InvalidReason = "no player body"; return; }
            Rigidbody2D rb = body.rb;

            // ---- gates ----
            s.Paused = PauseHandler.paused;
            bool console = ConsoleScript.instance != null && ConsoleScript.instance.active;
            s.TextEntryOrMenuOpen = s.Paused || console || HGCommandChatOverlay.PopupOpen;
            s.GameplayUiOpen = (pc.woundView != null && pc.woundView.activeSelf)
                               || (pc.craftingPanel != null && pc.craftingPanel.activeSelf)
                               || pc.radialOpen;
            s.Online = HGMultiplayerState.Enabled || HGExplorationClient.Active || HGDirectMultiplayerV107.SessionActive;

            // ---- body ----
            s.Alive = body.alive;
            s.Conscious = body.conscious;
            s.Standing = body.standing;
            s.Grounded = body.grounded;
            s.Climbing = body.currentClimbable != null;
            s.FacingRight = body.isRight;
            s.Position = V(rb.position);
            s.Velocity = V(rb.velocity);
            s.Gravity = V(Physics2D.gravity * rb.gravityScale);
            s.LinearDrag = rb.drag;
            s.Mass = rb.mass;
            s.JumpSpeed = body.jumpSpeed;
            s.MaxSpeed = body.maxSpeed;
            s.Stamina = body.stamina;
            s.Energy = body.energy;
            s.Consciousness = body.consciousness;
            s.AveragePain = body.averagePain;
            s.StrengthSkill = body.skills != null ? body.skills.STRFrom10 : float.NaN;
            s.AttackCooldown = body.attackCooldown;
            s.JumpCooldown = float.NaN; // private in the game; not read (no reflection, IL2CPP-safe)
            s.HandSlot = body.handSlot;
            s.HeldItemIds[0] = ItemId(body, 0);
            s.HeldItemIds[1] = ItemId(body, 1);
            s.RefreshActiveItem();
            s.MoveForce = body.actualMoveForce;
            s.ActualMaxSpeed = body.actualMaxSpeed;
            s.AimWorld = V(body.targetLookPos);
            s.BodyMoveDir = V(body.moveDir);
            s.PointerScreen = V(HGInput.mousePosition);

            if (!s.Online && !s.Grounded && s.Velocity.Y < 0f)
            {
                var collider = rb.GetComponent<Collider2D>();
                int ground = LayerMask.GetMask("Ground");
                if (collider != null && collider.enabled && !collider.isTrigger && ground != 0)
                {
                    s.FeetOffsetY = rb.position.y - collider.bounds.min.y;
                    for (int i = -8; i <= 8; ++i)
                    {
                        float dx = i * 0.5f;
                        var hit = Physics2D.Raycast(rb.position + Vector2.right * dx, Vector2.down, 64f, ground);
                        s.GroundProbes.Add(new GroundProbe {
                            OffsetX = dx, Normal = V(hit.normal),
                            HitY = hit.collider != null && !hit.collider.isTrigger ? hit.point.y : float.NaN
                        });
                    }
                }
            }
            ReadClimbables(s);
            ReadMinigame(s);

            s.Valid = s.Position.IsFinite && s.Velocity.IsFinite;
            if (!s.Valid) s.InvalidReason = "non-finite body state";
        }

        private static string ItemId(Body body, int slot)
        {
            Item it = body.GetItem(slot);
            return it != null ? it.id : null;
        }

        private void ReadClimbables(GameSnapshot s)
        {
            List<Climbable> all = Climbable.allClimbables;
            if (all == null) return;
            Vector2 p = new Vector2(s.Position.X, s.Position.Y);
            float now = Time.time;
            int used = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Climbable c = all[i];
                if (c == null || c.points == null) continue;
                Vector2 closest = c.bounds.ClosestPoint(p);
                if ((closest - p).sqrMagnitude > ClimbableScanRadius * ClimbableScanRadius) continue;
                if (used == _pool.Count) _pool.Add(new ClimbableInfo());
                ClimbableInfo info = _pool[used++];
                info.Id = c.GetInstanceID();
                info.BoundsMin = V(c.bounds.min);
                info.BoundsMax = V(c.bounds.max);
                info.Path.Clear();
                // After Climbable.Start the points are world-space (local points are transformed there).
                for (int k = 0; k < c.points.Count; k++) info.Path.Add(V(c.points[k]));
                info.SecondsSinceLastGrab = now - c.lastStartedClimbing;
                s.Climbables.Add(info);
            }
        }

        private static void ReadMinigame(GameSnapshot s)
        {
            MinigameBase mb = MinigameBase.main;
            MinigameState m = s.Minigame;
            if (mb == null || mb.currentMinigame == null)
            {
                m.Active = false;
                m.TypeName = string.Empty;
                return;
            }
            m.Active = true;
            m.TypeName = mb.currentMinigame.GetType().Name;
            m.HandPos = V(mb.handPos);
            m.HandVelocity = V(mb.handVelocity);
            m.HandClicking = mb.handClicking;
            m.CanExit = mb.currentMinigame.CanExit();
            m.WindowCenterScreen = mb.minigameScreen != null ? V((Vector2)mb.minigameScreen.transform.position) : Vec2.Zero;
            m.UiScale = PlayerCamera.uiScale;
            m.HandShakeForce = mb.handShakeForce;
        }

        private static Vec2 V(Vector2 v) => new Vec2(v.x, v.y);
        private static Vec2 V(Vector3 v) => new Vec2(v.x, v.y);
    }
}
