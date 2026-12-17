using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Assist.UnityCommon;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Observation;
using UnityEngine;

namespace CUNeural.Assist.OfficialPC
{
    [BepInPlugin(Id, "CUNeural Assist", "0.1.0")]
    [DefaultExecutionOrder(-500)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private const string Id = "cuneural.assist.officialpc";
        private const string Build = "fbc2c232-ba31-4bc7-8403-2bed0c9cf8de";
        private sealed class Reader : UnityStateReader
        {
            // Only the stock offline 1.0.1 assembly is accepted.
            protected override bool Online => false;
            protected override bool ChatOpen => false;
            protected override Vector3 Pointer => Input.mousePosition;
        }

        private readonly HandCommands commands = new HandCommands();
        private readonly FallAssist fall = new FallAssist();
        private readonly Reader reader = new Reader();
        private readonly GameSnapshot state = new GameSnapshot();
        private readonly PlayerActivity player = new PlayerActivity();
        private readonly Harmony hooks = new Harmony(Id);
        private ModuleManager manager;
        private Vector3 lastMouse;
        private static Plugin instance;
        private int frame = -1;
        private ChannelOutput[] output;
        private bool wasClick, click, jump, wasJump, assist, hideAttack;
        public static bool Ready => instance && instance.isActiveAndEnabled;
        public static Func<bool> NavigationUi;
        public static void ReleaseNavigation()
        {
            if (!Ready || instance.output == null) return;
            foreach (var c in InputChannels.All)
                if (instance.output[(int)c].Owner == NavigationClient.Owner)
                    instance.output[(int)c] = default;
            instance.jump = instance.wasJump = false;
        }
        public AutoHands Hands { get; } = new AutoHands();

        private void Awake()
        {
            if (typeof(PlayerCamera).Module.ModuleVersionId.ToString() != Build)
            {
                Logger.LogError("Unsupported game assembly, no input hooks installed");
                return;
            }
            if (instance != null || Harmony.HasAnyPatches(Id) || Harmony.HasAnyPatches("org.cuneural.navigator"))
            {
                Logger.LogError("Another input host is installed");
                enabled = false;
                return;
            }
            try
            {
                assist = File.Exists(Path.Combine(Path.GetDirectoryName(Info.Location), "Assist.enabled"));
                string path = Path.Combine(Paths.ConfigPath, "CUNeural_Assist.ini");
                var cfg = AssistConfig.LoadOrDefault(path);
                foreach (string name in new[] { "fall_assist", "mining_assist" })
                    if (!cfg.Modules.ContainsKey(name)) cfg.Module(name).Enabled = false;
                if (assist && !File.Exists(path)) cfg.Save(path);
                if (!assist) cfg.Enabled = false;
                manager = new ModuleManager(cfg, ArbitrationRuntime.Shared);
                if (cfg.DiagnosticsCsv)
                    manager.Diagnostics.OpenCsv(Path.Combine(Paths.ConfigPath, "CUNeural_Assist.csv"),
                        DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ"));
                if (assist)
                {
                    manager.Register(fall);
                    manager.Register(new MiningAssist());
                    manager.Register(Hands);
                }
                Patch(typeof(PlayerCamera), nameof(PlayerCamera.HandleInput));
                Patch(typeof(PlayerCamera), "HandleAttacks");
                if (assist) Patch(typeof(MinigameBase), nameof(MinigameBase.GetMousePos));
                if (assist) Patch(typeof(MinigameBase), nameof(MinigameBase.UpdateHandVisuals));
                instance = this;
                Logger.LogInfo("Installed scoped 1.0.1 input hooks");
            }
            catch (Exception e)
            {
                Shutdown();
                Logger.LogError(e);
            }
        }

        private void Patch(Type type, string method) =>
            hooks.Patch(AccessTools.Method(type, method), transpiler: new HarmonyMethod(typeof(Plugin), nameof(Rewrite)));

        // Replace only verified reads inside game methods. Never patch Unity's native input methods.
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = new List<CodeInstruction>(instructions);
            int changed = 0;
            for (int i = 0; i < code.Count; i++)
            {
                var op = code[i];
                if (op.opcode != OpCodes.Call || !(op.operand is MethodInfo read) || read.DeclaringType != typeof(Input)) continue;
                string replacement = null;
                if (read.Name == "get_mousePosition") replacement = nameof(Mouse);
                else if (i >= 2 && code[i-2].opcode == OpCodes.Ldstr &&
                         code[i-1].Calls(AccessTools.Method(typeof(KeyBinds), nameof(KeyBinds.GetBind))))
                {
                    string action = (string)code[i-2].operand;
                    if (original.DeclaringType == typeof(PlayerCamera))
                    {
                        if (read.Name == "GetKey" && (action == "up" || action == "down" || action == "left" || action == "right"))
                            replacement = nameof(Movement);
                        if (action == "jump")
                            replacement = read.Name == "GetKeyDown" ? nameof(JumpDown) :
                                read.Name == "GetKeyUp" ? nameof(JumpUp) : nameof(JumpHeld);
                        if (action == "attack")
                            replacement = read.Name == "GetKeyDown" ? nameof(AttackDown) : nameof(AttackHeld);
                    }
                    else if (action == "attack")
                    {
                        if (read.Name == "GetKey") replacement = nameof(Held);
                        if (read.Name == "GetKeyDown") replacement = nameof(Down);
                        if (read.Name == "GetKeyUp") replacement = nameof(Up);
                    }
                }
                if (replacement == null) continue;
                op.operand = AccessTools.Method(typeof(Plugin), replacement);
                changed++;
            }
            if (changed == 0) throw new InvalidOperationException("No matching input reads in " + original.Name);
            return code;
        }

        private static bool Active => instance && instance.enabled && instance.frame == Time.frameCount &&
            Application.isFocused && !instance.manager.EmergencyStop.Engaged;
        private static bool Movement(KeyCode key)
        {
            if (Input.GetKey(key)) return true;
            if (!Active || key == KeyCode.None) return false;
            var x = instance.output[(int)InputChannel.MoveX];
            var y = instance.output[(int)InputChannel.MoveY];
            return (y.Active && y.Value != 0 && key == KeyBinds.GetBind(y.Value > 0 ? "up" : "down")) ||
                   (x.Active && x.Value != 0 && key == KeyBinds.GetBind(x.Value < 0 ? "left" : "right"));
        }

        private static bool JumpDown(KeyCode k) => Input.GetKeyDown(k) || (Active && instance.jump && !instance.wasJump);
        private static bool JumpHeld(KeyCode k) => Input.GetKey(k) || (Active && instance.jump);
        private static bool JumpUp(KeyCode k) => Input.GetKeyUp(k) ||
            (Active && !Input.GetKey(k) && !instance.jump && instance.wasJump);
        private static bool BlockClick(KeyCode k) => k == KeyCode.Mouse0 && Ready && instance.hideAttack;
        private static bool AttackDown(KeyCode k) => !BlockClick(k) && Input.GetKeyDown(k);
        private static bool AttackHeld(KeyCode k) => !BlockClick(k) && Input.GetKey(k);
        private static bool Held(KeyCode k) => Input.GetKey(k) || (Active && instance.click);
        private static bool Down(KeyCode k) => Input.GetKeyDown(k) || (Active && instance.click && !instance.wasClick);
        private static bool Up(KeyCode k) => Input.GetKeyUp(k) ||
            (Active && !Input.GetKey(k) && !instance.click && instance.wasClick);
        private static Vector3 Mouse()
        {
            if (!Active) return Input.mousePosition;
            var aim = instance.output[(int)InputChannel.Aim];
            return aim.Active ? new Vector3(aim.Point.X, aim.Point.Y, 0) : Input.mousePosition;
        }

        private void Update()
        {
            if (instance != this) return;
            frame = -1;
            try
            {
                if (Input.GetKeyDown(KeyCode.F10)) manager.EmergencyStop.Toggle(Time.unscaledTimeAsDouble,"F10");
                reader.Read(state);
                if (assist && Input.GetKeyDown(KeyCode.F8)) { if (panel) ClosePanel(); else panel = true; }
                state.TextEntryOrMenuOpen |= panel;
                hideAttack = panel || NavigationUi?.Invoke() == true;
                if (assist) commands.Poll(state, manager, Hands);
                player.Clear();
                player[InputChannel.MoveX] = Pressed("left") || Pressed("right");
                player[InputChannel.MoveY] = Pressed("up") || Pressed("down");
                player[InputChannel.Use] = AttackHeld(KeyBinds.GetBind("attack"));
                player[InputChannel.Jump] = Pressed("jump");
                player[InputChannel.SwitchHand] = Pressed("switchhands");
                player[InputChannel.Interact] = Pressed("iteminteract");
                player[InputChannel.Ragdoll] = Pressed("ragdoll");
                player[InputChannel.Aim] = (Input.mousePosition - lastMouse).sqrMagnitude > 0;
                lastMouse = Input.mousePosition;
                var result = manager.Tick(state, player);
                TraceFrame(result);
                if (result.GlobalInhibit != Runtime.Safety.InhibitReason.None) { Release(); return; }
                output = result.Outputs;
                wasJump = jump;
                jump = output[(int)InputChannel.Jump].Pressed;
                wasClick = click;
                click = state.Minigame.Active && output[(int)InputChannel.Use].Pressed;
                frame = Time.frameCount;
            }
            catch (Exception e)
            {
                Release();
                manager.EmergencyStop.Engage(Time.unscaledTimeAsDouble,"PC input fault");
                Logger.LogError(e);
            }
        }

        private static bool Pressed(string name) => Input.GetKey(KeyBinds.GetBind(name));
        private void Release() { frame = -1; jump = wasJump = click = wasClick = false; Hands.Cancel(); commands.Clear(); }
        private void OnDisable() => Release();
        private void OnDestroy() => Shutdown();
        private void Shutdown()
        {
            Release();
            if (instance == this) instance = null;
            if (manager != null) hooks.UnpatchSelf();
            trace?.Dispose();
            manager?.Dispose();
            manager = null;
        }
    }
}
