using System;
using System.IO;
using BepInEx;
using UnityEngine;
using CUNeural.Assist.Core.Modules;
using CUNeural.Runtime.Input;

namespace CUNeural.Assist.OfficialPC
{
    public sealed partial class Plugin
    {
        private StreamWriter trace;
        private bool firstFrame = true;
        private double nextSample;
        private int previousGate = -1;
        private string lastX, lastY, lastJump, lastAim, lastUse;
        private void TraceFrame(AssistFrame result)
        {
            try
            {
                bool capture = firstFrame && Application.isBatchMode && Environment.GetEnvironmentVariable("CUNAV_TRACE") == "1";
                firstFrame = false;
                if (capture || Input.GetKeyDown(KeyCode.F7))
                {
                    if (trace != null) { trace.Dispose(); trace = null; Logger.LogInfo("Capture ended"); return; }
                    string path = Path.Combine(Paths.ConfigPath, "CU-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".csv");
                    trace = new StreamWriter(path);
                    trace.WriteLine("source,frame,time,gate,manual,grounded,climbing,vx,vy,consciousness,stamina,impact_seconds,impact_speed,moveX,moveY,jump,aim,use,ownerX,ownerY,ownerJump,ownerAim,ownerUse");
                    Logger.LogInfo("Local capture " + path);
                    nextSample = 0;
                }
                if (trace == null) return;
                var o = result.Outputs;
                var x = o[0]; var y = o[1]; var j = o[2]; var a = o[3]; var u = o[4];
                int gate = (int)result.GlobalInhibit;
                if (state.UnscaledTime < nextSample && gate == previousGate && x.Owner == lastX &&
                    y.Owner == lastY && j.Owner == lastJump && a.Owner == lastAim && u.Owner == lastUse) return;
                previousGate = gate;
                lastX = x.Owner; lastY = y.Owner; lastJump = j.Owner; lastAim = a.Owner; lastUse = u.Owner;
                nextSample = state.UnscaledTime + 0.1;
                var hit = fall.Impact;
                string Owner(ChannelOutput v) => v.Owner == NavigationClient.Owner ? "nav" :
                    v.Owner == "fall_assist" ? "fall" : v.Owner == "mining_assist" ? "mine" :
                    v.Owner == "auto_hands" ? "hands" : v.Active ? "other" : "";
                trace.WriteLine(FormattableString.Invariant($"actual,{state.Frame},{state.UnscaledTime:F3},{gate},{player.Any},{state.Grounded},{state.Climbing},{state.Velocity.X:F3},{state.Velocity.Y:F3},{state.Consciousness:F1},{state.Stamina:F1},{(hit.Found?hit.Time:float.NaN):F3},{(hit.Found?hit.NormalSpeed:float.NaN):F2},{x.Value},{y.Value},{j.Pressed},{a.Active},{u.Pressed},{Owner(x)},{Owner(y)},{Owner(j)},{Owner(a)},{Owner(u)}"));
                trace.Flush();
            }
            catch (Exception e) { Logger.LogWarning(e.Message); trace = null; }
        }
    }
}
