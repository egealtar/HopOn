using HopOn.Logic;
using NUnit.Framework;

namespace HopOn.Tests
{
    internal static class TestLevels
    {
        public static Level Make(string buses, params string[] rows)
        {
            return MakeTimed(60f, buses, rows);
        }

        public static Level MakeTimed(float seconds, string buses, params string[] rows)
        {
            return Create(seconds, buses, rows, null);
        }

        public static Level WithBurrows(string buses, string[] burrows, params string[] rows)
        {
            return Create(60f, buses, rows, burrows);
        }

        public static LevelSession Playing(string buses, params string[] rows)
        {
            return Play(Make(buses, rows));
        }

        public static LevelSession Play(Level level)
        {
            var session = new LevelSession(level);
            session.Start();
            return session;
        }

        private static Level Create(float seconds, string buses, string[] rows, string[] burrows)
        {
            bool ok = Level.TryCreate("test", rows, buses, seconds, out var level, out var errors, burrows);
            Assert.IsTrue(ok, "Test level is not valid: " + string.Join(" ", errors));
            return level;
        }
    }
}
