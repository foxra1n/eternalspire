using System;
using System.Linq;
using EternalSpire.Data;
using EternalSpire.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EternalSpire.Editor
{
    public static class BootstrapSetup
    {
        private const string ScenePath = "Assets/Scenes/Bootstrap.unity";
        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

        [MenuItem("EternalSpire/Setup Bootstrap Scene")]
        public static void CreateBootstrapScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            bool existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            var scene = existing
                ? EditorSceneManager.OpenScene(ScenePath)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameBootstrap bootstrap;
            if (existing)
            {
                bootstrap = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameBootstrap>(true))
                    .SingleOrDefault();
                if (!bootstrap)
                    throw new InvalidOperationException($"Could not find GameBootstrap in {ScenePath}.");
            }
            else
            {
                var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
                if (!actions)
                    throw new InvalidOperationException($"Could not load UI actions from {ActionsPath}.");

                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener))
                    .GetComponent<Camera>();
                camera.tag = "MainCamera";
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(24, 28, 40, 255);
                camera.GetUniversalAdditionalCameraData().SetRenderer(-1);

                var light = new GameObject("Global Light 2D", typeof(Light2D)).GetComponent<Light2D>();
                light.lightType = Light2D.LightType.Global;

                var canvas = CreateCanvas();
                var uiInput = CreateEventSystem(actions);
                bootstrap = new GameObject("GameBootstrap", typeof(GameBootstrap))
                    .GetComponent<GameBootstrap>();
                var wiring = new SerializedObject(bootstrap);
                wiring.FindProperty("sceneCamera").objectReferenceValue = camera;
                wiring.FindProperty("canvas").objectReferenceValue = canvas;
                wiring.FindProperty("uiInput").objectReferenceValue = uiInput;
                wiring.ApplyModifiedPropertiesWithoutUndo();
            }

            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>(SampleContentBuilder.DatabasePath);
            if (!database)
                throw new InvalidOperationException($"Could not load game data from {SampleContentBuilder.DatabasePath}.");

            var contentWiring = new SerializedObject(bootstrap);
            var databaseProperty = contentWiring.FindProperty("database");
            bool databaseChanged = databaseProperty.objectReferenceValue != database;
            if (databaseChanged)
            {
                databaseProperty.objectReferenceValue = database;
                contentWiring.ApplyModifiedPropertiesWithoutUndo();
            }
            if ((!existing || databaseChanged) && !EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Could not save {ScenePath}.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"EternalSpire Bootstrap is enabled as the first build scene at {ScenePath}.");
        }

        private static Canvas CreateCanvas()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.gameObject.layer = LayerMask.NameToLayer("UI");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);

            var label = new GameObject("Title and Status", typeof(RectTransform), typeof(Text))
                .GetComponent<Text>();
            label.gameObject.layer = canvas.gameObject.layer;
            label.rectTransform.SetParent(canvas.transform, false);
            label.rectTransform.sizeDelta = new Vector2(600f, 100f);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 32;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.text = "EternalSpire\nPhase 0 Bootstrap";
            label.raycastTarget = false;
            return canvas;
        }

        private static InputSystemUIInputModule CreateEventSystem(InputActionAsset actions)
        {
            var references = AssetDatabase.LoadAllAssetsAtPath(ActionsPath)
                .OfType<InputActionReference>()
                .Where(reference => (reference.hideFlags & HideFlags.HideInHierarchy) == 0)
                .ToArray();

            InputActionReference UIAction(string name)
            {
                var action = actions.FindAction($"UI/{name}", throwIfNotFound: true);
                return references.Single(reference => reference.action == action);
            }

            var eventSystem = new GameObject("EventSystem");
            eventSystem.SetActive(false);
            eventSystem.AddComponent<EventSystem>();
            var module = eventSystem.AddComponent<InputSystemUIInputModule>();
            module.UnassignActions();
            module.actionsAsset = actions;
            module.point = UIAction("Point");
            module.leftClick = UIAction("Click");
            module.rightClick = UIAction("RightClick");
            module.middleClick = UIAction("MiddleClick");
            module.scrollWheel = UIAction("ScrollWheel");
            module.move = UIAction("Navigate");
            module.submit = UIAction("Submit");
            module.cancel = UIAction("Cancel");
            module.trackedDevicePosition = UIAction("TrackedDevicePosition");
            module.trackedDeviceOrientation = UIAction("TrackedDeviceOrientation");
            eventSystem.SetActive(true);
            return module;
        }
    }
}
