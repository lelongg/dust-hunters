using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Localization;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.SaveSystem;
using DustHunters.Core.VacuumTracking;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class InterfaceTests
    {
        [TearDown]
        public void RestoreLanguage() => Texts.Language = Texts.French;

        [Test]
        public void EveryTextExistsInBothLanguagesWithTheSameValues()
        {
            foreach (var key in Texts.Keys)
            {
                var (french, english) = Texts.Both(key);
                Assert.That(french, Is.Not.Empty, key);
                Assert.That(english, Is.Not.Empty, key);
                Assert.That(Placeholders(french), Is.EqualTo(Placeholders(english)), key);
            }
        }

        static string[] Placeholders(string text) =>
            Regex.Matches(text, @"\{(\d+)[^}]*\}").Cast<Match>().Select(match => match.Groups[1].Value).Distinct().OrderBy(value => value).ToArray();

        [TestCase("pause.", typeof(PauseReason))]
        [TestCase("warning.", typeof(SafetyWarning))]
        [TestCase("status.", typeof(TrackingStatus))]
        [TestCase("vacuum.method.", typeof(TrackingMethod))]
        public void EveryStateHasAText(string prefix, Type states)
        {
            var missing = Enum.GetNames(states).Where(name => name != "None" && !Texts.Keys.Contains(prefix + name));
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void NumbersFollowTheLanguage()
        {
            Assert.That(string.Format(Texts.Culture, "{0:0.0}", 1.5f), Is.EqualTo("1,5"));
            Texts.Language = Texts.English;
            Assert.That(string.Format(Texts.Culture, "{0:0.0}", 1.5f), Is.EqualTo("1.5"));
        }

        [Test]
        public void CameraRowsAreFlippedAndDecodedOnce()
        {
            var frame = new CameraFrame();
            var rgba = frame.ReserveRgba(2, 2);
            for (var channel = 0; channel < 4; channel++)
            {
                rgba[channel] = 255;
                rgba[8 + channel] = 100;
            }
            frame.Decode();
            Assert.That(frame.Image.Data.Take(4), Is.EqualTo(new byte[] { 100, 0, 255, 0 }));
            rgba[0] = 0;
            frame.Decode();
            Assert.That(frame.Image.Data[2], Is.EqualTo(255));
        }

        [Test]
        public void SettingsSurviveARestart()
        {
            var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var settings = new GameSettings { Language = Texts.English, EffectsVolume = 0.25f, Introduced = true };
                new GameRepository(new SaveStore(folder)).SaveSettings(settings);
                var loaded = new GameRepository(new SaveStore(folder)).LoadSettings();
                Assert.That(loaded.Language, Is.EqualTo(Texts.English));
                Assert.That(loaded.EffectsVolume, Is.EqualTo(0.25f));
                Assert.That(loaded.Introduced, Is.True);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
