using System;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Run;

namespace EternalSpire.Map
{
    /// <summary>
    /// Start room (RoomKind.Start) blessings: entering a run offers one of three boons instead of forcing a fight.
    /// Pure C#; reuses the MysteryEvent model so Presentation can render it like a "?" room.
    /// </summary>
    public static class StartBlessingCatalog
    {
        public const string EventId = "start_blessing";
        public const string Vitality = "vitality";
        public const string Supplies = "supplies";
        public const string Training = "training";

        public const int MaxHpBonus = 6;
        public const int CreditBonus = 60;

        public static readonly MysteryEvent Blessing = new MysteryEvent(EventId, "출발의 축복",
            "루미아 섬에 첫발을 내딛습니다. 여정을 시작하기 전에 하나를 고르세요.", "#E8C15A",
            new MysteryChoice(Vitality, "체력 단련", $"최대 체력 +{MaxHpBonus} (현재 체력도 +{MaxHpBonus})",
                c => c.GainMaxHp(MaxHpBonus)),
            new MysteryChoice(Supplies, "초기 보급", $"크레딧 +{CreditBonus}",
                c => c.GainCredits(CreditBonus)),
            new MysteryChoice(Training, "전술 연마", "무작위(또는 선택) 덱 카드 1장 강화 (+)",
                c => c.UpgradeRandomCard()));

        /// <summary>True for the room that should show the blessing instead of a combat.</summary>
        public static bool AppliesTo(RoomKind kind) => kind == RoomKind.Start;

        /// <summary>
        /// Applies one blessing. For 전술 연마, chosenCardUid picks the deck card to upgrade; when it is null or that card
        /// cannot be upgraded, a random upgradable card is used (Reward stream). pool.UpgradeOf maps a card to its "+".
        /// </summary>
        public static MysteryChoiceResult Execute(RunState run, string choiceId, MysteryEventPool pool = null,
            int? chosenCardUid = null)
        {
            if (choiceId == Training && chosenCardUid.HasValue && run != null && !run.InCombat)
            {
                Func<ICardData, ICardData> upgradeOf = pool?.UpgradeOf;
                CardInstance chosen = run.Deck.FirstOrDefault(c => c.Uid == chosenCardUid.Value);
                ICardData plus = chosen == null || chosen.Upgraded ? null : upgradeOf?.Invoke(chosen.Def);
                if (plus != null)
                {
                    chosen.Def = plus;
                    chosen.Upgraded = true;
                    return new MysteryChoiceResult
                    {
                        EventId = EventId, ChoiceId = Training, CardUpgraded = chosen, Summary = "카드 1장을 강화했습니다."
                    };
                }
            }
            return MysteryEventCatalog.Execute(run, Blessing, choiceId, pool);
        }
    }
}
