using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using CUNeural.Assist.Core.Config;
using UnityEngine;

namespace CUNeural.Assist.OfficialPC
{
    public sealed partial class Plugin
    {
        private bool panel;
        private readonly Dictionary<string,string[]> labels = new Dictionary<string,string[]>
        {
            ["en"] = new[] {"Enable assistance","Fall protection","Mining stability","Hand control","Off","Minimal","Smart","Full","Save and close","Emergency stop","Tremor damping"},
            ["ko"] = new[] {"보조 기능 사용","낙하 보호","채굴 안정화","손 조작","끄기","최소","스마트","전체","저장 후 닫기","긴급 정지","떨림 보정"}
        };
        private void OnGUI()
        {
            if (!Ready) return;
            var cfg = manager.Config;
            string lang = cfg.Language == "auto" ? (Application.systemLanguage == SystemLanguage.Korean ? "ko" : "en") : cfg.Language;
            var t = labels.TryGetValue(lang,out var words) ? words : labels["en"];
            if (manager.EmergencyStop.Engaged) GUI.Box(new Rect(12,10,215,28), "F10  •  " + t[9]);
            if (!panel) { commands.Draw(); return; }
            GUILayout.BeginArea(new Rect(14,50,320,348), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("CUNeural  /  Assist     F8");
            if (GUILayout.Button(lang == "ko" ? "EN" : "한국어")) cfg.Language = lang == "ko" ? "en" : "ko";
            GUILayout.EndHorizontal();
            cfg.Enabled = GUILayout.Toggle(cfg.Enabled,t[0]);
            cfg.Level = (AssistLevel)GUILayout.Toolbar((int)cfg.Level,new[]{t[4],t[5],t[6],t[7]});
            void Row(string id, int index)
            {
                var setting = cfg.Module(id);
                GUILayout.BeginHorizontal();
                setting.Enabled = GUILayout.Toggle(setting.Enabled,t[index]);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{setting.Strength:P0}");
                GUILayout.EndHorizontal();
                setting.Strength = GUILayout.HorizontalSlider(setting.Strength,0,1);
            }
            Row("fall_assist",1);
            Row("mining_assist",2);
            Row("auto_hands",3);
            Row("tremor",10);
            if (GUILayout.Button(t[8])) ClosePanel();
            GUILayout.EndArea();
        }

        private void ClosePanel()
        {
            panel = false;
            try { manager.Config.Save(Path.Combine(Paths.ConfigPath,"CUNeural_Assist.ini")); }
            catch (Exception e) { Logger.LogError(e); }
        }
    }
}
