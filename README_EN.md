# AutoSellContainer

[中文](README.md) | [English](README_EN.md)

A lightweight BepInEx client-side mod for Single Player Tarkov (**SPT 4.1.6** / EFT `0.16.9.40743` / BepInEx `5.4.23.5`). It lets you batch-move all items inside a backpack/rig onto the trader's selling table with one hotkey, and provides a quick magazine-unloading hotkey.

## Features

### 1. Batch-Stage Container Contents to Trading Table (Default: `Alt + S`)
- **How to use**: Open any trader's deal screen (`TraderScreen`), hover your cursor over a backpack, rig, or other container, and press `Alt + S`.
- **Recursive collection**: Recursively collects all leaf items inside the container and nested sub-containers, skipping non-empty sub-containers and **never staging the outer container itself**.
- **Automatic filtering & frame batching**: Checks whether the current trader accepts each item (`CanPrepareItemToSell`) and places up to 25 items per frame to avoid UI freezes.
- **Auto-pause when table is full**: Automatically pauses if the trading table runs out of space (5 consecutive placement failures) and notifies you to click `DEAL` and press `Alt + S` again for the remaining items.
- **Manual confirmation**: The mod only places items onto the trading table and **never clicks `DEAL` automatically**, so you can always review prices before selling.

### 2. Quick Unload Magazine (Default: `Alt + X`)
- **How to use**: Hover over any magazine and press `Alt + X` to invoke the game's native unload-ammo action.
- **Availability**: Works both in-raid and out-of-raid (stash/inventory).

### 3. Reflection-Based Design & Diagnostics
- All plugin logic lives in `AutoSellContainer_Combined.cs` and accesses EFT internals via runtime reflection (`HarmonyLib.AccessTools`) to stay resilient against minor game updates.
- Optionally dumps resolved EFT API signatures to `BepInEx\LogOutput.log` on startup (`DumpApiOnStartup`) to simplify troubleshooting.

---

## Compatibility

- **Verified on**: SPT `4.1.6` (EFT `0.16.9.40743`, BepInEx `5.4.23.5`) — both batch-staging and quick magazine unloading have been tested and confirmed working.
- **Other versions**: Other SPT 4.x releases are untested (use at your own discretion). Not compatible with SPT 3.x (SPT 4.x replaced `Aki.Reflection.dll` with `spt-reflection.dll`).

---

## Installation (For Players)

This is a client-only BepInEx plugin; no server mod is required.

1. Download `AutoSellContainer.dll` from the **Releases** page (or build it from source to get `bin\AutoSellContainer.dll`).
2. Copy `AutoSellContainer.dll` into your SPT BepInEx plugins directory:
   ```text
   <SPT_ROOT>\BepInEx\plugins\AutoSellContainer.dll
   ```
   (Placing it in a subfolder such as `<SPT_ROOT>\BepInEx\plugins\AutoSellContainer\AutoSellContainer.dll` also works.)
3. Launch the game. You can verify the plugin loaded by checking `<SPT_ROOT>\BepInEx\LogOutput.log` for:
   ```text
   [Info   :AutoSellContainer] [AutoSell] v3.1.0 loaded. Sell=S + LeftAlt | Unload=X + LeftAlt
   ```

---

## Configuration

After launching the game once, a config file is generated at:
```text
<SPT_ROOT>\BepInEx\config\com.custom.autosellcontainer.cfg
```
You can also adjust settings in-game via the BepInEx Configuration Manager (**`F12`**):

| Section | Key | Default | Description |
| :--- | :--- | :--- | :--- |
| `Hotkeys` | `Sell` | `S + LeftAlt` | Batch-stage hovered container contents onto the trading table |
| `Hotkeys` | `Unload` | `X + LeftAlt` | Unload all ammo from the hovered magazine |
| `Diagnostics` | `DumpApiOnStartup` | `true` | Write inspected EFT API signatures to `LogOutput.log` on startup (set `false` to reduce log verbosity) |

---

## Building from Source

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/download) capable of building `net472` (the project references `Microsoft.NETFramework.ReferenceAssemblies`, so it builds on Windows, Linux, and WSL).
- A local SPT 4.1.6 installation (the build references `Assembly-CSharp.dll`, `Comfort.dll`, `UnityEngine*.dll`, `BepInEx.dll`, `0Harmony.dll`, and `spt-reflection.dll` from your game folder).

### Build Command

Run the following command in the repository root, passing your SPT directory via `-p:EftDir`:

**Windows (PowerShell / CMD):**
```powershell
dotnet build -c Release -p:EftDir="C:\Games\SPT"
```

**Linux / WSL:**
```bash
dotnet build -c Release -p:EftDir="/mnt/e/GAME/EFT"
```

### Build Output

The compiled plugin is written to:
```text
bin/AutoSellContainer.dll
```
(A debug symbol file `bin/AutoSellContainer.pdb` is also generated alongside it; players only need `AutoSellContainer.dll` in `<SPT_ROOT>\BepInEx\plugins\`.)

---

## Project Structure

```text
AutoSellContainer/
├── AutoSellContainer.csproj       # .NET Framework 4.7.2 plugin project
├── AutoSellContainer_Combined.cs  # Complete plugin source code (v3.1.0)
├── _tools/
│   └── ApiDump/                   # Offline Mono.Cecil API dumper for future SPT version updates
├── .gitignore
├── LICENSE                        # MIT License
├── README.md                      # Chinese README
└── README_EN.md                   # English README
```

---

## Troubleshooting

If a feature stops working on a newer SPT version:
1. Ensure `Diagnostics.DumpApiOnStartup = true` in the config file.
2. Restart the game and reproduce the issue.
3. Open an Issue and attach `<SPT_ROOT>\BepInEx\LogOutput.log`.

---

## License

This project is licensed under the [MIT License](LICENSE).
