using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Interplanetary.Prefabs;
using Interplanetary.Util;
using Interplanetary.Views;
using Interplanetary.Weapons;
using UnityEngine;

namespace InterplanetaryQoL
{
    /// <summary>
    /// Shows which planet the next missile will lock onto: a gold ring and "LOCKED name" on the remembered planet while a
    /// lock-on weapon is being aimed, and a dashed pink ring with "CLICK TO LOCK name" on another enemy planet under the
    /// cursor, which is the planet a click there would move the lock to.
    /// </summary>
    internal static class MassAimOverlay
    {
        /// <summary>The game's first-phase targeting logic, captured when it starts aiming a weapon.</summary>
        internal static PhaseOneTargetingLogic Logic;

        private static readonly Type T = typeof(PhaseOneTargetingLogic);
        private static readonly FieldInfo s_weapon = AccessTools.Field(typeof(TargetingPhaseLogic), "m_weaponBeingTargeted");
        private static readonly FieldInfo s_isTargeting = AccessTools.Field(T, "m_isTargeting");
        private static readonly FieldInfo s_isSelectingPlanet = AccessTools.Field(T, "m_isSelectingPlanet");
        private static readonly FieldInfo s_enemyPlanets = AccessTools.Field(T, "m_enemyPlanets");

        private static readonly Color Gold = new Color(0.93f, 0.74f, 0.30f, 1f);
        private static readonly Color Pink = new Color(0.95f, 0.38f, 0.64f, 1f);

        private static Texture2D s_ring, s_dashed;
        private static GUIStyle s_label, s_hint;
        private static bool s_failed;

        internal static void Draw()
        {
            if (s_failed || Logic == null || !Plugin.MassAimEnabled.Value || !Plugin.MassAimShowLock.Value) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            try
            {
                if (!Game.InGameplay() || Camera.main == null) return;
                if (!(bool)s_isTargeting.GetValue(Logic)) return;
                if (!MassAim.Applies(s_weapon.GetValue(Logic) as WeaponGameplayData)) return;
                var enemies = s_enemyPlanets.GetValue(Logic) as List<CelestialBody>;
                if (enemies == null) return;

                bool byHand = (bool)s_isSelectingPlanet.GetValue(Logic) || Input.GetKey(Plugin.MassAimPickPlanetKey.Value);
                CelestialBody locked = MassAim.ChooseLock(null, MassAim.LockedPlanet, enemies);
                CelestialBody hovered = null;
                if (!byHand && !UIHoverManager.Key.TargetingUI.IsHovering() && !UIHoverManager.Key.EndTurnUI.IsHovering())
                {
                    hovered = MassAimClickPatch.PlanetUnderCursor(enemies);
                }

                EnsureAssets();
                if (hovered != null && hovered != locked) Ring(hovered, Pink, s_dashed, "CLICK TO LOCK  " + Name(hovered));
                if (locked != null && !byHand) Ring(locked, Gold, s_ring, "LOCKED  " + Name(locked));

                string hint = byHand ? "Pick the planet to lock onto"
                    : locked != null ? "Missile lock: " + Name(locked) + "   |   click on another planet to move it   |   hold " + Plugin.MassAimPickPlanetKey.Value + " to pick by hand"
                    : "No lock yet: aim, then pick a planet. Later missiles reuse it.";
                Shadowed(new Rect(0f, Plugin.MassAimHintY.Value, Screen.width, 24f), hint, s_hint, locked != null && !byHand ? Gold : Color.white);
            }
            catch (Exception ex)
            {
                s_failed = true;   // never spam the log from a per-frame draw
                Plugin.Log.LogError("Mass aim overlay failed and is switched off for this session: " + ex);
            }
        }

        private static string Name(CelestialBody body)
        {
            return body.Player != null && !string.IsNullOrEmpty(body.Player.UserNickName) ? body.Player.UserNickName : body.name;
        }

        private static void Ring(CelestialBody body, Color colour, Texture2D texture, string text)
        {
            Camera cam = Camera.main;
            Vector3 centre = cam.WorldToScreenPoint(body.transform.position);
            if (centre.z <= 0f) return;
            Vector3 edge = cam.WorldToScreenPoint(body.transform.position + cam.transform.right * body.Radius);
            float radius = Mathf.Max(Mathf.Abs(edge.x - centre.x) * 1.45f, 26f);
            float x = centre.x, y = Screen.height - centre.y;

            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(new Rect(x - radius, y - radius, radius * 2f, radius * 2f), texture);
            GUI.color = old;
            Shadowed(new Rect(x - 200f, y + radius + 4f, 400f, 24f), text, s_label, colour);
        }

        private static void Shadowed(Rect rect, string text, GUIStyle style, Color colour)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            GUI.color = colour;
            GUI.Label(rect, text, style);
            GUI.color = old;
        }

        private static void EnsureAssets()
        {
            if (s_ring == null) s_ring = MakeRing(false);
            if (s_dashed == null) s_dashed = MakeRing(true);
            if (s_label == null)
            {
                s_label = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = false };
                s_label.normal.textColor = Color.white;
                s_hint = new GUIStyle(s_label) { fontSize = 14 };
            }
        }

        /// <summary>A white anti-aliased ring (tinted when drawn); the dashed one has 16 gaps.</summary>
        private static Texture2D MakeRing(bool dashed)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float half = size / 2f, outer = half - 1f, inner = outer - 7f;
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float dx = px + 0.5f - half, dy = py + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(Mathf.Min(d - inner, outer - d) + 0.5f);
                    if (dashed && alpha > 0f)
                    {
                        float turn = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) * 16f;
                        if (turn - Mathf.Floor(turn) > 0.6f) alpha = 0f;
                    }
                    pixels[py * size + px] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

    /// <summary>Capture the targeting logic when it starts aiming, so the overlay can read its state.</summary>
    [HarmonyPatch(typeof(PhaseOneTargetingLogic), nameof(PhaseOneTargetingLogic.StartTargeting))]
    internal static class MassAimOverlayStartPatch
    {
        private static void Postfix(PhaseOneTargetingLogic __instance)
        {
            MassAimOverlay.Logic = __instance;
        }
    }
}
