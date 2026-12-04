using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Interplanetary.GameEngine;
using Interplanetary.Screens;
using TJR_Engine.InputManagement;
using TJR_Engine.LocalizationManagement;
using TJR_Engine.ScreenManagement;
using UnityEngine;

namespace InterplanetaryQoL
{
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "pavol.interplanetary.qol";
        public const string NAME = "Interplanetary EE: Quality of Life";
        public const string VERSION = "1.2.1";

        internal static ManualLogSource Log;

        // --- config: action phase ---
        internal static ConfigEntry<bool> FastForwardEnabled;
        internal static ConfigEntry<float> SpeedWhenHumanIdle;
        internal static ConfigEntry<float> SpeedWhenHumanFired;
        internal static ConfigEntry<KeyCode> HoldToFastForwardKey;
        internal static ConfigEntry<float> HoldSpeed;
        internal static ConfigEntry<KeyCode> PanicKey;

        // --- config: hotkeys ---
        internal static ConfigEntry<bool> HotkeysEnabled;
        internal static ConfigEntry<KeyCode> EndTurnKey;
        internal static ConfigEntry<KeyCode> EndTurnKeyAlt;

        // --- config: views ---
        internal static ConfigEntry<bool> ViewKeysEnabled;
        internal static ConfigEntry<KeyCode> OverviewKey;
        internal static ConfigEntry<KeyCode> BuildViewKey;
        internal static ConfigEntry<KeyCode> IntelViewKey;
        internal static ConfigEntry<KeyCode> TargetingViewKey;
        internal static ConfigEntry<KeyCode> TechViewKey;

        // --- config: buildings ---
        internal static ConfigEntry<bool> BuildingCycleEnabled;
        internal static ConfigEntry<KeyCode> PreviousBuildingKey;
        internal static ConfigEntry<KeyCode> NextBuildingKey;
        internal static ConfigEntry<bool> AutoPickEmptySlot;

        // Mass aim
        internal static ConfigEntry<bool> MassAimEnabled;
        internal static ConfigEntry<bool> MassAimAutoNext;
        internal static ConfigEntry<KeyCode> MassAimPickPlanetKey;
        internal static ConfigEntry<float> MassAimPlanetClickRadius;
        internal static ConfigEntry<bool> MassAimShowLock;
        internal static ConfigEntry<float> MassAimHintY;

        // --- config: localization ---
        internal static ConfigEntry<string> LocalizationOverrides;
        internal static ConfigEntry<string> LogLocalizationKeysContaining;

        internal static readonly Dictionary<string, string> Overrides = new Dictionary<string, string>();

        private Harmony m_harmony;
        private bool m_localizationKeysLogged;

        private void Awake()
        {
            Log = Logger;

            FastForwardEnabled = Config.Bind("ActionPhase", "Enabled", true,
                "Speed up the action phase playback (offline games only).");
            SpeedWhenHumanIdle = Config.Bind("ActionPhase", "SpeedWhenHumanIdle", 8f,
                new ConfigDescription("Time scale while the action phase plays and no human player fired anything this turn. 1 = vanilla.",
                    new AcceptableValueRange<float>(1f, 20f)));
            SpeedWhenHumanFired = Config.Bind("ActionPhase", "SpeedWhenHumanFired", 1.3f,
                new ConfigDescription("Time scale while the action phase plays and a human player did fire this turn. 1 = vanilla.",
                    new AcceptableValueRange<float>(1f, 20f)));
            HoldToFastForwardKey = Config.Bind("ActionPhase", "HoldToFastForwardKey", KeyCode.Space,
                "Hold this key during the action phase to fast-forward regardless of who fired.");
            HoldSpeed = Config.Bind("ActionPhase", "HoldSpeed", 8f,
                new ConfigDescription("Time scale while the hold key is held.", new AcceptableValueRange<float>(1f, 20f)));
            PanicKey = Config.Bind("ActionPhase", "PanicKey", KeyCode.F12,
                "Press to force the time scale back to what it was and log the plugin state.");

            HotkeysEnabled = Config.Bind("Hotkeys", "Enabled", true, "Enable the keyboard shortcuts.");
            EndTurnKey = Config.Bind("Hotkeys", "EndTurnKey", KeyCode.Return,
                "Ends the turn (same as clicking End Turn, including its warnings). Also confirms the hotseat 'next player' dialog.");
            EndTurnKeyAlt = Config.Bind("Hotkeys", "EndTurnKeyAlt", KeyCode.KeypadEnter, "Alternative End Turn key.");

            ViewKeysEnabled = Config.Bind("Views", "Enabled", true, "Number keys switch between the main views.");
            OverviewKey = Config.Bind("Views", "OverviewKey", KeyCode.Alpha1, "Overview.");
            BuildViewKey = Config.Bind("Views", "BuildViewKey", KeyCode.Alpha2, "Build view.");
            IntelViewKey = Config.Bind("Views", "IntelViewKey", KeyCode.Alpha3, "Intelligence view.");
            TargetingViewKey = Config.Bind("Views", "TargetingViewKey", KeyCode.Alpha4, "Targeting view.");
            TechViewKey = Config.Bind("Views", "TechViewKey", KeyCode.Alpha5, "Research (tech tree) view.");

            BuildingCycleEnabled = Config.Bind("Buildings", "CycleWithKeys", true,
                "While a building's info popup is open, step to the previous/next building of the same type with keys.");
            PreviousBuildingKey = Config.Bind("Buildings", "PreviousBuildingKey", KeyCode.LeftArrow, "Previous building of the same type.");
            NextBuildingKey = Config.Bind("Buildings", "NextBuildingKey", KeyCode.RightArrow, "Next building of the same type.");
            AutoPickEmptySlot = Config.Bind("Buildings", "AutoPickEmptySlot", true,
                "In the upgrade popup, clicking an upgrade while the selected slot is already occupied installs it into the first empty slot instead of showing 'slot already used'.");

            MassAimEnabled = Config.Bind("Targeting", "MassAim", true,
                "Missiles, MIRVs and Nuclear Missiles remember the planet they were last locked onto: the aim click finishes the weapon at once. Click with the cursor on another enemy planet to move the lock there.");
            MassAimAutoNext = Config.Bind("Targeting", "MassAimNextWeapon", true,
                "After a lock-on weapon is aimed, start aiming the next ready weapon of the same type. Esc or right-click stops.");
            MassAimPickPlanetKey = Config.Bind("Targeting", "PickPlanetKey", KeyCode.LeftAlt,
                "Hold while clicking to get the game's own two-click flow (aim, then pick the planet) for this weapon.");
            MassAimPlanetClickRadius = Config.Bind("Targeting", "PlanetClickRadius", 1.5f,
                "How close to an enemy planet the aim click must be to move the lock to it, in planet radii.");

            MassAimShowLock = Config.Bind("Targeting", "ShowLock", true,
                "While a lock-on weapon is aimed, ring the planet the next missile locks onto and name it; a dashed ring marks the planet a click would move the lock to.");
            MassAimHintY = Config.Bind("Targeting", "HintY", 96f,
                "Distance of the one-line lock hint from the top of the screen, in pixels.");

            LocalizationOverrides = Config.Bind("Localization", "Overrides", "",
                "Semicolon-separated key=value pairs that replace localized strings. Keys are the game's localization IDs. Example: ui_technology_name_tec_QuantumComputing=AGI");
            LogLocalizationKeysContaining = Config.Bind("Localization", "LogKeysContaining", "",
                "On first use, log every localization key (and value) containing this text, to discover keys to override. Empty = off.");

            ParseOverrides(LocalizationOverrides.Value);
            LocalizationOverrides.SettingChanged += (s, e) => ParseOverrides(LocalizationOverrides.Value);

            m_harmony = new Harmony(GUID);
            m_harmony.PatchAll(typeof(Plugin).Assembly);
            int patched = 0;
            foreach (var m in m_harmony.GetPatchedMethods()) patched++;
            Log.LogInfo(NAME + " " + VERSION + " loaded. Unity " + Application.unityVersion + ", Harmony patched methods: " + patched
                + ", localization overrides: " + Overrides.Count + ", fixedDeltaTime=" + Time.fixedDeltaTime);
        }

        private void OnDestroy()
        {
            SpeedController.Restore("plugin destroyed");
            if (m_harmony != null) m_harmony.UnpatchSelf();
        }

        private static void ParseOverrides(string raw)
        {
            Overrides.Clear();
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string pair in raw.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                string key = pair.Substring(0, eq).Trim();
                string value = pair.Substring(eq + 1).Trim();
                if (key.Length > 0) Overrides[key] = value;
            }
        }

        private void OnGUI()
        {
            MassAimOverlay.Draw();
        }

        private void Update()
        {
            MassAim.Tick();
            if (Input.GetKeyDown(PanicKey.Value))
            {
                Log.LogWarning("Panic key: " + SpeedController.Describe() + ", game status=" + Game.StatusOrNone()
                    + ", input=" + Game.InputStatusString());
                SpeedController.Restore("panic key");
            }

            UpdateSpeed();
            UpdateHotkeys();
            UpdateBuildingHotkeys();
            UpdateViewHotkeys();
            LogLocalizationKeysOnce();
        }

        /// <summary>Number keys call the view bar's own button handlers, exactly like the game's (unbound) Rewired view actions would.</summary>
        private void UpdateViewHotkeys()
        {
            if (!ViewKeysEnabled.Value) return;
            int view = 0;
            if (Input.GetKeyDown(OverviewKey.Value)) view = 1;
            else if (Input.GetKeyDown(BuildViewKey.Value)) view = 2;
            else if (Input.GetKeyDown(IntelViewKey.Value)) view = 3;
            else if (Input.GetKeyDown(TargetingViewKey.Value)) view = 4;
            else if (Input.GetKeyDown(TechViewKey.Value)) view = 5;
            if (view == 0) return;
            if (!Game.IsAlive(typeof(InputManager)) || !Game.IsAlive(typeof(ScreenManager)) || !Game.IsAlive(typeof(GameManager))) return;
            if (InputManager.CurrentInputActionState != "Gameplay") return;
            if (InputManager.CurrentInputStatus != InputManager.InputManagerStateEnum.ReadInput) return;
            if (!GameManager.ShouldUserInterfaceBeInterctive) return;
            if (!ScreenManager.IsScreenOpen("ViewcontrolsOverlay")) return;
            ViewcontrolsOverlay bar = ScreenManager.GetScreenReference("ViewcontrolsOverlay") as ViewcontrolsOverlay;
            if (bar == null) return;
            switch (view)
            {
                case 1: bar.Button_Overview(); break;
                case 2: bar.Button_Buildview(); break;
                case 3: bar.Button_Intelligenceview(); break;
                case 4: bar.Button_Targetingview(); break;
                case 5:
                    // The tech button is hidden when research is unavailable (all unlocked / spectator); mirror that.
                    if (bar.TechviewSelected != null && bar.TechviewSelected.transform.parent.gameObject.activeInHierarchy) bar.Button_Techview();
                    break;
            }
        }

        private void UpdateBuildingHotkeys()
        {
            if (!BuildingCycleEnabled.Value) return;
            bool prev = Input.GetKeyDown(PreviousBuildingKey.Value);
            bool next = Input.GetKeyDown(NextBuildingKey.Value);
            if (!prev && !next) return;
            if (!Game.IsAlive(typeof(InputManager)) || !Game.IsAlive(typeof(ScreenManager)) || !Game.IsAlive(typeof(GameManager))) return;
            // Renaming a building switches the input state to "Chat", so typing into that field never cycles buildings.
            if (InputManager.CurrentInputActionState != "Gameplay") return;
            if (InputManager.CurrentInputStatus != InputManager.InputManagerStateEnum.ReadInput) return;
            if (!GameManager.ShouldUserInterfaceBeInterctive) return;
            if (!ScreenManager.IsScreenOpen("BuildingInfoPopup")) return;
            BuildingInfoPopup popup = ScreenManager.GetScreenReference("BuildingInfoPopup") as BuildingInfoPopup;
            if (popup == null || popup.Building == null) return;
            if (prev) popup.Button_PreviousStructure(); else popup.Button_NextStructure();
        }


        private void UpdateSpeed()
        {
            GameManager.GameManagerStatusEnum status = Game.StatusOrNone();
            bool playing = status == GameManager.GameManagerStatusEnum.DisplayActionphase;

            if (!playing || !FastForwardEnabled.Value || Game.IsOnline())
            {
                // Belt and braces: never leave a speed applied outside action-phase playback.
                SpeedController.Restore("not in action phase playback");
                return;
            }

            float desired = SpeedController.AutoSpeed;
            if (Input.GetKey(HoldToFastForwardKey.Value)) desired = HoldSpeed.Value;
            if (desired > 1f) SpeedController.Apply(desired);
            else SpeedController.Restore("desired speed is 1");
        }

        private void UpdateHotkeys()
        {
            if (!HotkeysEnabled.Value) return;
            bool pressed = Input.GetKeyDown(EndTurnKey.Value) || (EndTurnKeyAlt.Value != KeyCode.None && Input.GetKeyDown(EndTurnKeyAlt.Value));
            if (!pressed) return;
            if (!Game.IsAlive(typeof(InputManager)) || !Game.IsAlive(typeof(ScreenManager))) return;
            if (InputManager.CurrentInputActionState != "Gameplay") return;

            // Hotseat "next player" dialog: it blocks input until OK is clicked, so it is checked before the ReadInput gate.
            TurnPhasesOverlay phases = ScreenManager.GetScreenReference("TurnPhasesOverlay") as TurnPhasesOverlay;
            if (phases != null && phases.TurnStartHotseat != null && phases.TurnStartHotseat.activeInHierarchy)
            {
                Log.LogInfo("Hotkey: hotseat OK");
                phases.Button_OK();
                return;
            }

            if (InputManager.CurrentInputStatus != InputManager.InputManagerStateEnum.ReadInput) return;
            if (Game.StatusOrNone() != GameManager.GameManagerStatusEnum.PlayerTurn) return;
            if (Interplanetary.GameEngine.PlayerManager.CurrentPlayer == null) return;

            EndturnOverlay endturn = ScreenManager.GetScreenReference("EndturnOverlay") as EndturnOverlay;
            if (endturn == null || endturn.EndTurnButton == null) return;
            // Mirror what a mouse click needs: the button must be visible and enabled (the game toggles both during targeting).
            if (!endturn.EndTurnButton.gameObject.activeInHierarchy || !endturn.EndTurnButton.interactable) return;

            Log.LogInfo("Hotkey: End Turn");
            endturn.Button_EndTurn();
        }

        private void LogLocalizationKeysOnce()
        {
            if (m_localizationKeysLogged) return;
            string needle = LogLocalizationKeysContaining.Value;
            if (string.IsNullOrEmpty(needle)) { m_localizationKeysLogged = true; return; }
            if (!Game.IsAlive(typeof(LocalizationManager))) return;
            // The language key is only valid once the user settings have been applied, which is after this plugin's Awake.
            if (!Game.InGameplay()) return;
            m_localizationKeysLogged = true;
            try
            {
                List<LocalizationItem> items = LocalizationManager.GetAllAvailableLocalizationItemsForLanguage(LocalizationManager.CurrentLanguage);
                int hits = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].ID.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    hits++;
                    Log.LogInfo("Localization key: " + items[i].ID + " = \"" + items[i].Value + "\"");
                }
                Log.LogInfo("Localization keys containing '" + needle + "': " + hits + " (language " + LocalizationManager.CurrentLanguage + ")");
            }
            catch (Exception ex)
            {
                Log.LogWarning("Could not enumerate localization keys: " + ex.Message);
            }
        }
    }

    /// <summary>Owns Time.timeScale changes: remembers what it found, only ever restores that value.</summary>
    internal static class SpeedController
    {
        /// <summary>Speed chosen when the current action phase started (1 = untouched). Reset when playback ends.</summary>
        internal static float AutoSpeed = 1f;

        private static bool s_applied;
        private static float s_saved = 1f;
        private static float s_current = 1f;

        internal static void Apply(float scale)
        {
            if (!s_applied)
            {
                s_saved = Time.timeScale;
                s_applied = true;
            }
            if (Math.Abs(Time.timeScale - scale) > 0.001f)
            {
                Time.timeScale = scale;
                s_current = scale;
                Plugin.Log.LogInfo("timeScale -> " + scale);
            }
        }

        internal static void Restore(string reason)
        {
            if (!s_applied) return;
            Time.timeScale = s_saved;
            s_applied = false;
            Plugin.Log.LogInfo("timeScale restored to " + s_saved + " (" + reason + ")");
        }

        internal static string Describe()
        {
            return "applied=" + s_applied + " saved=" + s_saved + " current=" + s_current + " auto=" + AutoSpeed + " Time.timeScale=" + Time.timeScale;
        }
    }

    /// <summary>Null-safe access to the game's static singletons, which are nulled when a scene unloads.</summary>
    internal static class Game
    {
        private static readonly Dictionary<Type, System.Reflection.FieldInfo> s_instanceFields = new Dictionary<Type, System.Reflection.FieldInfo>();

        internal static bool IsAlive(Type singletonType)
        {
            System.Reflection.FieldInfo f;
            if (!s_instanceFields.TryGetValue(singletonType, out f))
            {
                f = AccessTools.Field(singletonType, "m_instance");
                s_instanceFields[singletonType] = f;
            }
            if (f == null) return false;
            object inst = f.GetValue(null);
            // UnityEngine.Object overrides == null for destroyed objects.
            UnityEngine.Object uo = inst as UnityEngine.Object;
            return uo != null ? (bool)uo : inst != null;
        }

        internal static GameManager.GameManagerStatusEnum StatusOrNone()
        {
            return IsAlive(typeof(GameManager)) ? GameManager.CurrentManagerStatus : GameManager.GameManagerStatusEnum.None;
        }

        /// <summary>True once a game scene is loaded and the engine is reading gameplay input.</summary>
        internal static bool InGameplay()
        {
            return IsAlive(typeof(GameManager)) && IsAlive(typeof(InputManager))
                && InputManager.CurrentInputActionState == "Gameplay"
                && GameManager.CurrentManagerStatus != GameManager.GameManagerStatusEnum.None;
        }

        internal static bool IsOnline()
        {
            return IsAlive(typeof(GameManager)) && GameManager.OnlineGame;
        }

        internal static string InputStatusString()
        {
            if (!IsAlive(typeof(InputManager))) return "no InputManager";
            return InputManager.CurrentInputStatus + "/" + InputManager.CurrentInputActionState;
        }
    }
}
