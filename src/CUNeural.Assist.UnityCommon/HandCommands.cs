using System.Collections.Generic;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Physics;
using CUNeural.Runtime.Safety;
using TMPro;
using UnityEngine;

namespace CUNeural.Assist.UnityCommon
{
    // No clipboard, stored answers or inspection of the keypad solution.
    public sealed class HandCommands
    {
        private string digits;
        private Minigame session;
        public void Clear() { digits = null; session = null; }

        public void Poll(GameSnapshot s, ModuleManager manager, AutoHands hands)
        {
            var game = MinigameBase.main == null ? null : MinigameBase.main.currentMinigame;
            if (!ReferenceEquals(game, session))
            {
                hands.Cancel();
                digits = null;
                session = game;
            }
            if (!manager.IsEligible(hands) || SafetyGate.Evaluate(s,manager.EmergencyStop) != InhibitReason.None ||
                !s.Conscious || !s.Minigame.Active || Input.GetKeyDown(KeyCode.Escape))
            { hands.Cancel(); digits = null; return; }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                if (hands.Running || digits != null) { hands.Cancel(); digits = null; return; }
                if (game is LockpingMinigame && s.Minigame.HasPick)
                    hands.HoldPick(s.Minigame.HandPos,s.UnscaledTime);
                if (game is HandCrankMinigame) hands.StartCrank(s.UnscaledTime);
                if (s.Minigame.TypeName == "HGHandCrankMinigame") hands.StartCrank(s.UnscaledTime,true);
                if (game is KeypadMinigame && s.Minigame.KeypadLength == 0) digits = "";
                return;
            }
            if (digits == null || !(game is KeypadMinigame pad)) return;
            if (Input.GetKeyDown(KeyCode.Backspace) && digits.Length > 0)
                digits = digits.Substring(0,digits.Length - 1);
            foreach (char c in Input.inputString)
                if (c >= '0' && c <= '9' && digits.Length < 12) digits += c;
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter)) return;
            string code = digits;
            digits = null;
            if (code.Length == 0 || pad.inputButtons == null || s.Minigame.KeypadLength != 0) return;
            var layout = new Dictionary<char,Vec2>();
            foreach (var button in pad.inputButtons)
            {
                if (!button || !button.activeInHierarchy) return;
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                if (!label || label.text.Length != 1 || !(button.transform is RectTransform rect)) return;
                var point = rect.TransformPoint(rect.rect.center);
                var centre = MinigameHandModel.ScreenToWindow(new Vec2(point.x,point.y),
                    s.Minigame.WindowCenterScreen,s.Minigame.UiScale);
                if (!centre.IsFinite || !centre.Equals(MinigameHandModel.ClampToWindow(centre))) return;
                layout[label.text[0]] = centre;
            }
            foreach (char c in code) if (!layout.ContainsKey(c)) return;
            hands.EnterPlayerCode(code,layout,s.UnscaledTime);
        }

        public void Draw()
        {
            if (digits != null)
                GUI.Label(new Rect(16,60,520,40), $"Keypad: {digits.Length} digits. Enter to start, F9 to cancel.");
        }
    }
}
