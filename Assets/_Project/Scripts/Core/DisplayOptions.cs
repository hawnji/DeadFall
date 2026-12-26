using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Deadfall.Core
{
    public static class DisplayOptions
    {
        public static Vector2Int Desktop
        {
            get
            {
                var display = Screen.mainWindowDisplayInfo;
                return display.width > 0 && display.height > 0
                    ? new Vector2Int(display.width, display.height)
                    : new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            }
        }

        // A single entry per size, regardless of available refresh rates. Native is always first.
        public static List<Vector2Int> Sizes(Vector2Int desktop, Resolution[] modes)
        {
            var result = new List<Vector2Int> { desktop };
            foreach (var mode in modes)
            {
                if (mode.width < 800 || mode.height < 600 || mode.width > desktop.x || mode.height > desktop.y) continue;
                var size = new Vector2Int(mode.width, mode.height);
                if (!result.Contains(size)) result.Add(size);
            }
            result.Sort((a, b) => b.x == a.x ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
            return result;
        }

        public static int Selection(GameSettings s, List<Vector2Int> sizes) =>
            Mathf.Max(0, sizes.IndexOf(new Vector2Int(s.ResolutionWidth, s.ResolutionHeight)));

        internal static void Apply(GameSettings s)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                pipeline.renderScale = s.RenderPercent / 100f;
                pipeline.msaaSampleCount = s.MsaaSamples;
            }

            var desktop = Desktop;
            if (desktop.x <= 0 || desktop.y <= 0) return;
            var target = desktop;
            if (s.ResolutionWidth > 0)
            {
                var sizes = Sizes(desktop, Screen.resolutions);
                target = sizes[Selection(s, sizes)];
            }
            var mode = s.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if (Screen.fullScreenMode != mode || Screen.width != target.x || Screen.height != target.y)
                Screen.SetResolution(target.x, target.y, mode);
        }
    }
}
