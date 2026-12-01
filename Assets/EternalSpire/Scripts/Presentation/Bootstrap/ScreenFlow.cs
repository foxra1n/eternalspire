using System;
using EternalSpire.Data;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EternalSpire.Presentation
{
    public enum ScreenId
    {
        Lobby,
        CharacterSelect,
        Combat
    }

    public sealed class ScreenFlow
    {
        private readonly RectTransform canvas;
        private readonly GameDatabase database;
        private readonly Func<bool> hasSavedRun;
        private readonly Func<RunState> loadSavedRun;
        private readonly RunAutosave autosave;
        private readonly PauseSettingsOverlay pause;
        private RectTransform currentView;
        private CanvasGroup currentViewInput;
        private CombatScreen currentCombat;

        public ScreenId CurrentScreen { get; private set; }

        public ScreenFlow(RectTransform canvas, GameDatabase database,
            Func<bool> hasSavedRun = null, Func<RunState> loadSavedRun = null)
            : this(canvas, database, hasSavedRun, loadSavedRun, null) { }

        internal ScreenFlow(RectTransform canvas, GameDatabase database, Func<bool> hasSavedRun,
            Func<RunState> loadSavedRun, RunAutosave autosave)
        {
            this.canvas = canvas;
            this.database = database;
            this.hasSavedRun = hasSavedRun;
            this.loadSavedRun = loadSavedRun;
            this.autosave = autosave;
            pause = new PauseSettingsOverlay(canvas, SetPaused, ShowLobby);
        }

        public void ShowLobby()
        {
            Show(ScreenId.Lobby, root =>
            {
                var lobby = new LobbyScreen(root);
                lobby.OnStartClicked += ShowCharacterSelect;
                lobby.OnContinueClicked += ContinueRun;
                lobby.SetContinueAvailable(loadSavedRun != null && hasSavedRun?.Invoke() == true);
            });
        }

        public void ShowCharacterSelect() =>
            Show(ScreenId.CharacterSelect, root =>
                new CharacterSelectScreen(root, database, ShowCombat, ShowLobby));

        public void ShowCombat(RunState run) => ShowCombat(run, null);

        private void ShowCombat(RunState run, RoomCheckpoint checkpoint)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));

            CombatScreen combat = null;
            Show(ScreenId.Combat, root => combat = new CombatScreen(root, database, run, ShowLobby, autosave, checkpoint));
            currentCombat = combat;
        }

        public void Tick(float deltaTime)
        {
            if (UiMotion.IsPlayingWithin(canvas))
                return;

            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (!pause.IsOpen && currentCombat?.TryConsumeEscape() == true)
                    return;

                pause.HandleEscape();
                return;
            }

            currentCombat?.Tick(deltaTime);
        }

        private void SetPaused(bool paused)
        {
            currentCombat?.SetPaused(paused);
            if (!currentViewInput)
                return;

            currentViewInput.interactable = !paused;
            currentViewInput.blocksRaycasts = !paused;
        }

        private void ContinueRun()
        {
            var run = hasSavedRun?.Invoke() == true ? loadSavedRun?.Invoke() : null;
            if (run != null)
                ShowCombat(run, autosave?.LoadRoom());
            else
                ShowLobby();
        }

        private void Show(ScreenId screen, Action<RectTransform> build)
        {
            var next = UiKit.Panel(canvas, screen + "Screen", Color.clear).rectTransform;
            var input = next.gameObject.AddComponent<CanvasGroup>();
            try
            {
                build(next);
            }
            catch
            {
                next.gameObject.SetActive(false);
                Object.Destroy(next.gameObject);
                throw;
            }

            if (currentView)
            {
                var leaving = currentView;
                currentViewInput.interactable = currentViewInput.blocksRaycasts = false;
                UiMotion.Fade(leaving, leaving, false, () => Object.Destroy(leaving.gameObject), 0.19f);
            }

            currentCombat = null;
            currentView = next;
            currentViewInput = input;
            pause.BringToFront();
            CurrentScreen = screen;
            input.alpha = 0;
            input.interactable = input.blocksRaycasts = false;
            UiMotion.Fade(next, next, true, () =>
            {
                if (next != currentView || pause.IsOpen)
                    return;
                input.interactable = input.blocksRaycasts = true;
                var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
                if (selected && selected.transform.IsChildOf(next))
                    return;
                foreach (var control in next.GetComponentsInChildren<Selectable>())
                {
                    if (control.IsInteractable())
                    {
                        control.Select();
                        break;
                    }
                }
            }, 0.22f);
        }
    }
}
