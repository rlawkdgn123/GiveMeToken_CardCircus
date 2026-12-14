using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Project.Tests
{
    public sealed class ProjectScaffoldTests
    {
        [Test]
        public void BootstrapSceneIsEnabledAndOpens()
        {
            const string path = "Assets/0.Scenes/Bootstrap.unity";
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path), Is.True);

            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                Assert.That(scene.isLoaded, Is.True);
                Assert.That(scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<Camera>() != null), Is.True);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void DefaultRenderingIsUrpAtSixteenByNine()
        {
            var pipeline = GraphicsSettings.defaultRenderPipeline;
            Assert.That(pipeline, Is.Not.Null);
            Assert.That(pipeline.GetType().FullName, Is.EqualTo("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"));
            Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
            Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));
        }

        [Test]
        public void EnglishAndKoreanUiTablesUseTheSameKeys()
        {
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            Assert.That(settings, Is.Not.Null);
            Assert.That(LocalizationEditorSettings.GetLocale("en"), Is.Not.Null);
            Assert.That(LocalizationEditorSettings.GetLocale("ko"), Is.Not.Null);

            var collection = LocalizationEditorSettings.GetStringTableCollection("UI");
            Assert.That(collection, Is.Not.Null);

            var english = collection.GetTable("en");
            var korean = collection.GetTable("ko");
            Assert.That(english, Is.Not.Null);
            Assert.That(korean, Is.Not.Null);
            Assert.That(english.SharedData, Is.SameAs(korean.SharedData));
        }
    }
}
