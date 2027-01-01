using System;
using System.Collections.Generic;
using System.Linq;
using HopOn.Logic;
using HopOn.UI;
using HopOn.World;
using TMPro;
using UnityEngine;

namespace HopOn.Flow
{
    /// <summary>Guides the player through the first levels with a short text and a hand on the next move of the solver.</summary>
    public sealed class Tutorial : MonoBehaviour
    {
        [Serializable]
        private struct Lesson
        {
            public string levelId;
            [TextArea] public string advice;
            public bool showHand;
            [Tooltip("Number of taps until the lesson ends.")]
            public int moves;
        }

        [SerializeField] private Lesson[] lessons;
        [SerializeField] private LevelView levelView;
        [SerializeField] private UIScreen bubble;
        [SerializeField] private TMP_Text adviceText;
        [SerializeField] private RectTransform hand;

        private LevelSession _session;
        private Lesson _lesson;
        private int _movesSeen;

        private void Start()
        {
            bubble.Hide(instant: true);
        }

        public void Begin(LevelSession session)
        {
            End();
            int index = Array.FindIndex(lessons, lesson => lesson.levelId == session.Level.Id);
            if (index < 0 || TapsIn(session) >= lessons[index].moves)
            {
                return;
            }
            _session = session;
            _lesson = lessons[index];
            _movesSeen = -1;
            adviceText.text = _lesson.advice;
            bubble.Show();
        }

        public void End()
        {
            if (_session != null)
            {
                _session = null;
                hand.gameObject.SetActive(false);
                bubble.Hide();
            }
        }

        private void Update()
        {
            if (_session == null || _session.Moves.Count == _movesSeen)
            {
                return;
            }
            _movesSeen = _session.Moves.Count;
            if (TapsIn(_session) >= _lesson.moves)
            {
                End();
            }
            else if (_lesson.showHand)
            {
                PointAtTheNextMove();
            }
        }

        private static int TapsIn(LevelSession session) => session.Moves.Count(LevelSession.IsTap);

        private void PointAtTheNextMove()
        {
            IReadOnlyList<GridPos> moves = LevelSolver.Solve(_session).Moves;
            // The next move can also be to wait for a bus.
            bool someoneToTap = moves.Count > _movesSeen && LevelSession.IsTap(moves[_movesSeen]);
            hand.gameObject.SetActive(someoneToTap);
            if (someoneToTap)
            {
                hand.position = levelView.ScreenPointOf(moves[_movesSeen]);
            }
        }
    }
}
