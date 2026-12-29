# Interplanetary QoL · Full guide for agents and readers

[One-minute overview](README.md) · [Eight-card story](https://pavolkum.github.io/interplanetary-ee-qol/)

Quality-of-life mod for **Interplanetary: Enhanced Edition** (Steam). Fixes the small things that add up over a long game.

- **Fast action phase.** If you didn't fire anything this turn, the action phase plays at 8x. That's about one second instead of eight. If you did fire, it plays at 1.3x. Hold **Space** to fast-forward any action phase at 8x. Offline games only; online games are untouched.
- **Number keys switch views.** 1 Overview, 2 Build, 3 Intelligence, 4 Targeting, 5 Research.
- **Enter ends the turn.** Same as clicking End Turn, including the "targeting not finished" warning. In hotseat, Enter also confirms the "next player" dialog.
- **Arrow keys cycle buildings.** With a building's info window open, **Left / Right** step through your buildings of that type.
- **Mass aim for missiles.** Missiles, MIRVs and Nuclear Missiles remember the planet they were last locked onto: one aim click finishes the weapon, and the next ready weapon of the same type starts aiming. The first one is aimed the usual way, which sets the lock. Click with the cursor on another enemy planet to move the lock there. Hold **Left Alt** for the game's own two-click flow; Esc or right-click stops. While you aim, a gold ring labelled LOCKED marks the locked planet, a dashed ring marks the planet a click would lock instead, and a one-line hint shows at the top of the screen.
- **One-click upgrades.** Clicking an upgrade while the selected slot is already occupied installs it into the empty slot instead of showing "slot already used".
- **Text overrides.** Rename any in-game text by its localization key from the config, e.g. call a tech whatever you like. Empty by default.

Everything is configurable and can be switched off individually. Nothing in the game folder is modified; saves are untouched.

## Install

1. Download `BepInEx_win_x64_5.4.23.x.zip` from the [BepInEx releases](https://github.com/BepInEx/BepInEx/releases) (5.x, **x64**) and unpack it into the game folder, the one containing `Interplanetary.exe` (Steam: right-click the game, Manage, Browse local files). You should now see `winhttp.dll` and a `BepInEx` folder next to the exe.
2. Download `InterplanetaryQoL-vX.Y.Z.zip` from this repo's Releases and unpack it into the same game folder. It adds `BepInEx/plugins/InterplanetaryQoL/InterplanetaryQoL.dll`. The config file `BepInEx/config/pavol.interplanetary.qol.cfg` is created on first launch.
3. Start the game. `BepInEx/LogOutput.log` should contain a line like `Interplanetary EE: Quality of Life 1.2.1 loaded ... Harmony patched methods: 9`.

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
| `[Targeting] MassAim` | true | Lock-on weapons remember their planet; one click aims. `false` turns off the whole feature, including the next-weapon step and the lock display |
| `[Targeting] MassAimNextWeapon` | true | Start aiming the next ready weapon of the same type |
| `[Targeting] PickPlanetKey` | LeftAlt | Hold while clicking for the game's own two-click flow |
| `[Targeting] PlanetClickRadius` | 1.5 | How close to an enemy planet a click must be to move the lock, in planet radii |
| `[Targeting] ShowLock` / `HintY` | true / 96 | Draw the lock rings and the one-line hint (hint distance from the top of the screen, pixels) |
| `[Localization] Overrides` | empty | `key=value;key=value` text replacements, e.g. `ui_technology_name_tec_QuantumComputing=AGI` |

Key names are Unity `KeyCode` names (`F`, `Tab`, `LeftShift`, `Keypad0`, ...).

## Compatibility

Built against Interplanetary: Enhanced Edition as of August 2026 (Unity 5.6.7f1). The mod hooks nine game methods by name through Harmony; a game update that renames or restructures them would disable the affected feature and log an error rather than crash. Multiplayer: the speed-up disables itself in online games, the other features behave exactly like the equivalent mouse clicks.

## Build from source

Requires the .NET SDK 8 and the game installed. Set `GameDir` in `QoL/QoL.csproj` if the game is not in the default Steam location, then:

```
dotnet build QoL -c Release
```

The build copies the DLL into the game's `BepInEx/plugins/InterplanetaryQoL/` folder. `build-release.ps1` produces the release zip in `dist/`.

`docs/` contains the design document, including a survey of how the game's action phase, input and localization work, and an independent adversarial review of the design done before implementation.

## License

MIT. BepInEx and HarmonyX are separate projects under their own licenses and are not bundled here.
