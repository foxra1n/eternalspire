using System;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Run;
using UnityEngine;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class GearOverlay
    {
        private readonly RoundModal modal;
        private readonly GameDatabase database;
        private readonly RunState run;
        private readonly Action onClose;
        private readonly Action onEvolve;

        public bool IsOpen => modal.IsOpen;

        public GearOverlay(RectTransform parent, GameDatabase database, RunState run, Action onClose, Action onEvolve = null)
        {
            modal = new RoundModal(parent, "GearOverlay", 850, 430);
            this.database = database;
            this.run = run;
            this.onClose = onClose;
            this.onEvolve = onEvolve;
        }

        public void Close() => modal.Close();

        private RectTransform ShowPanel(bool showDeck)
        {
            var panel = modal.Show(showDeck ? $"현재 덱 보기 · {run.Deck.Count}장" : "5슬롯 장비 & 진화");
            var close = ButtonAt(panel, "CloseGear", "닫기", Surface, Foreground, 353, 182, 88, 35, onClose);
            AddTab("EquipmentTab", "장비 & 진화", -93, !showDeck, () => ShowEquipment());
            AddTab("DeckTab", "현재 덱 보기", 93, showDeck, ShowDeck);
            close.Select();
            return panel;

            void AddTab(string id, string title, float x, bool current, Action select)
            {
                if (current)
                {
                    var tab = PanelAt(panel, id, Accent, x, 116, 178, 35);
                    Text(tab.transform, "Label", title, 18, Background, FontStyle.Bold);
                }
                else
                    ButtonAt(panel, id, title, Surface, Foreground, x, 116, 178, 35, select);
            }
        }

        public void ShowEquipment(string resultMessage = null)
        {
            var panel = ShowPanel(false);
            var slots = (EquipSlot[])Enum.GetValues(typeof(EquipSlot));
            for (int i = 0; i < slots.Length; i++)
            {
                EquipSlot slot = slots[i];
                var equipped = run.Loadout.Get(slot);
                var row = PanelAt(panel, slot.ToString(), Surface, -230, 60 - 45 * i, 342, 39).rectTransform;
                Label(row, "Slot", SlotName(slot), 16, Accent, -125, 0, 68, 33, FontStyle.Bold);
                Label(row, "Item", equipped == null ? "빈 슬롯" : database.T(equipped.NameKey),
                    16, equipped == null ? Muted : Foreground, 17, equipped == null ? 0 : 9, 208, 20,
                    alignment: TextAnchor.MiddleLeft);
                if (equipped == null)
                    continue;
                Label(row, "Grade", GradeName(equipped.Grade), 15, GradeColor(equipped.Grade), 134, 9, 56, 20,
                    FontStyle.Bold);
                Label(row, "Bonuses", StatBonuses(equipped), 13, Muted, 31, -10, 236, 18,
                    alignment: TextAnchor.MiddleLeft);
            }
            var weaponSkill = run.Loadout.Weapon?.WeaponSkillCard;
            Label(panel, "WeaponSkill", $"D 기술 · {(weaponSkill == null ? "없음" : database.T(weaponSkill.NameKey))}",
                16, Accent, -230, -167, 340, 32, FontStyle.Bold, TextAnchor.MiddleLeft);

            var owned = run.Materials.Counts;
            if (owned.Count == 0)
                Label(panel, "Materials", "보유 재료 없음", 16, Accent, 180, 69, 440, 35,
                    alignment: TextAnchor.MiddleLeft);

            float materialWidth = 440f / Mathf.Max(1, owned.Count);
            int materialIndex = 0;
            foreach (var entry in owned.OrderBy(entry => entry.Key))
            {
                var def = database.FindMaterial(entry.Key);
                float x = -40 + (materialIndex++ + 0.5f) * materialWidth;
                var icon = def ? def.icon : null;
                if (icon)
                    ArtworkAt(panel, $"Material_{entry.Key}", icon, x, 84, 28, 28);
                var count = Label(panel, "MaterialCount", $"{(def ? database.T(def.nameKey) : entry.Key)} ×{entry.Value}",
                    13, Accent, x, icon ? 61 : 72, materialWidth - 4, 18);
                count.resizeTextForBestFit = true;
                count.resizeTextMinSize = 9;
                count.resizeTextMaxSize = 13;
            }

            var rules = database.evolutionTable?.rules;
            var options = rules == null ? Array.Empty<EvolutionRule>() : rules
                .Where(rule => rule?.from != null && rule.material != null &&
                    run.Loadout.Get(rule.from.Slot)?.Id == rule.from.id)
                .GroupBy(rule => (rule.from, rule.material)).Select(group => group.First())
                .Where(rule => GetResults(rule).Length > 0).ToArray();
            if (options.Length == 0)
                Label(panel, "NoEvolution", "현재 장비에 사용할 수 있는 진화가 없습니다.", 16, Muted,
                    180, -14, 440, 42, alignment: TextAnchor.MiddleLeft);
            else
            {
                const int rowHeight = 54;
                var list = ScrollList(panel, "EvolutionOptions", 180, -59, 440, 204, options.Length * rowHeight);
                for (int i = 0; i < options.Length; i++)
                {
                    var rule = options[i];
                    var results = GetResults(rule);
                    bool available = CanEvolve(rule);
                    var button = ButtonAt(list, $"Evolve_{rule.from.id}_{rule.material.id}", "",
                        Surface, Foreground, 0, 0, 426, 49, () =>
                        {
                            if (!CanEvolve(rule))
                                return;
                            if (database.evolutionTable.TryEvolve(run, rule.from, rule.material, out var evolved) == EvolveFail.None)
                            {
                                onEvolve?.Invoke();
                                ShowEquipment($"진화 완료 · {database.T(evolved.NameKey)}");
                            }
                        });
                    PlaceListRow((RectTransform)button.transform, i, rowHeight);
                    button.interactable = available;
                    string materialName = database.T(rule.material.nameKey);
                    string title = $"{SlotName(rule.from.Slot)} 진화 · {materialName} ×1";
                    string preview = string.Join(" / ", results.Select(item => item.WeaponSkillCard == null
                        ? database.T(item.NameKey) : $"D {database.T(item.WeaponSkillCard.NameKey)}"));
                    var icon = rule.material.icon;
                    if (icon)
                        ArtworkAt(button.transform, "Icon", icon, -187, 0, 32, 32);
                    float inset = icon ? 22 : 0;
                    Label(button.transform, "Recipe", title, 16, available ? Accent : Muted,
                        inset, 11, 400 - inset * 2, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
                    Label(button.transform, "Result", preview, 15, available ? Foreground : Muted,
                        inset, -11, 400 - inset * 2, 22, alignment: TextAnchor.MiddleLeft);
                }
            }

            Label(panel, "EvolutionStatus", resultMessage ?? (!run.CanChangeGear ? "현재 장비를 변경할 수 없습니다."
                    : "재료를 사용해 장비를 진화합니다."), 15, Muted,
                180, -174, 440, 26, alignment: TextAnchor.MiddleLeft);
        }

        private bool CanEvolve(EvolutionRule rule) =>
            IsOpen && run.CanChangeGear && rule.material.IsUnlocked(run.Chapter) &&
            run.Loadout.Get(rule.from.Slot)?.Id == rule.from.id && run.Materials.Count(rule.material.id) > 0;

        private EquipmentDef[] GetResults(EvolutionRule rule) =>
            run.ValidEvolutionResults(rule.from, database.evolutionTable.Find(rule.from, rule.material))
                .Cast<EquipmentDef>().ToArray();

        private void ShowDeck()
        {
            var panel = ShowPanel(true);
            CardViewer.BuildGrid(panel, "DeckCards", database, run.Deck, -45, 277);
        }

        internal static string CardName(GameDatabase database, CardInstance card)
        {
            string name = database.T(card.Def.NameKey);
            return card.Upgraded && !name.EndsWith("+", StringComparison.Ordinal) ? name + "+" : name;
        }

        private static string StatBonuses(IEquipmentData item)
        {
            var bonuses = new[] { (item.MaxHpBonus, "HP"), (item.DamageBonus, "공격력"), (item.EnergyBonus, "코스트") };
            return string.Join("  ·  ", bonuses.Where(bonus => bonus.Item1 != 0)
                .Select(bonus => $"{(bonus.Item1 > 0 ? "+" : "-")}{bonus.Item2} {Math.Abs(bonus.Item1)}"));
        }

        private static Color GradeColor(EquipmentGrade grade) => grade switch
        {
            EquipmentGrade.Rare => new Color32(107, 190, 255, 255),
            EquipmentGrade.Epic => new Color32(203, 154, 255, 255),
            EquipmentGrade.Legend => new Color32(255, 213, 106, 255),
            EquipmentGrade.Blood => new Color32(255, 113, 127, 255),
            EquipmentGrade.Mythic => new Color32(255, 158, 99, 255),
            EquipmentGrade.Uncommon => new Color32(137, 211, 145, 255),
            _ => Muted
        };

        private static string GradeName(EquipmentGrade grade) => grade switch
        {
            EquipmentGrade.Common => "일반",
            EquipmentGrade.Uncommon => "고급",
            EquipmentGrade.Rare => "희귀",
            EquipmentGrade.Epic => "영웅",
            EquipmentGrade.Legend => "전설",
            EquipmentGrade.Mythic => "신화",
            EquipmentGrade.Blood => "혈템",
            _ => grade.ToString()
        };

        private static string SlotName(EquipSlot slot) => slot switch
        {
            EquipSlot.Weapon => "무기",
            EquipSlot.Body => "몸통",
            EquipSlot.Head => "머리",
            EquipSlot.Arm => "팔",
            EquipSlot.Leg => "다리",
            _ => slot.ToString()
        };
    }
}
