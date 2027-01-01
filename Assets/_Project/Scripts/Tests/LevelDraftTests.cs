using System.Linq;
using HopOn.Data;
using HopOn.Logic;
using HopOn.Tools;
using HopOn.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HopOn.Tests
{
    public sealed class LevelDraftTests
    {
        [Test]
        public void EveryLevel_ComesOutAsItWentIn([NUnit.Framework.Range(1, 30)] int number)
        {
            LevelFile before = FileOf(number);

            LevelFile after = new LevelDraft(before).AsFile();

            Assert.AreEqual(before.buses, after.buses);
            Assert.AreEqual(before.timeLimitSeconds, after.timeLimitSeconds);
            Assert.AreEqual(before.burrows, after.burrows);
            Assert.AreEqual(before.cells.Select(row => row.TrimEnd()), after.cells.Select(row => row.TrimEnd()));
        }

        [Test]
        public void AutoBuses_BringsTheBusesTheLevelNeeds([NUnit.Framework.Range(1, 30)] int number)
        {
            LevelFile file = FileOf(number);
            string needed = file.buses;
            file.buses = "";
            var draft = new LevelDraft(file);

            draft.AutoBuses();

            Assert.AreEqual(needed.OrderBy(bus => bus), draft.Buses.OrderBy(bus => bus));
        }

        [Test]
        public void AStroke_IsUndoneAndRedoneInOneStep()
        {
            LevelDraft draft = Draft("...", "...", "...");
            draft.BeginStroke();
            draft.Paint(new GridPos(0, 0), 'R');
            draft.Paint(new GridPos(0, 1), 'R');
            draft.BeginStroke();
            draft.Paint(new GridPos(1, 0), 'B');

            draft.Undo();
            AssertCells(draft, "RR.", "...", "...");
            draft.Undo();
            AssertCells(draft, "...", "...", "...");
            Assert.IsFalse(draft.CanUndo);

            draft.Redo();
            draft.Redo();
            AssertCells(draft, "RR.", "B..", "...");
            Assert.IsFalse(draft.CanRedo);
        }

        [Test]
        public void PaintingTheSameAgain_IsNoStep()
        {
            LevelDraft draft = Draft("R..", "...", "...");

            draft.Paint(new GridPos(0, 0), 'R');

            Assert.IsFalse(draft.CanUndo);
        }

        [Test]
        public void AColourPaintedOnABurrow_MovesIn()
        {
            LevelDraft draft = Draft("...", ".^.", "...");
            var burrow = new GridPos(1, 1);

            draft.Paint(burrow, 'R');
            draft.Paint(burrow, 'B');

            AssertCells(draft, "...", ".^.", "...");
            Assert.AreEqual(new[] { "RB" }, draft.AsFile().burrows);
            Assert.AreEqual("RB", draft.WhoIsInside(burrow));
        }

        [Test]
        public void TurningABurrow_KeepsItsFriends_AndPaintingOverItSendsThemAway()
        {
            LevelDraft draft = Draft("...", ".^.", "...");
            var burrow = new GridPos(1, 1);
            draft.Paint(burrow, 'R');

            draft.Paint(burrow, '<');
            Assert.AreEqual("R", draft.WhoIsInside(burrow));

            draft.Paint(burrow, '.');
            Assert.IsEmpty(draft.AsFile().burrows);
        }

        [Test]
        public void TheBoxBrush_PacksUpFriendsAndNothingElse()
        {
            LevelDraft draft = Draft("R#.", "v..", "...");
            foreach (GridPos cell in new[] { new GridPos(0, 0), new GridPos(0, 1), new GridPos(0, 2), new GridPos(1, 0) })
            {
                draft.Paint(cell, LevelDraft.BoxBrush);
            }

            AssertCells(draft, "r#.", "v..", "...");
            Assert.AreEqual("R", draft.WhoIsInside(new GridPos(0, 0)));
            Assert.AreEqual(1, draft.FriendsOf('R'));
        }

        [Test]
        public void Resizing_KeepsWhatFits_AndUndoBringsTheRestBack()
        {
            LevelDraft draft = Draft("R..B", "...^", "....", "G...");
            draft.Paint(new GridPos(1, 3), 'Y');

            draft.Resize(3, 3);
            AssertCells(draft, "R..", "...", "...");
            Assert.IsEmpty(draft.AsFile().burrows);

            draft.Undo();
            AssertCells(draft, "R..B", "...^", "....", "G...");
            Assert.AreEqual(new[] { "Y" }, draft.AsFile().burrows);

            draft.Resize(100, 100);
            Assert.AreEqual(BoardLayout.MaxBoardHeight, draft.Rows);
            Assert.AreEqual(BoardLayout.MaxBoardWidth, draft.Cols);
        }

        [Test]
        public void Buses_CanBeAddedMovedAndRemoved()
        {
            LevelDraft draft = Draft("...");
            draft.InsertBus(0, 'R');
            draft.InsertBus(1, 'B');
            draft.InsertBus(1, 'G');
            Assert.AreEqual("RGB", draft.Buses);

            draft.MoveBus(0, 1);
            Assert.AreEqual("GRB", draft.Buses);

            draft.RemoveBus(2);
            Assert.AreEqual("GR", draft.Buses);

            draft.Undo();
            Assert.AreEqual("GRB", draft.Buses);
        }

        [Test]
        public void EveryChange_IsAnnouncedOnce()
        {
            LevelDraft draft = Draft("...", "...", "...");
            int changes = 0;
            draft.Changed += () => changes++;

            draft.Paint(new GridPos(0, 0), 'R');
            draft.AutoBuses();
            draft.SetTime(100f);
            draft.SetTime(100f);
            draft.Undo();

            Assert.AreEqual(4, changes);
        }

        private static LevelDraft Draft(params string[] cells) => new LevelDraft(new LevelFile { cells = cells });

        private static void AssertCells(LevelDraft draft, params string[] cells) => Assert.AreEqual(cells, draft.AsFile().cells);

        private static LevelFile FileOf(int number)
        {
            string path = $"Assets/_Project/Data/Levels/Level_{number:00}.json";
            return JsonUtility.FromJson<LevelFile>(AssetDatabase.LoadAssetAtPath<TextAsset>(path).text);
        }
    }
}
