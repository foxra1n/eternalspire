using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Data;
using EternalSpire.Map;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;

namespace EternalSpire.Presentation
{
    internal sealed class VictoryRewardOverlay
    {
        private readonly RoundModal modal;
        private readonly GameDatabase database;
        private readonly RunState run;
        private readonly Action refresh;
        private readonly Action continueToMap;
        private readonly Action openGear;
        private readonly Action onClaim;
        private const double MaterialDropChance = 0.20;
        private RoomKind roomKind;
        private int credits;
        private EvolutionMaterialDef material;
        private ConsumableDef drop;
        private bool materialClaimed;
        private bool dropResolved;
        private List<CardDef> cards;
        private bool pickingReward;

        [Serializable]
        internal sealed class Checkpoint
        {
            public int credits;
            public string material;
            public string drop;
            public bool materialClaimed;
            public bool dropResolved;
            public string[] cards;
        }

        public bool IsOpen => modal.IsOpen;

        public Checkpoint Capture() => new Checkpoint
        {
            credits = credits,
            material = material ? material.id : null,
            drop = drop ? drop.id : null,
            materialClaimed = materialClaimed,
            dropResolved = dropResolved,
            cards = cards.Select(card => card.id).ToArray()
        };

        public void Restore(RoomKind kind, Checkpoint checkpoint)
        {
            roomKind = kind;
            credits = checkpoint.credits;
            material = database.FindMaterial(checkpoint.material);
            drop = database.FindConsumable(checkpoint.drop);
            materialClaimed = checkpoint.materialClaimed;
            dropResolved = checkpoint.dropResolved;
            cards = (checkpoint.cards ?? Array.Empty<string>()).Select(database.FindCard)
                .Where(card => card && (card.Keywords & CardKeywords.Token) == 0).ToList();
            ShowRewards();
        }

        public VictoryRewardOverlay(RectTransform parent, GameDatabase database, RunState run, Action refresh,
            Action continueToMap, Action openGear, Action onClaim = null)
        {
            modal = new RoundModal(parent, "VictoryRewardOverlay", 710, 398);
            this.database = database;
            this.run = run;
            this.refresh = refresh;
            this.continueToMap = continueToMap;
            this.openGear = openGear;
            this.onClaim = onClaim;
        }

        public void Prepare(RoomKind kind)
        {
            roomKind = kind;
            credits = kind == RoomKind.Boss ? 45 : kind == RoomKind.Elite ? 30 : 15;
            materialClaimed = false;
            dropResolved = false;
            var loot = run.Rng.Loot;
            material = null;
            if (run.Chapter >= 2 && (kind == RoomKind.Elite || kind == RoomKind.Boss) &&
                loot.NextDouble() < MaterialDropChance)
            {
                var materials = database.materials.Where(def => def && def.IsUnlocked(run.Chapter) &&
                    (def.id != "blood_pack" || run.Chapter >= EquipmentRules.BloodMinChapter)).ToArray();
                if (materials.Length > 0)
                    material = materials[loot.Next(materials.Length)];
            }

            cards = EligibleCards(database, run);
            run.Rng.Reward.Shuffle(cards);
            cards = cards.Take(3).ToList();

            drop = null;
            if (kind == RoomKind.Elite || kind == RoomKind.Boss || loot.NextDouble() < 0.35)
            {
                var consumables = database.consumables.Where(def => def).ToArray();
                if (consumables.Length > 0)
                    drop = consumables[loot.Next(consumables.Length)];
            }
        }

        internal static List<CardDef> EligibleCards(GameDatabase database, RunState run)
        {
            var upgrades = new HashSet<CardDef>(database.cards.Where(def => def && def.upgraded).Select(def => def.upgraded));
            return database.cards.Where(def => def && !string.IsNullOrEmpty(def.id) && !def.weaponSkillSlot && !upgrades.Contains(def)
                    && !def.id.EndsWith("_plus", StringComparison.Ordinal)
                    && (def.Keywords & CardKeywords.Token) == 0
                    && (def.Owner == run.Hero || def.Owner == CharacterTag.Common || def.Owner == CharacterTag.Ally))
                .GroupBy(def => def.id).Select(group => group.First()).ToList();
        }

        internal static string ContinueLabel(int chapter) => chapter < ChapterRouteGenerator.MaxChapter
            ? $"다음 챕터로 (챕터 {chapter + 1})" : "원정 완료 · 로비";

        public bool TryConsumeEscape()
        {
            if (!IsOpen || !pickingReward)
                return false;

            ShowRewards();
            return true;
        }

        public void ShowRewards()
        {
            pickingReward = false;
            var panel = modal.Show("전투 승리 · 보상");
            var row = RewardButton("ClaimCredits", $"+{credits} 크레딧", "크레딧 수령 완료", 92, credits > 0, () =>
            {
                run.Wallet.Add(credits);
                credits = 0;
                onClaim?.Invoke();
                ShowRewards();
            });
            float y = 42;
            Button materialButton = null;
            if (material || materialClaimed)
            {
                materialButton = RewardButton("ClaimMaterial", material ? $"진화 재료 · {database.T(material.nameKey)} ×1" : "",
                    "진화 재료 수령 완료", y, material != null, () =>
                    {
                        run.Materials.Add(material.id);
                        material = null;
                        materialClaimed = true;
                        onClaim?.Invoke();
                        ShowRewards();
                    });
                AddButtonIcon(materialButton, material ? material.icon : null);
                y -= 50;
            }
            var cardButton = RewardButton("CardReward", $"카드 보상 ({cards.Count}택1)", "카드 보상 처리 완료", y,
                cards.Count > 0, ShowCards);
            string kind = drop && drop.Kind == ConsumableKind.Food ? "음식" : "물약";
            var consumableButton = RewardButton("ClaimConsumable", drop ? $"{kind} · {database.T(drop.nameKey)}" : "",
                dropResolved ? "소모품 보상 처리 완료" : "소모품 보상 없음", y - 50, drop != null, ClaimConsumable);
            AddButtonIcon(consumableButton, drop ? drop.icon : null);
            if (credits > 0 || material || cards.Count > 0 || drop)
                Label(panel, "Unclaimed", "선택하지 않은 보상은 두고 갑니다.", 15, Muted, 0, -101, 440, 27);

            bool boss = roomKind == RoomKind.Boss;
            var next = ButtonAt(panel, boss ? "NextChapter" : "ContinueToMap",
                boss ? ContinueLabel(run.Chapter) : "계속 (지도 열기)", Accent, Background, 91, -146, 256, 44, () =>
            {
                if (!IsOpen)
                    return;
                modal.Close();
                continueToMap();
            });
            ButtonAt(panel, "RewardGear", "장비 진화", Surface, Foreground, -140, -146, 176, 44, openGear)
                .interactable = run.CanChangeGear;
            (new[] { row, materialButton, cardButton, consumableButton }.FirstOrDefault(button => button && button.interactable)
                ?? next).Select();
            refresh();

            Button RewardButton(string id, string activeLabel, string inactiveLabel, float y, bool available, Action action)
            {
                var button = ButtonAt(panel, id, available ? activeLabel : inactiveLabel, Surface,
                    available ? Foreground : Muted, 0, y, 440, 42, action);
                button.interactable = available;
                return button;
            }
        }

        private void ShowCards()
        {
            pickingReward = true;
            var panel = modal.Show("카드 보상 · 한 장 선택");
            for (int i = 0; i < cards.Count; i++)
            {
                CardDef card = cards[i];
                var button = TacticalCardButton(panel, $"RewardCard_{card.id}", card, card.art,
                    database.T(card.nameKey), database.T(card.descriptionKey),
                    (i - (cards.Count - 1) * 0.5f) * 188, -2, 158, 218, () =>
                    {
                        run.AddCard(card);
                        FinishCardReward();
                    });
                if (i == 0)
                    button.Select();
            }
            ButtonAt(panel, "SkipCard", "건너뛰기", Surface, Foreground, 0, -142, 160, 40, FinishCardReward);
        }

        private void FinishCardReward()
        {
            cards.Clear();
            onClaim?.Invoke();
            ShowRewards();
        }

        private void ClaimConsumable()
        {
            if (run.Consumables.TryAdd(drop, out var failure))
                FinishConsumableReward();
            else if (failure == ConsumableFail.Full)
                ShowReplacement();
        }

        private void ShowReplacement()
        {
            pickingReward = true;
            string kind = drop.Kind == ConsumableKind.Food ? "음식" : "물약";
            var panel = modal.Show($"{kind} 슬롯이 가득 찼습니다");
            Label(panel, "Incoming", $"획득할 {kind} · {database.T(drop.nameKey)}", 20, Accent, 0, 99, 590, 36);
            var carried = run.Consumables.SlotsFor(drop.Kind);
            for (int i = 0; i < carried.Count; i++)
            {
                int slot = i;
                var item = carried[i];
                var button = ButtonAt(panel, $"ReplaceSlot_{i}", $"{i + 1}번 슬롯 교체 · {database.T(item.NameKey)}",
                    Surface, Foreground, 0, 44 - 49 * i, 450, 41, () => ReplaceConsumable(slot));
                var definition = item as ConsumableDef ?? database.FindConsumable(item.Id);
                AddButtonIcon(button, definition ? definition.icon : null);
            }
            ButtonAt(panel, "DiscardDrop", "새 보상 버리기", Surface, Foreground,
                0, -137, 210, 42, FinishConsumableReward).Select();
        }

        private void ReplaceConsumable(int slot)
        {
            var carried = run.Consumables.SlotsFor(drop.Kind);
            if (slot >= carried.Count)
                return;

            // The inventory appends new items. Re-add the following items to preserve their slot numbers.
            var following = carried.Skip(slot + 1).ToArray();
            for (int i = carried.Count - 1; i >= slot; i--)
                run.Consumables.TryDiscard(drop.Kind, i);
            run.Consumables.TryAdd(drop);
            foreach (var item in following)
                run.Consumables.TryAdd(item);
            FinishConsumableReward();
        }

        private void FinishConsumableReward()
        {
            dropResolved = true;
            drop = null;
            onClaim?.Invoke();
            ShowRewards();
        }
    }
}
