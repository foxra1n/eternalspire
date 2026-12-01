using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class PauseSettingsOverlay
    {
        private static readonly string[] ScreenModeLabels = { "전체화면", "테두리 없는 창모드", "창모드" };
        private static readonly string[] ResolutionLabels =
            GameSettings.Resolutions.Select(size => $"{size.x}x{size.y}").ToArray();

        private readonly RectTransform layer;
        private readonly RoundModal pause;
        private readonly RoundModal settings;
        private readonly Button gear;
        private readonly Action<bool> onPauseChanged;
        private readonly Action onTitle;
        private GameObject previousSelection;

        public bool IsOpen => pause.IsOpen || settings.IsOpen;

        public PauseSettingsOverlay(RectTransform canvas, Action<bool> onPauseChanged, Action onTitle)
        {
            this.onPauseChanged = onPauseChanged;
            this.onTitle = onTitle;
            layer = Panel(canvas, "PauseSettings", Color.clear).rectTransform;
            gear = ButtonAt(layer, "PauseGear", "설정", Surface, Foreground, -35, -20, 52, 30, Open);
            HudArt.IconButton(gear, HudSymbol.Gear);
            var rect = (RectTransform)gear.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            gear.GetComponentInChildren<Text>().fontSize = 14;
            pause = new RoundModal(layer, "PauseMenu", 330, 284);
            settings = new RoundModal(layer, "SettingsModal", 532, 460);
        }

        public void BringToFront() => layer.SetAsLastSibling();

        public void Open()
        {
            if (IsOpen || UiMotion.IsPlayingWithin(layer.parent))
                return;

            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            gear.gameObject.SetActive(false);
            ShowPauseMenu();
            onPauseChanged(true);
        }

        public void HandleEscape()
        {
            if (settings.IsOpen)
                CloseSettings();
            else if (pause.IsOpen)
                Close();
            else
                Open();
        }

        private void Close()
        {
            pause.Close();
            gear.gameObject.SetActive(true);
            onPauseChanged(false);
            var selection = previousSelection ? previousSelection.GetComponent<Selectable>() : null;
            if (selection && selection.IsActive() && selection.IsInteractable())
                selection.Select();
            else
                gear.Select();
            previousSelection = null;
        }

        private void ShowPauseMenu()
        {
            var panel = pause.Show("일시정지");
            ButtonAt(panel, "OpenSettings", "설정", Accent, Background, 0, 38, 252, 40, ShowSettings).Select();
            ButtonAt(panel, "ReturnToTitle", "타이틀로 돌아가기", Surface, Foreground, 0, -11, 252, 40, () =>
            {
                Close();
                onTitle();
            });
            ButtonAt(panel, "QuitGame", "종료", Surface, Foreground, 0, -60, 252, 40, Application.Quit);
            ButtonAt(panel, "Resume", "계속하기", Surface, Foreground, 0, -109, 252, 40, Close);
        }

        private void ShowSettings()
        {
            var panel = settings.Show("설정");
            pause.Close();
            var master = VolumeSlider(panel, "MasterVolume", "전체 음량", 136, GameSettings.MasterVolume,
                value => GameSettings.MasterVolume = value);
            VolumeSlider(panel, "SfxVolume", "효과음 음량", 92, GameSettings.SfxVolume,
                value => GameSettings.SfxVolume = value);
            VolumeSlider(panel, "VoiceVolume", "음성 음량", 48, GameSettings.VoiceVolume,
                value => GameSettings.VoiceVolume = value);
            ChoiceRow(panel, "ScreenMode", "화면 모드", 4, ScreenModeLabels, GameSettings.ScreenModeIndex,
                index => GameSettings.ScreenModeIndex = index);
            ChoiceRow(panel, "Resolution", "해상도", -40, ResolutionLabels, GameSettings.ResolutionIndex,
                index => GameSettings.ResolutionIndex = index);
            VolumeSlider(panel, "ScreenShake", "화면 흔들림", -84, GameSettings.ShakeStrength,
                value => GameSettings.ShakeStrength = value);

            ButtonAt(panel, "RestoreDefaults", "기본값", Surface, Foreground, -71, -169, 126, 40, () =>
            {
                GameSettings.RestoreDefaults();
                ShowSettings();
            });
            ButtonAt(panel, "CloseSettings", "닫기", Accent, Background, 71, -169, 126, 40, CloseSettings);
            master.Select();
        }

        private void CloseSettings()
        {
            GameSettings.Save();
            ShowPauseMenu();
            settings.Close();
        }

        private static Slider VolumeSlider(RectTransform panel, string name, string title, float y, float value,
            Action<float> onChange)
        {
            Label(panel, name + "Title", title, 16, Foreground, -171, y, 140, 30, FontStyle.Bold,
                TextAnchor.MiddleLeft);
            var amount = Label(panel, "Amount", Percent(value), 15, Accent, 212, y, 60, 30, FontStyle.Bold);
            var track = PanelAt(panel, name, WellColor, 31, y, 280, 26);
            track.raycastTarget = true;
            var fillArea = PanelAt(track.transform, "FillArea", Color.clear, 0, 0, 260, 6).rectTransform;
            var fill = Panel(fillArea, "Fill", Accent).rectTransform;
            var handleArea = PanelAt(track.transform, "HandleArea", Color.clear, 0, 0, 260, 26).rectTransform;
            var handle = PanelAt(handleArea, "Handle", Color.white, 0, 0, 14, 22);

            var slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(newValue =>
            {
                onChange(newValue);
                amount.text = Percent(newValue);
            });
            return slider;
        }

        private static void ChoiceRow(RectTransform panel, string name, string title, float y, string[] labels,
            int selected, Action<int> onChange)
        {
            Label(panel, name + "Title", title, 16, Foreground, -171, y, 140, 30, FontStyle.Bold,
                TextAnchor.MiddleLeft);

            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                buttons[i] = ButtonAt(panel, name + i, labels[i], Surface, Foreground, -61 + 124 * i, y,
                    120, 32, () =>
                    {
                        onChange(index);
                        ColorChoices(buttons, index);
                    });
                buttons[i].GetComponentInChildren<Text>().fontSize = 13;
            }
            ColorChoices(buttons, selected);
        }

        private static void ColorChoices(Button[] buttons, int selected)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                Color background = i == selected ? Accent : Surface;
                var colors = buttons[i].colors;
                colors.normalColor = background;
                colors.highlightedColor = colors.selectedColor = Color.Lerp(background, Color.white, 0.15f);
                colors.pressedColor = Color.Lerp(background, Color.black, 0.22f);
                buttons[i].colors = colors;
                buttons[i].GetComponentInChildren<Text>().color = i == selected ? Background : Foreground;
            }
        }

        private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100)}%";

        private static readonly Color WellColor = new Color32(31, 42, 57, 255);
    }
}
