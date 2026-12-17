// CUNeural_Assist — minimal status line and optional debug overlay (IMGUI, no assets).
using System;
using System.Text;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Safety;
using UnityEngine;

namespace CUNeural.Assist.UnityPort
{
    /// <summary>
    /// Normal play: nothing is drawn unless the emergency stop is engaged or an assist module is
    /// currently driving a channel (one short line, top-left). Debug overlay (F11 by default): level, gates,
    /// channel owners, module stats, cost, test result.
    /// </summary>
    public sealed class AssistOverlay : MonoBehaviour
    {
        private readonly StringBuilder _sb = new StringBuilder(1024);
        private GUIStyle _style;
        private float _nextRefresh;
        private string _debugText = string.Empty;

        private void OnGUI()
        {
            var host = AssistHost.Instance;
            if (host == null || host.Manager == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 60), richText = true };
            }

            var mgr = host.Manager;
            if (mgr.Config.DebugOverlay)
            {
                if (Time.unscaledTime >= _nextRefresh)
                {
                    _nextRefresh = Time.unscaledTime + 0.25f;
                    _debugText = BuildDebug(host);
                }
                GUI.Box(new Rect(8, 8, Screen.width * 0.38f, Screen.height * 0.6f), GUIContent.none);
                GUI.Label(new Rect(16, 12, Screen.width * 0.37f, Screen.height * 0.6f), _debugText, _style);
                return;
            }

            string line = null;
            if (mgr.EmergencyStop.Engaged) line = "<color=#ff5555>ASSIST STOPPED</color> (" + mgr.Config.EmergencyStopKey + " / 3 fingers)";
            else if (host.LastFrame != null && !host.LastFrame.Inhibited)
            {
                foreach (var o in host.LastFrame.Outputs)
                    if (o.Active) { line = "<color=#9fd7ff>Assist: " + o.Owner + "</color>"; break; }
            }
            if (line != null) GUI.Label(new Rect(10, 6, Screen.width * 0.5f, 40), line, _style);
        }

        private string BuildDebug(AssistHost host)
        {
            var mgr = host.Manager;
            var s = host.Snapshot;
            var f = host.LastFrame;
            _sb.Length = 0;
            _sb.Append("<b>CUNeural_Assist</b>  level ").Append(mgr.Config.Level)
               .Append(mgr.Config.Enabled ? "" : " (disabled)").Append("   PgUp level, PgDn input test, " + mgr.Config.EmergencyStopKey + " stop\n");
            _sb.Append("E-stop: ").Append(mgr.EmergencyStop.Engaged ? "<color=#ff5555>ENGAGED</color> " + mgr.EmergencyStop.Cause : "off").Append('\n');
            _sb.Append("Inhibit: ").Append(f == null ? "-" : f.Inhibit.ToString()).Append('\n');
            _sb.Append("State: ").Append(s.Valid ? "ok" : "<color=#ffaa00>" + s.InvalidReason + "</color>")
               .Append(s.Online ? "  ONLINE (assist off)" : "")
               .Append(s.Minigame.Active ? "  minigame " + s.Minigame.TypeName : "").Append('\n');
            if (s.Valid)
            {
                _sb.Append("pos ").Append(s.Position).Append(" vel ").Append(s.Velocity)
                   .Append(s.Standing ? " standing" : " ragdoll").Append(s.Grounded ? " grounded" : " air")
                   .Append(s.Climbing ? " climbing" : "").Append('\n');
                _sb.Append("jumpSpeed ").Append(s.JumpSpeed.ToString("0.##")).Append("  maxSpeed ").Append(s.MaxSpeed.ToString("0.##"))
                   .Append("  climbables near ").Append(s.Climbables.Count).Append('\n');
            }
            _sb.Append("\n<b>Channels</b> (owner / player)\n");
            for (int i = 0; i < InputChannels.Count; i++)
            {
                var c = (InputChannel)i;
                var o = f != null ? f.Outputs[i] : default;
                _sb.Append(c).Append(": ").Append(o.Active ? o.Owner + " " + (InputChannels.IsPointer(c) ? o.Point.ToString() : o.Value.ToString("0.##")) : "-")
                   .Append(host.Player[c] ? "  [player]" : "")
                   .Append(mgr.Arbiter.IsLocked(c, s.UnscaledTime) ? "  [locked]" : "").Append('\n');
            }
            _sb.Append("held keys ").Append(host.Backend.OwnedKeyCount).Append(", pointer ").Append(host.Backend.OwnsPointer ? "assist" : "player")
               .Append(", hand-overs ").Append(host.Backend.HandOvers).Append('\n');

            _sb.Append("\n<b>Modules</b>\n");
            foreach (var m in mgr.Registered)
            {
                var st = mgr.Diagnostics.For(m.Id);
                var set = mgr.Config.Module(m.Id);
                _sb.Append(m.Id).Append(set.Enabled ? "" : " (off)").Append(" ").Append((set.Strength * 100f).ToString("0")).Append('%')
                   .Append(mgr.IsFaulted(m.Id) ? " <color=#ff5555>FAULT</color>" : "")
                   .Append("  tick ").Append(st.AvgTickMicros.ToString("0.0")).Append("us")
                   .Append("  interv ").Append(st.InterventionFrames).Append("  overrides ").Append(st.PlayerOverrides);
                if (!string.IsNullOrEmpty(m.Status)) _sb.Append("\n   ").Append(m.Status);
                _sb.Append('\n');
            }
            _sb.Append("\nassist frame ").Append(mgr.Diagnostics.LastFrameMicros.ToString("0.0")).Append("us (max ")
               .Append(mgr.Diagnostics.MaxFrameMicros.ToString("0.0")).Append("us)  managed heap ")
               .Append((GC.GetTotalMemory(false) / (1024 * 1024)).ToString()).Append(" MB\n");
            foreach (var w in host.Warnings) _sb.Append("<color=#ffaa00>").Append(w).Append("</color>\n");
            return _sb.ToString();
        }
    }
}
