using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HopOn.PlayTests
{
    /// <summary>Simulated touch. Only the topmost object at the position receives it.</summary>
    internal sealed class Finger
    {
        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        private PointerEventData _touch;
        private GameObject _pressed;
        private GameObject _clicked;

        public bool IsDown => _touch != null;

        public GameObject Press(Vector2 at)
        {
            _touch = new PointerEventData(EventSystem.current) { position = at, pressPosition = at };
            GameObject top = Top();
            if (top != null)
            {
                _touch.pointerPressRaycast = _touch.pointerCurrentRaycast;
                _pressed = ExecuteEvents.ExecuteHierarchy(top, _touch, ExecuteEvents.pointerDownHandler);
                _clicked = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            }
            return top;
        }

        public void Release()
        {
            GameObject top = Top();
            if (_pressed != null)
            {
                ExecuteEvents.Execute(_pressed, _touch, ExecuteEvents.pointerUpHandler);
            }
            if (_clicked != null && top != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(top) == _clicked)
            {
                ExecuteEvents.Execute(_clicked, _touch, ExecuteEvents.pointerClickHandler);
            }
            _touch = null;
            _pressed = null;
            _clicked = null;
        }

        public static GameObject WhatLiesAt(Vector2 at)
        {
            return new Finger { _touch = new PointerEventData(EventSystem.current) { position = at } }.Top();
        }

        public static GameObject Tap(Vector2 at)
        {
            var finger = new Finger();
            GameObject top = finger.Press(at);
            finger.Release();
            return top;
        }

        private GameObject Top()
        {
            EventSystem.current.RaycastAll(_touch, Hits);
            _touch.pointerCurrentRaycast = Hits.Count > 0 ? Hits[0] : default;
            return _touch.pointerCurrentRaycast.gameObject;
        }
    }
}
