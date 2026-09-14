# Interplanetary EE: Quality of Life

Quality-of-life mod for **Interplanetary: Enhanced Edition** (Steam). Fixes the small things that add up over a long game.

- **Fast action phase.** If you didn't fire anything this turn, the action phase plays at 8x. That's about one second instead of eight. If you did fire, it plays at 1.3x. Hold **Space** to fast-forward any action phase at 8x. Offline games only; online games are untouched.
- **Number keys switch views.** 1 Overview, 2 Build, 3 Intelligence, 4 Targeting, 5 Research.
- **Enter ends the turn.** Same as clicking End Turn, including the "targeting not finished" warning. In hotseat, Enter also confirms the "next player" dialog.
- **Arrow keys cycle buildings.** With a building's info window open, **Left / Right** step through your buildings of that type.
- **One-click upgrades.** Clicking an upgrade while the selected slot is already occupied installs it into the empty slot instead of showing "slot already used".
- **Text overrides.** Rename any in-game text by its localization key from the config, e.g. call a tech whatever you like. Empty by default.

Everything is configurable and can be switched off individually. Nothing in the game folder is modified; saves are untouched.

## Install

1. Download `BepInEx_win_x64_5.4.23.x.zip` from the [BepInEx releases](https://github.com/BepInEx/BepInEx/releases) (5.x, **x64**) and unpack it into the game folder, the one containing `Interplanetary.exe` (Steam: right-click the game, Manage, Browse local files). You should now see `winhttp.dll` and a `BepInEx` folder next to the exe.
2. Download `InterplanetaryQoL-vX.Y.Z.zip` from this repo's Releases and unpack it into the same game folder. It adds `BepInEx/plugins/InterplanetaryQoL/InterplanetaryQoL.dll`. The config file `BepInEx/config/pavol.interplanetary.qol.cfg` is created on first launch.
3. Start the game. `BepInEx/LogOutput.log` should contain a line like `Interplanetary EE: Quality of Life 1.1.0 loaded ... Harmony patched methods: 5`.

**Uninstall:** delete `winhttp.dll` from the game folder. The mod and BepInEx stay on disk but do nothing. Delete the `BepInEx` folder too if you want it gone completely.

## Configure

Edit `BepInEx/config/pavol.interplanetary.qol.cfg` with any text editor while the game is closed.

| Setting | Default | What it does |
|---|---|---|
| `[ActionPhase] SpeedWhenHumanIdle` | 8 | Playback speed when no human fired this turn |
| `[ActionPhase] SpeedWhenHumanFired` | 1.3 | Playback speed when a human did fire |
| `[ActionPhase] HoldToFastForwardKey` / `HoldSpeed` | Space / 8 | Hold to fast-forward any action phase |
| `[ActionPhase] PanicKey` | F12 | Forces normal speed back if anything looks stuck |
| `[Hotkeys] EndTurnKey` / `EndTurnKeyAlt` | Return / KeypadEnter | End Turn |
| `[Views] OverviewKey` ... `TechViewKey` | Alpha1 ... Alpha5 | View switching |
| `[Buildings] PreviousBuildingKey` / `NextBuildingKey` | LeftArrow / RightArrow | Cycle same-type buildings |
| `[Buildings] AutoPickEmptySlot` | true | One-click upgrade into the empty slot |
| `[Localization] Overrides` | empty | `key=value;key=value` text replacements, e.g. `ui_technology_name_tec_QuantumComputing=AGI` |

Key names are Unity `KeyCode` names (`F`, `Tab`, `LeftShift`, `Keypad0`, ...).

## Compatibility

Built against Interplanetary: Enhanced Edition as of August 2026 (Unity 5.6.7f1). The mod hooks five game methods by name through Harmony; a game update that renames or restructures them would disable the affected feature and log an error rather than crash. Multiplayer: the speed-up disables itself in online games, the other features behave exactly like the equivalent mouse clicks.

## Build from source

Requires the .NET SDK 8 and the game installed. Set `GameDir` in `QoL/QoL.csproj` if the game is not in the default Steam location, then:

```
dotnet build QoL -c Release
```

The build copies the DLL into the game's `BepInEx/plugins/InterplanetaryQoL/` folder. `build-release.ps1` produces the release zip in `dist/`.

`docs/` contains the design document, including a survey of how the game's action phase, input and localization work, and an independent adversarial review of the design done before implementation.

## License

MIT. BepInEx and HarmonyX are separate projects under their own licenses and are not bundled here.
