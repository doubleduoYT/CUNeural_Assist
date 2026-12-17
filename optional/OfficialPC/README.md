# Optional official Windows PC 1.0.1 backend

For the unmodified single-player Mono build only. The plugin checks the
Assembly-CSharp module ID and rejects other builds. Do not load alongside
multiplayer mods or a second Assist host. Tested against BepInEx x64 5.4.23.6
references. Headless Wine startup and route tests passed. Rendered validation pending.

With the .NET 8 SDK from the repository root, set Managed and BepCore to absolute
paths to the official Managed directory and BepInEx/core respectively.

```powershell
dotnet run --project tools/pc-check -p:BepCore="$BepCore" -- "$Managed/Assembly-CSharp.dll"
dotnet build optional/OfficialPC -c Release -p:CuManagedDir="$Managed" -p:BepCore="$BepCore"
```

Check all fourteen patterns pass. Set HideManagerGameObject = true under [Chainloader] in BepInEx.cfg. In an isolated offline install copy the three
CUNeural DLLs from bin/Release/netstandard2.1 into BepInEx/plugins/CUNeural.
Create the empty Assist.enabled marker beside them for Assist. Load a single Runtime DLL if sharing with another client. Inspect LogOutput.log
for hook installation. The default config in BepInEx/config/CUNeural_Assist.ini
leaves fall and mining off. Enable one at a time and restart. F10 toggles the
shared emergency stop. F9 controls supported minigames at Full level (see DEVELOPMENT_HANDOFF.md).

Run the handoff fall and mining checks. Test rebound keys, pause, focus loss,
console, rapid F10 during input and disable/reload. Verify physical input remains
available, no synthetic buttons survive and there are no duplicate registrations.
Close the game and remove the three DLLs to uninstall (retain any shared runtime
needed by other plugins). The hooks affect directional holds, aim and minigame
clicks only. Navigator can also request jumps. No Unity-wide patches or Q injection.
