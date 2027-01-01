using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HopOn.Tests
{
    public sealed class ReferenceTests
    {
        private static readonly string[] Folder = { "Assets/_Project" };

        private static readonly string[] EmptyOnPurpose =
        {
            "StartScreen: UIScreen.card", "HudScreen: UIScreen.card", "Tutorial: UIScreen.card", "Noon: Mood.colors",
            "Main Camera: BoardCamera.hudBottom", "Main Camera: BoardCamera.footer", "StartCamera: BoardCamera.hudBottom",
        };

        private static IEnumerable<string> Prefabs => AssetDatabase.FindAssets("t:Prefab", Folder).Select(AssetDatabase.GUIDToAssetPath);

        private static IEnumerable<string> Scenes => AssetDatabase.FindAssets("t:Scene", Folder).Select(AssetDatabase.GUIDToAssetPath);

        [Test]
        public void Prefab_HasEveryReferenceItNeeds([ValueSource(nameof(Prefabs))] string path)
        {
            List<string> empty = EmptyFields(AssetDatabase.LoadAssetAtPath<GameObject>(path));

            Assert.IsEmpty(empty);
        }

        [Test]
        public void Scene_HasEveryReferenceItNeeds([ValueSource(nameof(Scenes))] string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            List<string> empty = scene.GetRootGameObjects().SelectMany(EmptyFields).ToList();
            EditorSceneManager.CloseScene(scene, true);

            Assert.IsEmpty(empty);
        }

        private static List<string> EmptyFields(GameObject root)
        {
            var empty = new List<string>();
            foreach (MonoBehaviour part in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (part == null)
                {
                    empty.Add($"{root.name}: missing script");
                    continue;
                }
                if (part.GetType().Namespace?.StartsWith("HopOn") != true)
                {
                    continue;
                }

                SerializedProperty field = new SerializedObject(part).GetIterator();
                while (field.NextVisible(true))
                {
                    bool noReference = field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue == null;
                    bool noEntries = field.isArray && field.propertyType != SerializedPropertyType.String && field.arraySize == 0;
                    string name = $"{part.name}: {part.GetType().Name}.{field.propertyPath}";
                    if ((noReference || noEntries) && !EmptyOnPurpose.Contains(name))
                    {
                        empty.Add(name);
                    }
                }
            }
            return empty;
        }
    }
}
