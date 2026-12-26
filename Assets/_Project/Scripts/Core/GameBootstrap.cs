using UnityEngine;

namespace Deadfall.Core
{
    /// <summary>
    /// Creates core services before any scene loads, so every scene (including sandboxes opened
    /// directly in the editor) has them. Gameplay assemblies register their own services on top.
    /// </summary>
    public static class GameBootstrap
    {
        public static bool IsInitialized { get; private set; }
        private static int _reportFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => IsInitialized = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            if (IsInitialized) return;
            IsInitialized = true;

            var settings = new PlayerPrefsSettingsService();
            ServiceRegistry.Register<ISettingsService>(settings);
            ApplyDisplay(settings.Current);
            settings.Changed += ApplyDisplay;
            if (!Application.isEditor)
            {
                // Screen.SetResolution takes effect after the current frame.
                _reportFrame = Time.frameCount + 10;
                Application.onBeforeRender += ReportDisplay;
            }

            GameLog.Verbose("Bootstrap", "Core services initialized");
        }

        private static void ReportDisplay()
        {
            if (Time.frameCount < _reportFrame) return;
            Application.onBeforeRender -= ReportDisplay;
            GameLog.Info("Display", $"Output {Screen.width} x {Screen.height}, {Screen.fullScreenMode}, desktop {DisplayOptions.Desktop}");
        }

        private static void ApplyDisplay(GameSettings s)
        {
            if (s.QualityLevel >= 0 && s.QualityLevel < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != s.QualityLevel)
                QualitySettings.SetQualityLevel(s.QualityLevel, true);
            // Presets can overwrite VSync, so apply explicit overrides last.
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            Application.targetFrameRate = !s.VSync && s.FrameRateCap > 0 ? s.FrameRateCap : -1;
            if (!Application.isEditor) DisplayOptions.Apply(s);
        }
    }
}
