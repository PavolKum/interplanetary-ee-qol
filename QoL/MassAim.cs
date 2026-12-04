using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Interplanetary.Prefabs;
using Interplanetary.Screens;
using Interplanetary.Screens.Components;
using Interplanetary.Util;
using Interplanetary.Views;
using Interplanetary.Weapons;
using Interplanetary.Messages.Gameplay.Weapons;
using UnityEngine;

namespace InterplanetaryQoL
{
    /// <summary>
    /// Mass aim for lock-on weapons (Missile, MIRV, Nuclear Missile).
    /// The game asks for two clicks per weapon (the launch direction, then the planet to lock onto) plus a click on the
    /// next weapon. With this on, the planet is remembered: the aim click finishes the weapon at once, and the next ready
    /// weapon of the same type starts aiming. Clicking with the cursor on another enemy planet moves the lock there.
    /// Everything goes through the same calls as the mouse clicks it replaces.
    /// </summary>
    internal static class MassAim
    {
        /// <summary>The planet the last lock-on weapon was locked onto, per session. Checked against the live enemy list before use.</summary>
        internal static CelestialBody LockedPlanet;

        /// <summary>Weapon button to start on the next frame (never inside the game's own message handler).</summary>
        internal static TargetingOverlayWeaponButtonComponent PendingNext;

        internal static bool Applies(WeaponGameplayData weapon)
        {
            return weapon != null && !weapon.IsLaser && weapon.TargetingModule != null && weapon.TargetingModule.HasLockOn;
        }

        /// <summary>Pure choice of the lock: the enemy planet under the cursor wins, else the remembered one if it is still an enemy in play.</summary>
        internal static T ChooseLock<T>(T hovered, T remembered, IList<T> enemies) where T : class
        {
            if (enemies == null) return null;
            if (hovered != null && enemies.Contains(hovered)) return hovered;
            if (remembered != null && enemies.Contains(remembered)) return remembered;
            return null;
        }

        /// <summary>Pure choice of the next weapon: the first index after <paramref name="current"/>, wrapping, that is ready.</summary>
        internal static int NextReady(int current, int count, Func<int, bool> ready)
        {
            if (count <= 0 || ready == null) return -1;
            for (int step = 1; step <= count; step++)
            {
                int i = ((current < 0 ? -1 : current) + step) % count;
                if (i == current) continue;
                if (ready(i)) return i;
            }
            return -1;
        }

        /// <summary>Called from Plugin.Update: start the queued weapon exactly as a click on its row would.</summary>
        internal static void Tick()
        {
            TargetingOverlayWeaponButtonComponent next = PendingNext;
            if (next == null) return;
            PendingNext = null;
            try
            {
                if (!Plugin.MassAimAutoNext.Value || !next.isActiveAndEnabled) return;
                if (next.Result == null || next.Result.IsFirstPhaseTargeted || !next.CanShootWeapon) return;
                next.Button_SelectWeapon();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Mass aim: starting the next weapon failed: " + ex);
            }
        }
    }

    /// <summary>Remember every planet a lock-on weapon is locked onto, whichever way it was chosen.</summary>
    [HarmonyPatch(typeof(PhaseOneTargetingLogic), "completeTargeting")]
    internal static class MassAimRememberPatch
    {
        private static readonly FieldInfo s_weapon = AccessTools.Field(typeof(TargetingPhaseLogic), "m_weaponBeingTargeted");

        // Parameter name must match the original: completeTargeting(CelestialBody targetPlanet).
        private static void Prefix(PhaseOneTargetingLogic __instance, CelestialBody targetPlanet)
        {
            try
            {
                if (targetPlanet == null) return;
                if (MassAim.Applies(s_weapon.GetValue(__instance) as WeaponGameplayData)) MassAim.LockedPlanet = targetPlanet;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Mass aim: remembering the lock failed: " + ex);
            }
        }
    }

    /// <summary>The aim click of a lock-on weapon: finish with the planet under the cursor or the remembered one.</summary>
    [HarmonyPatch(typeof(PhaseOneTargetingLogic), nameof(PhaseOneTargetingLogic.HandleInput))]
    internal static class MassAimClickPatch
    {
        private static readonly Type T = typeof(PhaseOneTargetingLogic);
        private static readonly FieldInfo s_weapon = AccessTools.Field(typeof(TargetingPhaseLogic), "m_weaponBeingTargeted");
        private static readonly FieldInfo s_isTargeting = AccessTools.Field(T, "m_isTargeting");
        private static readonly FieldInfo s_isSelectingPlanet = AccessTools.Field(T, "m_isSelectingPlanet");
        private static readonly FieldInfo s_isValidTrajectory = AccessTools.Field(T, "m_isValidTrajectory");
        private static readonly FieldInfo s_enemyPlanets = AccessTools.Field(T, "m_enemyPlanets");
        private static readonly FieldInfo s_targetPlanet = AccessTools.Field(T, "m_targetPlanet");
        private static readonly MethodInfo s_complete = AccessTools.Method(T, "completeTargeting");

        private static bool Prefix(PhaseOneTargetingLogic __instance)
        {
            if (!Plugin.MassAimEnabled.Value) return true;
            try
            {
                if (Input.GetKey(Plugin.MassAimPickPlanetKey.Value)) return true;            // held: the game's own two-click flow
                if (UIHoverManager.Key.TargetingUI.IsHovering() || UIHoverManager.Key.EndTurnUI.IsHovering()) return true;
                if (!(bool)s_isTargeting.GetValue(__instance)) return true;
                var weapon = s_weapon.GetValue(__instance) as WeaponGameplayData;
                if (!MassAim.Applies(weapon)) return true;
                if (!(bool)s_isValidTrajectory.GetValue(__instance)) return true;            // the game shows "invalid angle"
                if ((bool)s_isSelectingPlanet.GetValue(__instance)) return true;             // already asking for a planet

                var enemies = s_enemyPlanets.GetValue(__instance) as List<CelestialBody>;
                CelestialBody hovered = PlanetUnderCursor(enemies);
                CelestialBody planet = MassAim.ChooseLock(hovered, MassAim.LockedPlanet, enemies);
                if (planet == null) return true;                                             // nothing remembered: the game asks

                s_targetPlanet.SetValue(__instance, null);
                Plugin.Log.LogInfo("Mass aim: " + weapon.WeaponData.type.Value + " locked onto "
                    + (planet.Player != null ? planet.Player.UserNickName : planet.name) + (hovered == planet ? " (clicked)" : " (remembered)"));
                s_complete.Invoke(__instance, new object[] { planet });
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Mass aim click failed, falling through to the game's own flow: " + ex);
                return true;
            }
        }

        /// <summary>The enemy planet whose disc contains the cursor on the game plane, or null. Same plane raycast as the game's aim line.</summary>
        internal static CelestialBody PlanetUnderCursor(List<CelestialBody> enemies)
        {
            if (enemies == null || Camera.main == null) return null;
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, Camera.main.farClipPlane, 512)) return null;
            CelestialBody best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                CelestialBody body = enemies[i];
                if (body == null) continue;
                float dx = body.transform.position.x - hit.point.x;
                float dz = body.transform.position.z - hit.point.z;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance <= body.Radius * Plugin.MassAimPlanetClickRadius.Value && distance < bestDistance)
                {
                    best = body;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }

    /// <summary>When a lock-on weapon's aim is completed by hand, queue the next ready weapon of the same type.</summary>
    [HarmonyPatch(typeof(TargetingOverlay), "weaponTargetingMessage")]
    internal static class MassAimNextPatch
    {
        private static readonly FieldInfo s_allWeapons = AccessTools.Field(typeof(TargetingOverlay), "m_allWeapons");
        private static readonly FieldInfo s_quick = AccessTools.Field(typeof(TargetingOverlay), "m_isQuickTargeting");
        private static readonly FieldInfo s_second = AccessTools.Field(typeof(TargetingOverlay), "m_secondPhaseTargeting");

        // Parameter name must match the original: weaponTargetingMessage(WeaponTargetingPhaseMessage message).
        private static void Postfix(TargetingOverlay __instance, WeaponTargetingPhaseMessage message)
        {
            if (!Plugin.MassAimEnabled.Value || !Plugin.MassAimAutoNext.Value || message == null) return;
            try
            {
                if (message.WeaponState != WeaponTargetingPhaseMessage.TargetingWeaponState.Completed) return;
                if (message.TargetingPhase != WeaponTargetingPhase.FirstPhaseTargeting || !MassAim.Applies(message.Weapon)) return;
                if ((bool)s_quick.GetValue(__instance) || (bool)s_second.GetValue(__instance)) return;   // the game is already walking the list

                var all = s_allWeapons.GetValue(__instance) as List<TargetingOverlayWeaponButtonComponent>;
                if (all == null) return;
                string type = message.Weapon.WeaponData.type.Value;
                int current = -1;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] != null && all[i].Weapon == message.Weapon) { current = i; break; }
                }
                int next = MassAim.NextReady(current, all.Count, i =>
                {
                    TargetingOverlayWeaponButtonComponent b = all[i];
                    return b != null && b.Weapon != null && b.Weapon != message.Weapon
                        && b.Weapon.WeaponData.type.Value == type
                        && b.Result != null && !b.Result.IsFirstPhaseTargeted && b.CanShootWeapon;
                });
                MassAim.PendingNext = next >= 0 ? all[next] : null;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Mass aim: choosing the next weapon failed: " + ex);
            }
        }
    }
}
