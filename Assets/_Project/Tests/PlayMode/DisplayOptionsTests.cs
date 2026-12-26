using Deadfall.Core;
using NUnit.Framework;
using UnityEngine;

namespace Deadfall.Tests.PlayMode
{
    public class DisplayOptionsTests
    {
        [Test]
        public void LegacySettingsFollowDesktopWithoutChangingControls()
        {
            var s = new GameSettings();
            JsonUtility.FromJsonOverwrite("{\"Version\":4,\"MouseSensitivity\":2.5,\"VSync\":false}", s);
            s.Sanitize();
            Assert.AreEqual(2.5f, s.MouseSensitivity);
            Assert.IsFalse(s.VSync);
            Assert.AreEqual(100, s.RenderPercent);
            Assert.AreEqual(1, s.MsaaSamples);
            var desktop = new Vector2Int(2560, 1440);
            var modes = DisplayOptions.Sizes(desktop, new[] { new Resolution { width = 1280, height = 720 } });
            Assert.AreEqual(desktop, modes[DisplayOptions.Selection(s, modes)]);
        }

        [Test]
        public void SizesDeduplicateAndFallBackAfterChangingScreens()
        {
            var hd = new Resolution { width = 1920, height = 1080 };
            var modes = DisplayOptions.Sizes(new Vector2Int(2560, 1440), new[] {
                hd, hd, new Resolution { width = 640, height = 480 },
                new Resolution { width = 3840, height = 2160 }
            });
            Assert.AreEqual(2, modes.Count);
            var s = new GameSettings { ResolutionWidth = 1920, ResolutionHeight = 1080,
                Windowed = true, RenderPercent = 125, MsaaSamples = 4 };
            var loaded = JsonUtility.FromJson<GameSettings>(JsonUtility.ToJson(s));
            loaded.Sanitize();
            Assert.AreEqual(1, DisplayOptions.Selection(loaded, modes));
            Assert.IsTrue(loaded.Windowed);
            Assert.AreEqual(125, loaded.RenderPercent);
            Assert.AreEqual(4, loaded.MsaaSamples);
            var small = DisplayOptions.Sizes(new Vector2Int(1280, 720), new[] { hd });
            Assert.AreEqual(0, DisplayOptions.Selection(loaded, small));
        }

        [Test]
        public void InvalidGraphicsValuesAreSafe()
        {
            var s = new GameSettings { ResolutionWidth = 1, ResolutionHeight = -1, RenderPercent = 0, MsaaSamples = 7 };
            s.Sanitize();
            Assert.AreEqual(0, s.ResolutionWidth);
            Assert.AreEqual(0, s.ResolutionHeight);
            Assert.AreEqual(100, s.RenderPercent);
            Assert.AreEqual(1, s.MsaaSamples);
        }
    }
}
