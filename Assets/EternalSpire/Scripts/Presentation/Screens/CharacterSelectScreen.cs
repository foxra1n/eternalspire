using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    public sealed class CharacterSelectScreen
    {
        private readonly GameDatabase database;
        private readonly List<(CharacterDef Hero, Image Frame)> choices = new List<(CharacterDef, Image)>();
        private readonly Image backdrop;
        private readonly Image halo;
        private readonly Image portrait;
        private readonly RectTransform silhouette;
        private readonly Text heroName;
        private readonly Text role;
        private readonly Text hp;
        private readonly Text summary;
        private readonly Text equipment;
        private readonly Text mechanic;
        private readonly Button embark;
        private CharacterDef selectedHero;

        public CharacterSelectScreen(RectTransform parent, GameDatabase database, Action<RunState> onEmbark,
            Action onBack)
        {
            this.database = database;
            var root = Panel(parent, "Roster", Background).rectTransform;
            backdrop = Panel(root, "HeroBackdrop", Surface);

            var artwork = PanelAt(backdrop.transform, "PlaceholderArt", Color.clear, 0, 38, 426, 414).rectTransform;
            artwork.anchorMin = artwork.anchorMax = new Vector2(0.72f, 0.5f);
            halo = Disc(artwork, "Halo", Accent, 0, 30, 328);
            Disc(artwork, "InnerHalo", new Color32(12, 19, 31, 45), 0, 30, 300);
            silhouette = Silhouette(artwork, 0, -3, 350, 386);

            portrait = Panel(root, "Portrait", Color.white);
            portrait.preserveAspect = true;
            portrait.rectTransform.anchorMin = new Vector2(0.34f, 0.12f);
            portrait.rectTransform.anchorMax = Vector2.one;
            portrait.gameObject.SetActive(false);

            var heading = Label(root, "Title", "캐릭터 선택", 22, Foreground, 148, -35, 200, 34,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            heading.rectTransform.anchorMin = heading.rectTransform.anchorMax = new Vector2(0, 1);

            var info = PanelAt(root, "HeroDetails", new Color32(12, 19, 31, 224), 211, 36, 326, 230)
                .rectTransform;
            info.anchorMin = info.anchorMax = new Vector2(0, 0.5f);
            PanelAt(info, "DetailRule", Accent, -115, 95, 48, 2);
            heroName = Label(info, "HeroName", "", 41, Foreground, 0, 58, 278, 55, FontStyle.Bold,
                TextAnchor.MiddleLeft);
            hp = Label(info, "MaxHP", "", 17, Accent, 0, 21, 278, 25, FontStyle.Bold, TextAnchor.MiddleLeft);
            role = Label(info, "Role", "", 16, Foreground, 0, -10, 278, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
            summary = Label(info, "Summary", "", 16, Muted, 0, -45, 278, 46, alignment: TextAnchor.UpperLeft);
            PanelAt(info, "EquipmentRule", new Color32(255, 255, 255, 34), 0, -70, 278, 1);
            equipment = Label(info, "StarterWeapon", "", 14, Foreground, 0, -93, 278, 38,
                alignment: TextAnchor.MiddleLeft);

            var mode = PanelAt(root, "MechanicBar", new Color32(12, 19, 31, 238), 0, 129, 312, 35).rectTransform;
            mode.anchorMin = mode.anchorMax = new Vector2(0.5f, 0);
            mechanic = Label(mode, "Mechanic", "", 15, Accent, 0, 0, 294, 33, FontStyle.Bold);

            var heroes = database.roster.Where(hero => hero != null).ToArray();
            for (int i = 0; i < heroes.Length; i++)
            {
                var hero = heroes[i];
                float x = (i - (heroes.Length - 1) * 0.5f) * 79;
                var frame = PanelAt(root, $"HeroFrame_{hero.id}", Surface, x, 62, 67, 84);
                frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0.5f, 0);
                choices.Add((hero, frame));
                var button = ButtonAt(frame.transform, $"Hero_{hero.id}", "", Background, Foreground,
                    0, 0, 61, 78, () => Select(hero));
                var icon = PanelAt(button.transform, "Icon", Color.Lerp(Background, hero.accentColor, 0.45f),
                    0, 9, 55, 53);
                var iconArt = hero.icon ? hero.icon : hero.portrait;
                if (iconArt)
                {
                    icon.sprite = iconArt;
                    icon.preserveAspect = true;
                    icon.color = Color.white;
                }
                else
                {
                    Silhouette(icon.transform, 0, 0, 47, 49);
                }
                Label(button.transform, "Name", database.T(hero.nameKey), 13, Foreground,
                    0, -27, 60, 20, FontStyle.Bold);
            }

            var back = ButtonAt(root, "Back", "뒤로", Surface, Foreground, 73, 42, 98, 42, onBack);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = Vector2.zero;
            embark = ButtonAt(root, "Embark", "출격", Accent, Background, -104, 43, 160, 50, () =>
            {
                var run = selectedHero.CreateRun(Environment.TickCount);
                run.Consumables.TryAdd(database.FindConsumable(CombatScreen.PotionId));
                run.Consumables.TryAdd(database.FindConsumable(CombatScreen.FoodId));
                onEmbark(run);
            });
            var embarkRect = (RectTransform)embark.transform;
            embarkRect.anchorMin = embarkRect.anchorMax = Vector2.right;
            embark.interactable = false;

            if (heroes.Length > 0)
                Select(heroes[0]);
            else
                summary.text = "선택할 수 있는 캐릭터가 없습니다.";
        }

        private void Select(CharacterDef hero)
        {
            selectedHero = hero;
            backdrop.color = Color.Lerp(Background, hero.accentColor, 0.30f);
            halo.color = Color.Lerp(backdrop.color, hero.accentColor, 0.58f);
            portrait.sprite = hero.portrait;
            portrait.gameObject.SetActive(hero.portrait != null);
            silhouette.parent.gameObject.SetActive(hero.portrait == null);

            heroName.text = database.T(hero.nameKey);
            role.text = database.T(hero.roleKey);
            hp.text = $"♥ {hero.maxHp} HP     ·     크레딧 {hero.startingCredits}";
            summary.text = database.T(hero.summaryKey);
            var weapon = hero.startingWeapon;
            string weaponName = weapon ? database.T(weapon.nameKey) : "—";
            string skillName = weapon && weapon.weaponSkillCard ? database.T(weapon.weaponSkillCard.nameKey) : "—";
            equipment.text = $"시작 무기   {weaponName}\n무기 기술 (D)   {skillName}";
            mechanic.text = hero.hero switch
            {
                CharacterTag.Li => "취기 5칸  ·  과음 시 카드 봉인",
                CharacterTag.Shoichi => "3초 단검 회수  ·  시간이 지나면 피해 감소",
                CharacterTag.Eva => "VF 충·방전  ·  에너지를 모아 기술 사용",
                _ => database.T(hero.roleKey)
            };

            foreach (var choice in choices)
                choice.Frame.color = choice.Hero == hero ? Color.Lerp(hero.accentColor, Foreground, 0.4f) : Surface;
            embark.interactable = true;
        }
    }
}
