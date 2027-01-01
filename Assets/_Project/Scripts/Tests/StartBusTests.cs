using HopOn.Logic;
using HopOn.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HopOn.Tests
{
    public sealed class StartBusTests
    {
        [Test]
        public void EveryBus_HasAFriendForEveryWaitingPlace([Values] PassengerColor color)
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game.unity", OpenSceneMode.Additive);
            var startBus = new SerializedObject(Object.FindObjectOfType<StartBus>(true));
            var bus = (Animator)startBus.FindProperty("buses").GetArrayElementAtIndex((int)color).objectReferenceValue;
            int friends = bus.GetComponentsInChildren<Animator>().Length - 1;
            int places = startBus.FindProperty("waitingPlaces").arraySize;
            EditorSceneManager.CloseScene(scene, true);

            Assert.AreEqual($"HomeBus_{color}", bus.name);
            Assert.AreEqual(6, places);
            Assert.AreEqual(places, friends);
        }
    }
}
