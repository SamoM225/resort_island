using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.Save;

namespace ResortIsland.Tests
{
    public class BuildingLevelSaveTests
    {
        private string directory;
        private PlayerEconomyConfig config;

        private string SavePath => Path.Combine(directory, SaveSystem.FileName);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "ResortIslandLevelSaveTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            config = ScriptableObject.CreateInstance<PlayerEconomyConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(config);
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }

        private SaveSystem CreateSystem() => new SaveSystem(directory, SaveMigrations.CreateDefault());

        [Test]
        public void SaveThenLoad_KeepsTheBuildingLevel()
        {
            SaveSystem system = CreateSystem();
            var data = new SaveData();
            data.resort.buildings.Add(new BuildingSave { buildingId = "beachbar", cellX = 1, cellY = 2, level = 3 });
            data.resort.buildings.Add(new BuildingSave { buildingId = "reception", cellX = 5, cellY = 2 });
            system.Save(data);

            ResortSave map = system.Load(config).Data.resort;

            Assert.AreEqual(3, map.buildings[0].level);
            Assert.AreEqual(1, map.buildings[1].level);
        }

        [Test]
        public void Load_SaveFromBeforeUpgrades_StartsBuildingsAtLevel1()
        {
            File.WriteAllText(SavePath,
                "{\"saveVersion\":1,\"configVersion\":0,\"economy\":{\"coins\":10}," +
                "\"resort\":{\"buildings\":[{\"buildingId\":\"restaurant\",\"cellX\":0,\"cellY\":0,\"rotation\":1}]}}");

            ResortSave map = CreateSystem().Load(config).Data.resort;

            Assert.AreEqual(1, map.buildings.Count);
            Assert.AreEqual(1, map.buildings[0].level);
        }

        [Test]
        public void LayoutJson_KeepsTheBuildingLevel()
        {
            var layout = new BuildingLayoutSave();
            layout.buildings.Add(new BuildingSave { buildingId = "pool", level = 2 });

            BuildingLayoutSave loaded = JsonUtility.FromJson<BuildingLayoutSave>(JsonUtility.ToJson(layout));

            Assert.AreEqual(2, loaded.buildings[0].level);
        }
    }
}
