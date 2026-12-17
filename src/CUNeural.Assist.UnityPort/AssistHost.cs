// CUNeural_Assist — runtime host for the mobile port.
using System;
using System.Collections.Generic;
using System.IO;
using CUNeural.Assist.Core.Config;
using CUNeural.Runtime.Input;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Runtime.Safety;
using CUNeural.Runtime.Observation;
using UnityEngine;

namespace CUNeural.Assist.UnityPort
{
    /// <summary>
    /// One per process. Each frame, before gameplay scripts read input:
    /// read state → probe player input → hotkeys → module manager (gate, modules, arbiter) → apply.
    /// Any exception in the host engages the emergency stop and releases all assist input.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class AssistHost : MonoBehaviour
    {
        public static AssistHost Instance { get; private set; }

        public ModuleManager Manager { get; private set; }
        public GameSnapshot Snapshot { get; } = new GameSnapshot();
        public PlayerActivity Player { get; } = new PlayerActivity();
        public PortInputBackend Backend { get; } = new PortInputBackend();
        public InputLoopbackTest LoopbackTest { get; } = new InputLoopbackTest();
        public AutoHands Hands { get; } = new AutoHands();
        public AssistFrame LastFrame { get; private set; }
        public string ConfigPath { get; private set; }
        public readonly List<string> Warnings = new List<string>();

        private readonly UnityCommon.HandCommands commands = new UnityCommon.HandCommands();
        private void OnGUI() => commands.Draw();
        private readonly PortStateReader _reader = new PortStateReader();
        private KeyCode _stopKey = KeyCode.F10;
        private KeyCode _overlayKey = KeyCode.F11;
        private bool _hostFaulted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Instance != null) return;
            var go = new GameObject("CUNeural_Assist");
            DontDestroyOnLoad(go);
            go.AddComponent<AssistHost>();
            go.AddComponent<AssistOverlay>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            string dir = Path.Combine(Application.persistentDataPath, "CUNeural_Assist");
            ConfigPath = Path.Combine(dir, "assist.ini");
            var cfg = AssistConfig.LoadOrDefault(ConfigPath, Warnings);
            // One process-wide runtime: a CUNeural_Navigator client registered on ArbitrationRuntime.Shared
            // shares this arbiter and emergency stop instead of driving input on its own.
            Manager = new ModuleManager(cfg, ArbitrationRuntime.Shared);
            Manager.Register(LoopbackTest);
            if (!cfg.Modules.ContainsKey("fall_assist")) cfg.Module("fall_assist").Enabled = false;
            Manager.Register(new FallAssist());
            if (!cfg.Modules.ContainsKey("mining_assist")) cfg.Module("mining_assist").Enabled = false;
            Manager.Register(new MiningAssist());
            Manager.Register(Hands);
            ApplyHotkeyConfig();
            if (!File.Exists(ConfigPath)) SaveConfig();
            if (cfg.DiagnosticsCsv)
            {
                try { Manager.Diagnostics.OpenCsv(Path.Combine(dir, "diagnostics.csv"), DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ")); }
                catch (Exception e) { Warnings.Add("diagnostics CSV disabled: " + e.Message); }
            }
            foreach (var w in Warnings) Debug.LogWarning("[CUNeural_Assist] " + w);
        }

        private void ApplyHotkeyConfig()
        {
            _stopKey = ParseKey(Manager.Config.EmergencyStopKey, KeyCode.F10);
            _overlayKey = ParseKey(Manager.Config.DebugOverlayKey, KeyCode.F11);
        }

        private KeyCode ParseKey(string name, KeyCode fallback)
        {
            if (Enum.TryParse(name, true, out KeyCode k)) return k;
            Warnings.Add("unknown key name '" + name + "', using " + fallback);
            return fallback;
        }

        public void SaveConfig()
        {
            try { Manager.Config.Save(ConfigPath); }
            catch (Exception e) { Warnings.Add("could not save settings: " + e.Message); }
        }

        public void CycleLevel()
        {
            var c = Manager.Config;
            c.Level = c.Level == AssistLevel.Full ? AssistLevel.Off : c.Level + 1;
            SaveConfig();
        }

        private void Update()
        {
            if (_hostFaulted) return;
            try
            {
                Step();
            }
            catch (Exception e)
            {
                _hostFaulted = true;
                Manager?.EmergencyStop.Engage(Time.unscaledTimeAsDouble, "host error");
                SafeRelease();
                Debug.LogError("[CUNeural_Assist] host error, assistance stopped: " + e);
            }
        }

        private void Step()
        {
            double now = Time.unscaledTimeAsDouble;
            HandleHotkeys(now);

            _reader.Read(Snapshot);
            commands.Poll(Snapshot, Manager, Hands);
            Backend.RefreshBinds();
            Backend.ProbePlayer(Player);

            LastFrame = Manager.Tick(Snapshot, Player);
            if (LastFrame.GlobalInhibit != InhibitReason.None) Backend.ReleaseAll(now);
            else Backend.Apply(LastFrame.Outputs, now);
        }

        private void HandleHotkeys(double now)
        {
            if (Input.GetKeyDown(_stopKey)) Manager.EmergencyStop.Toggle(now, "hotkey");
            // Mobile emergency stop: three fingers down at once.
            if (Input.touchCount >= 3)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (Input.GetTouch(i).phase == TouchPhase.Began)
                    {
                        Manager.EmergencyStop.Toggle(now, "three-finger tap");
                        break;
                    }
                }
            }
            if (Input.GetKeyDown(_overlayKey))
            {
                Manager.Config.DebugOverlay = !Manager.Config.DebugOverlay;
                SaveConfig();
            }
            if (Manager.Config.DebugOverlay)
            {
                // The port already uses F6 (fly), F7 (noclip) and F8 (multiplayer menu).
                if (Input.GetKeyDown(KeyCode.PageUp)) CycleLevel();
                if (Input.GetKeyDown(KeyCode.PageDown)) LoopbackTest.Trigger();
            }
        }

        private void SafeRelease()
        {
            Hands.Cancel();
            commands.Clear();
            try { Backend.ReleaseAll(Time.unscaledTimeAsDouble); }
            catch (Exception e) { Debug.LogError("[CUNeural_Assist] release failed: " + e.Message); }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SafeRelease();
        }

        private void OnDisable() => SafeRelease();

        private void OnDestroy()
        {
            SafeRelease();
            Manager?.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
