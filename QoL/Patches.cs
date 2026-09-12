using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Interplanetary.GameEngine;
using Interplanetary.GameEngine.Actionphase;
using Interplanetary.Messages.Network;
using Interplanetary.PlayerDataManagement;
using TJR_Engine.LocalizationManagement;

namespace InterplanetaryQoL
{
    /// <summary>After the game starts playing back an action phase, decide the playback speed for this turn.</summary>
    [HarmonyPatch(typeof(ActionphaseManager), nameof(ActionphaseManager.StartActionphase))]
    internal static class StartActionphasePatch
    {
        private static readonly FieldInfo s_instance = AccessTools.Field(typeof(ActionphaseManager), "m_instance");
        private static readonly FieldInfo s_status = AccessTools.Field(typeof(ActionphaseManager), "m_currentActionphaseStatus");
        private static readonly FieldInfo s_shootEvents = AccessTools.Field(typeof(ActionphaseManager), "m_actionphaseProjectileShootEventList");
        private static readonly FieldInfo s_laserEvents = AccessTools.Field(typeof(ActionphaseManager), "m_actionphaseWeaponShotAndHitEventList");

        // Parameter name must match the original: StartActionphase(ActionphaseResultsMessage actionphaseResults).
        private static void Postfix(ActionphaseResultsMessage actionphaseResults)
        {
            SpeedController.AutoSpeed = 1f;
            try
            {
                if (!Plugin.FastForwardEnabled.Value || Game.IsOnline()) return;
                object manager = s_instance.GetValue(null);
                if (manager == null) return;
                var status = (ActionphaseManager.ActionphaseStatusEnum)s_status.GetValue(manager);
                if (status != ActionphaseManager.ActionphaseStatusEnum.Playing) return;

                // Humans at this keyboard. AI players also carry LocalPlayer=true, so AIPlayer must be excluded (as the game itself does).
                var humanIds = new HashSet<int>();
                List<PlayerData> players = PlayerManager.PlayerList;
                if (players != null)
                {
                    for (int i = 0; i < players.Count; i++)
                    {
                        if (players[i].LocalPlayer && !players[i].AIPlayer) humanIds.Add(players[i].PlayerID);
                    }
                }

                bool humanFired = false;
                int shots = 0, lasers = 0;
                var shootEvents = s_shootEvents.GetValue(manager) as List<ActionphaseProjectileShootEvent>;
                if (shootEvents != null)
                {
                    shots = shootEvents.Count;
                    for (int i = 0; i < shootEvents.Count && !humanFired; i++)
                    {
                        if (humanIds.Contains(shootEvents[i].PlayerNetworkID)) humanFired = true;
                    }
                }
                var laserEvents = s_laserEvents.GetValue(manager) as List<ActionphaseWeaponShotAndHitEvent>;
                if (laserEvents != null)
                {
                    lasers = laserEvents.Count;
                    for (int i = 0; i < laserEvents.Count && !humanFired; i++)
                    {
                        if (humanIds.Contains(laserEvents[i].PlayerId)) humanFired = true;
                    }
                }

                SpeedController.AutoSpeed = humanFired ? Plugin.SpeedWhenHumanFired.Value : Plugin.SpeedWhenHumanIdle.Value;
                Plugin.Log.LogInfo("Action phase start: turn " + (actionphaseResults != null ? actionphaseResults.ActionphaseTurn.ToString() : "?")
                    + ", projectiles=" + shots + ", weaponShots=" + lasers + ", humanFired=" + humanFired + ", autoSpeed=" + SpeedController.AutoSpeed);
            }
            catch (Exception ex)
            {
                SpeedController.AutoSpeed = 1f;
                Plugin.Log.LogError("StartActionphase postfix failed, staying at vanilla speed: " + ex);
            }
        }
    }

    /// <summary>If playback throws, restore the time scale before the exception propagates.</summary>
    [HarmonyPatch(typeof(ActionphaseManager), "FixedUpdate")]
    internal static class ActionphaseFixedUpdatePatch
    {
        private static Exception Finalizer(Exception __exception)
        {
            if (__exception != null)
            {
                SpeedController.AutoSpeed = 1f;
                SpeedController.Restore("exception in ActionphaseManager.FixedUpdate");
            }
            return __exception;
        }
    }

    /// <summary>Primary reset: the moment the game leaves action-phase playback, give the time scale back.</summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ChangeGameManagerStatus))]
    internal static class ChangeGameManagerStatusPatch
    {
        // Parameter name must match the original: ChangeGameManagerStatus(GameManagerStatusEnum newGameStatus).
        private static void Prefix(GameManager.GameManagerStatusEnum newGameStatus)
        {
            if (newGameStatus == GameManager.GameManagerStatusEnum.DisplayActionphase) return;
            SpeedController.AutoSpeed = 1f;
            SpeedController.Restore("game status -> " + newGameStatus);
        }
    }

    /// <summary>
    /// One-click upgrades: if the selected slot is already occupied (the game would only show "slot already used"),
    /// switch the popup to the first empty slot first, exactly as clicking that slot would, then let the original install into it.
    /// </summary>
    [HarmonyPatch(typeof(Interplanetary.Screens.BuildingUpgradePopup), nameof(Interplanetary.Screens.BuildingUpgradePopup.Button_SelectUpgrade))]
    internal static class SelectUpgradePatch
    {
        private static readonly FieldInfo s_locked = AccessTools.Field(typeof(Interplanetary.Screens.BuildingUpgradePopup), "m_lockedSlot");
        private static readonly FieldInfo s_selected = AccessTools.Field(typeof(Interplanetary.Screens.BuildingUpgradePopup), "m_currentlySelectedSlot");
        private static readonly FieldInfo s_building = AccessTools.Field(typeof(Interplanetary.Screens.BuildingUpgradePopup), "m_building");
        private static readonly FieldInfo s_popupSlots = AccessTools.Field(typeof(Interplanetary.Screens.BuildingUpgradePopup), "UpgradeSlots");
        private static readonly FieldInfo s_infoSlots = AccessTools.Field(typeof(Interplanetary.Screens.BuildingInfoPopup), "UpgradeSlots");

        // Parameter name must match the original: Button_SelectUpgrade(BuildingUpgradeButtonComponent upgradeComponent).
        private static void Prefix(Interplanetary.Screens.BuildingUpgradePopup __instance, Interplanetary.Screens.Components.BuildingUpgradeButtonComponent upgradeComponent)
        {
            if (!Plugin.AutoPickEmptySlot.Value || upgradeComponent == null) return;
            try
            {
                if (!(bool)s_locked.GetValue(__instance)) return;
                var building = s_building.GetValue(__instance) as Interplanetary.Prefabs.BaseBuilding;
                if (building == null || building.Upgrades == null) return;
                List<Interplanetary.GameDataFiles.UpgradeData> current = building.Upgrades.CurrentUpgrades;
                if (current == null) return;

                int selected = (int)s_selected.GetValue(__instance);
                int emptySlot = -1;
                for (int i = 0; i < current.Count; i++)
                {
                    if (current[i] == null) { emptySlot = i + 1; break; }
                }
                if (emptySlot < 0 || emptySlot == selected) return;

                bool switched = false;
                // Normal case: the slot buttons live on the building info popup; clicking one there re-initialises this popup synchronously.
                if (Game.IsAlive(typeof(TJR_Engine.ScreenManagement.ScreenManager)) && TJR_Engine.ScreenManagement.ScreenManager.IsScreenOpen("BuildingInfoPopup"))
                {
                    var info = TJR_Engine.ScreenManagement.ScreenManager.GetScreenReference("BuildingInfoPopup") as Interplanetary.Screens.BuildingInfoPopup;
                    if (info != null && info.Building == building)
                    {
                        var slot = FindSlot(s_infoSlots.GetValue(info) as List<Interplanetary.Screens.Components.BuildingInfoUpgradeButtonComponent>, emptySlot);
                        if (slot != null && slot.SelectHighlight != null && !slot.SelectHighlight.activeSelf)
                        {
                            info.Button_ToggleUpgradePanel(slot);
                            switched = true;
                        }
                    }
                }
                // Targeting-view case: this popup shows its own slot buttons.
                if (!switched)
                {
                    var slot = FindSlot(s_popupSlots.GetValue(__instance) as List<Interplanetary.Screens.Components.BuildingInfoUpgradeButtonComponent>, emptySlot);
                    if (slot != null)
                    {
                        __instance.Button_SelectUpgradeSlot(slot);
                        switched = true;
                    }
                }

                int now = (int)s_selected.GetValue(__instance);
                Plugin.Log.LogInfo("Upgrade click on occupied slot " + selected + ": switched=" + switched + ", selected slot now " + now + " (empty slot " + emptySlot + ")");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("SelectUpgrade prefix failed, falling through to vanilla behaviour: " + ex);
            }
        }

        private static Interplanetary.Screens.Components.BuildingInfoUpgradeButtonComponent FindSlot(List<Interplanetary.Screens.Components.BuildingInfoUpgradeButtonComponent> slots, int slotId)
        {
            if (slots == null) return null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].SlotId == slotId) return slots[i];
            }
            return null;
        }
    }

    /// <summary>Text overrides. Short-circuits the original for overridden keys.</summary>
    [HarmonyPatch(typeof(LocalizationManager), nameof(LocalizationManager.GetLocalizedString))]
    internal static class GetLocalizedStringPatch
    {
        // Parameter name must match the original: GetLocalizedString(string localizationStringKey).
        private static bool Prefix(string localizationStringKey, ref string __result)
        {
            string replacement;
            if (localizationStringKey != null && Plugin.Overrides.TryGetValue(localizationStringKey, out replacement))
            {
                __result = replacement;
                return false;
            }
            return true;
        }
    }
}
