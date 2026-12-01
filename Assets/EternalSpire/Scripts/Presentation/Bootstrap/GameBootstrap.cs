using EternalSpire.Data;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EternalSpire.Presentation
{
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private Canvas canvas;
        [SerializeField] private InputSystemUIInputModule uiInput;
        [SerializeField] private GameDatabase database;

        private ScreenFlow screenFlow;

        private void Start()
        {
            if (!database)
            {
                Debug.LogWarning("EternalSpire Bootstrap needs a GameDatabase asset.", this);
                return;
            }

            if (!sceneCamera || !sceneCamera.isActiveAndEnabled || !sceneCamera.orthographic ||
                !canvas || !canvas.isActiveAndEnabled || canvas.renderMode != RenderMode.ScreenSpaceOverlay ||
                !canvas.TryGetComponent<GraphicRaycaster>(out var raycaster) || !raycaster.isActiveAndEnabled ||
                !uiInput || !uiInput.isActiveAndEnabled || !uiInput.actionsAsset ||
                uiInput.point?.action == null || uiInput.leftClick?.action == null)
            {
                Debug.LogWarning("EternalSpire Bootstrap needs an orthographic camera, an overlay canvas with a raycaster, and UI pointer actions.", this);
                return;
            }

            if (canvas.TryGetComponent<CanvasScaler>(out var scaler))
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var bootstrapLabel = canvas.transform.Find("Title and Status");
            if (bootstrapLabel)
                bootstrapLabel.gameObject.SetActive(false);

            GameSettings.Apply();
            var save = new RunSaveStore();
            screenFlow = new ScreenFlow((RectTransform)canvas.transform, database, save.HasSave,
                () => save.TryLoad(database, out var run) ? run : null, new RunAutosave(save));
            screenFlow.ShowLobby();
        }

        private void Update() => screenFlow?.Tick(Time.unscaledDeltaTime);
    }
}
