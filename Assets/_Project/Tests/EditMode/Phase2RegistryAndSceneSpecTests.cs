using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Panahon.V2.Data;
using Panahon.V2.Editor;
using Panahon.V2.Gameplay;

namespace Panahon.V2.Tests.EditMode
{
    public class Phase2RegistryAndSceneSpecTests
    {
        [Test]
        public void Registry_LoadsAndMatchesAllCountsAndConstants()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry")
                      ?? PanahonProjectPhase2Builder.BuildAll();

            Assert.IsNotNull(reg, "PanahonGameRegistry SO must load from Resources.");
            Assert.IsNotNull(reg.BalanceConfig);
            Assert.IsNotNull(reg.ParadoxRules);
            Assert.IsNotNull(reg.AudioCatalog);

            // Exact balance parity with web baseline 3f719a4
            Assert.AreEqual(5, reg.BalanceConfig.MaxTimelineBreach);
            Assert.AreEqual(5, reg.BalanceConfig.MaxParadox);
            Assert.AreEqual(3, reg.BalanceConfig.MaxClueHandSize);
            Assert.AreEqual(10, reg.BalanceConfig.StartingEnergy);
            Assert.AreEqual(2, reg.ParadoxRules.CriticalBreachResetLevel);

            // Catalog counts
            Assert.AreEqual(4, reg.Eras.Count);
            Assert.AreEqual(6, reg.Roles.Count);
            Assert.AreEqual(16, reg.Artifacts.Count);
            Assert.AreEqual(64, reg.Clues.Count);
            Assert.AreEqual(20, reg.Events.Count);
            Assert.AreEqual(16, reg.Dangers.Count);

            foreach (var era in reg.Eras)
            {
                Assert.AreEqual(25, era.Nodes.Count, $"Era {era.EraId} must contain 25 spatial nodes.");
            }

            var spanish = reg.GetEra(EraId.Spanish);
            Assert.AreEqual(6, spanish.JunctionRules.Count);
            // Crossroads check: entering Space 4 (idx 3) from Space 6 (idx 5) routes to Space 7 (idx 6)
            Assert.AreEqual(6, EraGraphNavigator.GetNextTileIndex(spanish, currentIdx: 3, previousIdx: 5, direction: 1));
        }

        [Test]
        public void AllEightScenesExistAndBootIsIndexZero()
        {
            SceneId[] required =
            {
                SceneId.Boot,
                SceneId.MainMenu,
                SceneId.Lobby,
                SceneId.Gameplay_Spanish,
                SceneId.Gameplay_American,
                SceneId.Gameplay_Japanese,
                SceneId.Gameplay_Myth,
                SceneId.MatchSummary
            };

            Assert.GreaterOrEqual(EditorBuildSettings.scenes.Length, required.Length);
            for (int i = 0; i < required.Length; i++)
            {
                string expectedPath = required[i].ToScenePath();
                Assert.IsTrue(File.Exists(expectedPath), $"Missing scene asset: {expectedPath}");
                Assert.AreEqual(expectedPath, EditorBuildSettings.scenes[i].path);
                Assert.IsTrue(EditorBuildSettings.scenes[i].enabled);
            }
        }
    }
}
