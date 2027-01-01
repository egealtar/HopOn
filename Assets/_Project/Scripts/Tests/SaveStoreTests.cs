using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HopOn.Data;
using HopOn.Logic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HopOn.Tests
{
    public sealed class SaveStoreTests
    {
        private string _folder;
        private SaveStore _store;

        private string SavePath => Path.Combine(_folder, "save.json");

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "HopOnSaveTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _store = new SaveStore(SavePath);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_folder, true);
        }

        [Test]
        public void NoSave_LoadsNothing()
        {
            Assert.IsNull(_store.Load());
        }

        [Test]
        public void LevelLeftInTheMiddle_ResumesExactlyAsItWasLeft()
        {
            var level = TestLevels.Make("RB", "BRRR", "BB..");
            var played = TestLevels.Play(level);
            played.Tick(level.TimeLimitSeconds);
            played.Continue();
            played.Tap(new GridPos(0, 0));
            played.Tap(new GridPos(0, 1));
            played.Tick(12.5f);

            _store.Write(SavedGame.LevelInPlay(4, played));
            SavedGame saved = _store.Load();

            Assert.AreEqual(4, saved.levelNumber);
            Assert.IsTrue(saved.TryResume(level, out var resumed));
            Assert.AreEqual(played.RemainingSeconds, resumed.RemainingSeconds);
            Assert.AreEqual(Help.ExtraTime, resumed.Help);
            Assert.AreEqual(1, resumed.Buses.SeatsTaken);
            Assert.AreEqual(1, resumed.Waiting.Occupied);
            CollectionAssert.AreEqual(played.Moves, resumed.Moves);
        }

        [Test]
        public void SaveOfAnotherLevel_IsNotResumed()
        {
            var played = TestLevels.Playing("R", "RRR");
            Assert.IsTrue(Level.TryCreate("other", new[] { "RRR" }, "R", 60f, out var other, out _));

            Assert.IsFalse(SavedGame.LevelInPlay(1, played).TryResume(other, out _));
        }

        [Test]
        public void LevelToPlay_StartsFromItsStart()
        {
            _store.Write(SavedGame.LevelToPlay("Level_03", 8));
            SavedGame saved = _store.Load();

            Assert.AreEqual("Level_03", saved.levelId);
            Assert.AreEqual(8, saved.levelNumber);
            Assert.IsFalse(saved.inProgress);
        }

        [Test]
        public void NewerSave_TakesTheOldOnesPlace_AndLeavesNothingElseBehind()
        {
            _store.Write(SavedGame.LevelToPlay("Level_01", 1));
            _store.Write(SavedGame.LevelToPlay("Level_02", 2));

            Assert.AreEqual("Level_02", _store.Load().levelId);
            Assert.AreEqual(new[] { "save.json" }, Directory.GetFiles(_folder).Select(Path.GetFileName).ToArray());
        }

        [Test]
        public void BrokenFile_StartsFresh()
        {
            File.WriteAllText(SavePath, "{ \"version\": 1, \"levelId\": \"Lev");
            LogAssert.Expect(LogType.Warning, new Regex("save at"));

            Assert.IsNull(_store.Load());
        }

        [Test]
        public void SaveFromAnotherVersion_StartsFresh()
        {
            var saved = SavedGame.LevelToPlay("Level_03", 3);
            saved.version = SavedGame.CurrentVersion + 1;
            _store.Write(saved);
            LogAssert.Expect(LogType.Warning, new Regex("save at"));

            Assert.IsNull(_store.Load());
        }
    }
}
