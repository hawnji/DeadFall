using Deadfall.Core;
using Deadfall.Player;
using UnityEngine;

namespace Deadfall.UI
{
    /// <summary>
    /// The Settings window (M13), opened from the pause screen: volumes, mouse, field of view, frame rate, quality
    /// and window mode, plus a Keybinds tab for keyboard and mouse controls. Changes apply live and are saved when the window closes (Done, or Esc back to the game).
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private const string Owner = "settings";
        private static readonly int[] Caps = { 0, 30, 60, 90, 120, 144, 165, 240 };

        private ISettingsService _settings;
        private PlayerCursorLock _cursor;
        private bool _open;
        private enum Tab { General, Graphics, Keybinds }
        private System.Collections.Generic.List<Vector2Int> _sizes;
        private static readonly int[] Scales = { 50, 60, 70, 80, 90, 100, 110, 125, 150 };
        private Tab _tab;
        /// <summary>The action waiting for a key press, or null.</summary>
        private string _capturing;
        private int _captureFrame;
        private string _captureNote = string.Empty;

        public bool IsOpen => _open;

        public void Bind(PlayerCursorLock cursor)
        {
            _cursor = cursor;
            ServiceRegistry.TryGet(out _settings);
        }

        public void Open()
        {
            if (_settings == null && !ServiceRegistry.TryGet(out _settings)) return;
            if (!UiModal.TryOpen(Owner)) return;
            _sizes = DisplayOptions.Sizes(DisplayOptions.Desktop, Screen.resolutions);
            _open = true;
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            StopCapture();
            UiModal.Close(Owner);
            _settings?.Save();
        }

        private void Update()
        {
            // Esc relocks the cursor and resumes; take the window down with it.
            if (_open && _cursor != null && _cursor.IsLocked) Close();
        }

        private void OnDisable() => Close();

        private void OnGUI()
        {
            if (!_open || _settings == null) return;
            GameSettings s = _settings.Current;
            HudKit.Begin();
            GUI.depth = -20;
            Rect c = HudKit.Window(760f, 720f, "SETTINGS", BuildInfo.Label);
            bool changed = false;
            float colW = (c.width - 40f) * 0.5f;
            float lx = c.x, rx = c.x + colW + 40f;
            if (HudKit.Button(new Rect(c.x, c.y, 160f, 34f), "General", on: _tab == Tab.General, size: 14)) { _tab = Tab.General; StopCapture(); }
            if (HudKit.Button(new Rect(c.x + 170f, c.y, 160f, 34f), "Graphics", on: _tab == Tab.Graphics, size: 14)) { _tab = Tab.Graphics; StopCapture(); }
            if (HudKit.Button(new Rect(c.x + 340f, c.y, 160f, 34f), "Keybinds", on: _tab == Tab.Keybinds, size: 14)) _tab = Tab.Keybinds;
            float y = c.y + 52f;
            if (_tab == Tab.Keybinds)
            {
                changed |= DrawKeybinds(s, c, lx, rx, colW, y);
                FinishWindow(s, c, changed);
                return;
            }

            if (_tab == Tab.Graphics)
            {
                FinishWindow(s, c, DrawGraphics(s, c, lx, rx, colW, y));
                return;
            }

            HudKit.Section(new Rect(lx, y, colW, 22f), "Audio");
            y += 34f;
            changed |= Volume(lx, ref y, colW, "Master", ref s.MasterVolume);
            changed |= Volume(lx, ref y, colW, "Effects", ref s.EffectsVolume);
            changed |= Volume(lx, ref y, colW, "Music", ref s.AmbienceVolume);
            changed |= Volume(lx, ref y, colW, "Interface", ref s.InterfaceVolume);

            y = c.y + 52f;
            HudKit.Section(new Rect(rx, y, colW, 22f), "Controls");
            y += 34f;
            changed |= Number(rx, ref y, colW, "Mouse sensitivity", ref s.MouseSensitivity, 0.1f, 5f, s.MouseSensitivity.ToString("0.00"));
            changed |= Number(rx, ref y, colW, "Aim sensitivity", ref s.AimSensitivityMultiplier, 0.2f, 1.5f, $"{Mathf.RoundToInt(s.AimSensitivityMultiplier * 100f)}%");
            changed |= Toggle(rx, ref y, colW, "Invert look", ref s.InvertY);
            changed |= Toggle(rx, ref y, colW, "Damage numbers", ref s.DamageNumbers);
            FinishWindow(s, c, changed);
        }

        private bool DrawGraphics(GameSettings s, Rect c, float lx, float rx, float colW, float y)
        {
            if (_sizes[0] != DisplayOptions.Desktop)
                _sizes = DisplayOptions.Sizes(DisplayOptions.Desktop, Screen.resolutions);
            float y2 = y;
            HudKit.Section(new Rect(lx, y, colW, 22f), "Display");
            y += 34f;
            bool changed = Cycle(lx, ref y, colW, "Display mode", s.Windowed ? "Windowed" : "Borderless", true,
                () => s.Windowed = !s.Windowed);
            int index = DisplayOptions.Selection(s, _sizes);
            var size = _sizes[index];
            string label = $"{size.x} × {size.y}" + (index == 0 ? "  Native" : "");
            HudKit.Label(new Rect(lx, y, 130, 30), "Resolution", 14, HudKit.Text);
            float end = lx + colW;
            int step = 0;
            if (HudKit.Button(new Rect(end - 205, y, 30, 30), "<", enabled: _sizes.Count > 1)) step = -1;
            HudKit.Label(new Rect(end - 175, y, 145, 30), label, 13, HudKit.Text, TextAnchor.MiddleCenter);
            if (HudKit.Button(new Rect(end - 30, y, 30, 30), ">", enabled: _sizes.Count > 1)) step = 1;
            if (step != 0)
            {
                index = (index + step + _sizes.Count) % _sizes.Count;
                size = index == 0 ? Vector2Int.zero : _sizes[index];
                s.ResolutionWidth = size.x;
                s.ResolutionHeight = size.y;
                changed = true;
            }
            y += 40f;
            changed |= Number(lx, ref y, colW, "Field of view", ref s.FieldOfView, 70f, 110f, $"{Mathf.RoundToInt(s.FieldOfView)}°");
            s.FieldOfView = Mathf.Round(s.FieldOfView);

            HudKit.Section(new Rect(rx, y2, colW, 22f), "Frame rate");
            y2 += 34f;
            changed |= Toggle(rx, ref y2, colW, "VSync", ref s.VSync);
            changed |= Cycle(rx, ref y2, colW, "Frame rate cap", s.FrameRateCap > 0 ? $"{s.FrameRateCap} FPS" : "Unlimited", !s.VSync, () =>
            {
                int i = System.Array.IndexOf(Caps, s.FrameRateCap);
                s.FrameRateCap = Caps[(i + 1) % Caps.Length];
            });
            changed |= Toggle(rx, ref y2, colW, "Show FPS", ref s.ShowFps);
            y += 16f;
            HudKit.Section(new Rect(lx, y, colW, 22f), "Image quality");
            y += 34f;
            string[] levels = QualitySettings.names;
            int q = s.QualityLevel >= 0 && s.QualityLevel < levels.Length ? s.QualityLevel : QualitySettings.GetQualityLevel();
            changed |= Cycle(lx, ref y, colW, "Preset", levels.Length > 0 ? levels[q] : "Default", levels.Length > 1,
                () => s.QualityLevel = (q + 1) % levels.Length);
            changed |= Cycle(lx, ref y, colW, "Render scale", $"{s.RenderPercent}%", true,
                () => s.RenderPercent = Scales[(System.Array.IndexOf(Scales, s.RenderPercent) + 1) % Scales.Length]);
            changed |= Cycle(lx, ref y, colW, "Anti-aliasing", s.MsaaSamples == 1 ? "Off" : $"{s.MsaaSamples}× MSAA", true,
                () => s.MsaaSamples = s.MsaaSamples == 8 ? 1 : s.MsaaSamples * 2);

            y2 += 16f;
            HudKit.Section(new Rect(rx, y2, colW, 22f), "Current output");
            y2 += 34f;
            HudKit.Label(new Rect(rx, y2, colW, 30), $"{Screen.width} × {Screen.height} pixels", 18, HudKit.Text, head: true);
            if (HudKit.Button(new Rect(rx, y2 + 40, colW, 30), "Use native resolution", size: 14))
            {
                s.ResolutionWidth = s.ResolutionHeight = 0;
                s.RenderPercent = 100;
                s.Windowed = false;
                changed = true;
            }
            HudKit.Label(new Rect(rx, y2 + 81, colW, 66), "Native uses borderless mode at 100% scale. Lower the scale for more FPS or raise it for finer detail.", 13, HudKit.TextDim, TextAnchor.UpperLeft, wrap: true);
            HudKit.Label(new Rect(lx, y + 36, c.width, 44), Application.isEditor
                ? "Test display mode, resolution, render scale and MSAA in the standalone player."
                : "VSync overrides the frame rate cap. Changes apply immediately and save when you close Settings.",
                13, HudKit.TextDim, TextAnchor.UpperLeft, wrap: true);
            return changed;
        }

        private void FinishWindow(GameSettings s, Rect c, bool changed)
        {
            float by = c.yMax - 44f;
            if (HudKit.Button(new Rect(c.x, by, 200f, 40f), _tab == Tab.Keybinds ? "Reset keybinds" : "Reset to defaults"))
            {
                StopCapture();
                if (_tab == Tab.Keybinds) s.KeyBindings = new string[0];
                else if (_tab == Tab.Graphics)
                {
                    var d = new GameSettings();
                    s.Windowed = d.Windowed;
                    s.ResolutionWidth = s.ResolutionHeight = 0;
                    s.RenderPercent = d.RenderPercent;
                    s.MsaaSamples = d.MsaaSamples;
                    s.QualityLevel = QualitySettings.names.Length - 1;
                    s.VSync = d.VSync;
                    s.FrameRateCap = d.FrameRateCap;
                    s.ShowFps = d.ShowFps;
                    s.FieldOfView = d.FieldOfView;
                }
                else
                {
                    var d = new GameSettings();
                    s.MasterVolume = d.MasterVolume;
                    s.EffectsVolume = d.EffectsVolume;
                    s.AmbienceVolume = d.AmbienceVolume;
                    s.InterfaceVolume = d.InterfaceVolume;
                    s.MouseSensitivity = d.MouseSensitivity;
                    s.AimSensitivityMultiplier = d.AimSensitivityMultiplier;
                    s.InvertY = d.InvertY;
                    s.DamageNumbers = d.DamageNumbers;
                }
                changed = true;
            }
            if (HudKit.Button(new Rect(c.xMax - 200f, by, 200f, 40f), "Done", on: true)) Close();

            if (changed) _settings.NotifyChanged();
            HudKit.End();
        }

        private bool DrawKeybinds(GameSettings s, Rect c, float lx, float rx, float colW, float y)
        {
            bool changed = false;
            if (_capturing != null) changed |= TryCapture(s);
            KeyBindings.Entry[] all = KeyBindings.All;
            int half = (all.Length + 1) / 2;
            for (int i = 0; i < all.Length; i++)
            {
                KeyBindings.Entry e = all[i];
                float x = i < half ? lx : rx;
                float ry = y + (i < half ? i : i - half) * 42f;
                bool waiting = _capturing == e.Id;
                HudKit.Label(new Rect(x, ry, colW - 180f, 32f), e.Label, 14, HudKit.Text);
                string shown = waiting ? "Press a key..." : KeyBindings.Display(KeyBindings.Path(s, e.Id));
                if (HudKit.Button(new Rect(x + colW - 170f, ry, 170f, 32f), shown, on: waiting, size: 13))
                {
                    if (waiting) StopCapture();
                    else
                    {
                        _capturing = e.Id;
                        _captureFrame = Time.frameCount;
                        _captureNote = string.Empty;
                        KeyBindings.Capturing = true;
                    }
                }
            }
            float ny = y + half * 42f + 8f;
            string help = _capturing != null
                ? "Press a key or mouse button for this action. Esc cancels."
                : "Click an action, then press its new key or mouse button. Taking a key another action uses swaps the two. Esc, 1-4 and controller buttons are fixed.";
            HudKit.Label(new Rect(lx, ny, c.width, 40f), help, 12, HudKit.TextDim, TextAnchor.UpperLeft, wrap: true);
            if (_captureNote.Length > 0) HudKit.Label(new Rect(lx, ny + 40f, c.width, 22f), _captureNote, 12, HudKit.Warn, TextAnchor.UpperLeft);
            return changed;
        }

        /// <summary>Reads the next key or mouse press from IMGUI while an action is waiting for one.</summary>
        private bool TryCapture(GameSettings s)
        {
            Event e = Event.current;
            string path = null;
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                if (e.keyCode == KeyCode.Escape) { StopCapture(); e.Use(); return false; }
                path = KeyBindings.FromKeyCode(e.keyCode);
                if (path == null) { _captureNote = $"{e.keyCode} can't be bound."; e.Use(); return false; }
            }
            else if (e.type == EventType.MouseDown && Time.frameCount > _captureFrame + 1)
            {
                path = KeyBindings.FromMouseButton(e.button);
            }
            if (path == null) return false;
            KeyBindings.Set(s, _capturing, path);
            e.Use();
            StopCapture();
            return true;
        }

        private void StopCapture()
        {
            _capturing = null;
            KeyBindings.Capturing = false;
        }

        private static bool Volume(float x, ref float y, float w, string label, ref float value) =>
            Number(x, ref y, w, label, ref value, 0f, 1f, $"{Mathf.RoundToInt(value * 100f)}%");

        private static bool Number(float x, ref float y, float w, string label, ref float value, float min, float max, string shown)
        {
            HudKit.Label(new Rect(x, y, w * 0.42f, 30f), label, 14, HudKit.Text);
            HudKit.Label(new Rect(x + w - 60f, y, 60f, 30f), shown, 14, HudKit.TextDim, TextAnchor.MiddleRight, head: true);
            float before = value;
            value = HudKit.Slider(new Rect(x + w * 0.42f, y + 3f, w * 0.58f - 70f, 24f), value, min, max);
            y += 40f;
            return !Mathf.Approximately(before, value);
        }

        private static bool Toggle(float x, ref float y, float w, string label, ref bool value)
        {
            HudKit.Label(new Rect(x, y, w * 0.6f, 30f), label, 14, HudKit.Text);
            bool clicked = HudKit.Button(new Rect(x + w - 110f, y, 110f, 30f), value ? "On" : "Off", on: value, size: 13);
            if (clicked) value = !value;
            y += 40f;
            return clicked;
        }

        private static bool Cycle(float x, ref float y, float w, string label, string shown, bool enabled, System.Action next)
        {
            HudKit.Label(new Rect(x, y, w * 0.5f, 30f), label, 14, enabled ? HudKit.Text : HudKit.TextDim);
            bool clicked = HudKit.Button(new Rect(x + w - 170f, y, 170f, 30f), shown, enabled: enabled, size: 13);
            if (clicked) next();
            y += 40f;
            return clicked;
        }
    }
}
