#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using HopOn.Data;
using HopOn.World;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HopOn.PlayTests
{
    public sealed class LevelEditorTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/LevelEditor.unity";
        private const float TopPanel = 540f / 1920f;
        private const float BottomPanel = 300f / 1920f;

        private RenderTexture _phone;
        private GameObject _editor;
        private Camera _camera;

        [UnityTest]
        public IEnumerator EveryLevel_IsShownWhole_BetweenThePanels([NUnit.Framework.Range(1, 30)] int number)
        {
            yield return OpenLevel(number);

            PassengerView[] friends = Object.FindObjectsOfType<PassengerView>();
            Assert.AreEqual(FriendsIn(number), friends.Length);
            foreach (PassengerView friend in friends)
            {
                Vector3 onScreen = _camera.WorldToViewportPoint(friend.transform.position);
                Assert.IsTrue(onScreen.x > 0f && onScreen.x < 1f && onScreen.y > BottomPanel && onScreen.y < 1f - TopPanel, $"{friend.name} is at {onScreen}");
            }
        }

        [UnityTest]
        public IEnumerator PlaySolution_WinsTheLevel()
        {
            yield return OpenLevel(1);
            yield return new WaitForSeconds(1f);

            _editor.SendMessage("StartSolution");

            LevelView view = Object.FindObjectOfType<LevelView>();
            for (float time = 0f; time < 30f && view.BusesGone < 3; time += Time.deltaTime)
            {
                yield return null;
            }
            Assert.AreEqual(3, view.BusesGone);
        }

        private IEnumerator OpenLevel(int number)
        {
            _phone = new RenderTexture(540, 960, 24);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            _editor = GameObject.Find("LevelEditor");
            _camera = Object.FindObjectOfType<BoardCamera>().GetComponent<Camera>();
            _camera.targetTexture = _phone;
            yield return null;
            _editor.SendMessage("Load", number - 1);
            yield return null;
            yield return null;
        }

        private static LevelFile FileOf(int number)
        {
            string path = $"Assets/_Project/Data/Levels/Level_{number:00}.json";
            return JsonUtility.FromJson<LevelFile>(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path).text);
        }

        private static int FriendsIn(int number)
        {
            LevelFile file = FileOf(number);
            return file.cells.Concat(file.burrows).Sum(row => row.Count(character => char.IsLetter(character) && character != 'v'));
        }
    }
}
#endif
