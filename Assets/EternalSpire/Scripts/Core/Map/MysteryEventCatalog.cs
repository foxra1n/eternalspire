using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Rng;
using EternalSpire.Run;

namespace EternalSpire.Map
{
    /// <summary>Content a "?" event may grant. Empty pools fall back to credits.</summary>
    public sealed class MysteryEventPool
    {
        public IReadOnlyList<IConsumableData> Consumables { get; }
        public IReadOnlyList<ICardData> Cards { get; }
        /// <summary>Rare rewards (연구소 실험). Empty = Cards.</summary>
        public IReadOnlyList<ICardData> RareCards { get; }
        /// <summary>Maps a card to its "+" version, or null when it has none.</summary>
        public Func<ICardData, ICardData> UpgradeOf { get; }

        public MysteryEventPool(IReadOnlyList<IConsumableData> consumables = null, IReadOnlyList<ICardData> cards = null,
            IReadOnlyList<ICardData> rareCards = null, Func<ICardData, ICardData> upgradeOf = null)
        {
            Consumables = consumables ?? Array.Empty<IConsumableData>();
            Cards = cards ?? Array.Empty<ICardData>();
            RareCards = rareCards ?? Array.Empty<ICardData>();
            UpgradeOf = upgradeOf;
        }
    }

    /// <summary>What one choice did. All state changes already went through RunState APIs.</summary>
    public sealed class MysteryChoiceResult
    {
        public string EventId { get; internal set; }
        public string ChoiceId { get; internal set; }
        public int CreditsGained { get; internal set; }
        public int CreditsSpent { get; internal set; }
        public int HpHealed { get; internal set; }
        public int HpLost { get; internal set; }
        public int MaxHpGained { get; internal set; }
        /// <summary>The rolled consumable (also set when the slots were full and it was not granted).</summary>
        public IConsumableData Consumable { get; internal set; }
        /// <summary>False when the slots were full: UI must offer replace/discard (never drop silently).</summary>
        public bool ConsumableGranted { get; internal set; }
        public CardInstance CardAdded { get; internal set; }
        /// <summary>The deck copy that became its "+" version (Def already swapped).</summary>
        public CardInstance CardUpgraded { get; internal set; }
        /// <summary>A trap went off (supply crate).</summary>
        public bool Trapped { get; internal set; }
        /// <summary>기습 전투: the caller must start an ambush combat. The catalog never touches the phase.</summary>
        public bool StartsCombat { get; internal set; }
        /// <summary>Korean one-line log of what happened.</summary>
        public string Summary { get; internal set; } = "";
    }

    /// <summary>One button of an event.</summary>
    public sealed class MysteryChoice
    {
        public string Id { get; }
        public string Label { get; }
        /// <summary>Short preview of the effect shown under the label.</summary>
        public string EffectHint { get; }
        private readonly Func<RunState, bool> canChoose;
        private readonly Action<MysteryEventContext> execute;

        public MysteryChoice(string id, string label, string effectHint, Action<MysteryEventContext> execute,
            Func<RunState, bool> canChoose = null)
        {
            Id = id;
            Label = label;
            EffectHint = effectHint;
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canChoose = canChoose;
        }

        /// <summary>False greys the button out (e.g. not enough credits).</summary>
        public bool CanChoose(RunState run) => run != null && (canChoose == null || canChoose(run));

        internal void Run(MysteryEventContext context) => execute(context);
    }

    /// <summary>A choice-based "?" room: title, text, accent color and 2-3 choices.</summary>
    public sealed class MysteryEvent
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        /// <summary>"#RRGGBB" (Core has no UnityEngine.Color).</summary>
        public string AccentColor { get; }
        public IReadOnlyList<MysteryChoice> Choices { get; }

        public MysteryEvent(string id, string title, string description, string accentColor, params MysteryChoice[] choices)
        {
            Id = id;
            Title = title;
            Description = description;
            AccentColor = accentColor;
            Choices = choices ?? Array.Empty<MysteryChoice>();
        }

        public MysteryChoice FindChoice(string choiceId) => Choices.FirstOrDefault(c => c.Id == choiceId);
    }

    /// <summary>Execution helpers for choices. Every roll comes from RunState.Rng.Reward in a fixed order.</summary>
    public sealed class MysteryEventContext
    {
        public RunState Run { get; }
        public MysteryEventPool Pool { get; }
        public MysteryChoiceResult Result { get; }
        public SeededRandom Rng => Run.Rng.Reward;
        /// <summary>0 in chapter 1; amounts scale by this.</summary>
        public int ChapterStep => Math.Max(0, Run.Chapter - 1);

        private readonly List<string> log = new List<string>();

        internal MysteryEventContext(RunState run, MysteryEventPool pool, MysteryChoiceResult result)
        {
            Run = run;
            Pool = pool;
            Result = result;
        }

        internal string Log => log.Count == 0 ? "아무 일도 일어나지 않았습니다." : string.Join(" ", log);

        public int PercentOfMaxHp(int percent) => (int)Math.Ceiling(Run.MaxHp * Math.Max(0, percent) / 100.0);

        public void HealPercent(int percent)
        {
            int healed = Run.Heal(PercentOfMaxHp(percent));
            Result.HpHealed += healed;
            log.Add($"체력을 {healed} 회복했습니다.");
        }

        /// <summary>Never kills: HP floors at 1.</summary>
        public void LoseHp(int amount)
        {
            int before = Run.Hp;
            Run.SetHp(Math.Max(Math.Min(1, before), before - Math.Max(0, amount)));
            int lost = before - Run.Hp;
            Result.HpLost += lost;
            log.Add($"체력을 {lost} 잃었습니다.");
        }

        public void GainCredits(int amount)
        {
            amount = Math.Max(0, amount);
            Run.Wallet.Add(amount);
            Result.CreditsGained += amount;
            log.Add($"크레딧 {amount}을 얻었습니다.");
        }

        public bool SpendCredits(int amount)
        {
            if (!Run.Wallet.TrySpend(amount))
                return false;
            Result.CreditsSpent += amount;
            log.Add($"크레딧 {amount}을 지불했습니다.");
            return true;
        }

        /// <summary>rng[min, max] + perChapter * (chapter - 1).</summary>
        public int ScaledCredits(int min, int max, int perChapter) => Rng.Next(min, max + 1) + perChapter * ChapterStep;

        public void GainMaxHp(int amount)
        {
            Run.SetMaxHp(Run.MaxHp + amount);
            int healed = Run.Heal(amount);
            Result.MaxHpGained += amount;
            Result.HpHealed += healed;
            log.Add($"최대 체력이 {amount} 증가했습니다.");
        }

        /// <summary>Rolls a consumable; empty pool = fallbackCredits.</summary>
        public void GainConsumable(int fallbackCredits)
        {
            if (Pool.Consumables.Count == 0)
            {
                GainCredits(fallbackCredits);
                return;
            }
            IConsumableData item = Pool.Consumables[Rng.Next(Pool.Consumables.Count)];
            Result.Consumable = item;
            Result.ConsumableGranted = Run.Consumables.TryAdd(item);
            log.Add(Result.ConsumableGranted ? "소모품을 얻었습니다." : "소모품을 얻었지만 슬롯이 가득 찼습니다.");
        }

        /// <summary>Rolls a card (rare pool first when asked); empty pools = fallbackCredits.</summary>
        public void GainCard(bool rare, int fallbackCredits)
        {
            IReadOnlyList<ICardData> pool = rare && Pool.RareCards.Count > 0 ? Pool.RareCards : Pool.Cards;
            if (pool.Count == 0)
            {
                GainCredits(fallbackCredits);
                return;
            }
            Result.CardAdded = Run.AddCard(pool[Rng.Next(pool.Count)]);
            log.Add("카드를 덱에 추가했습니다.");
        }

        /// <summary>Upgrades a random non-upgraded deck card that has a "+" version. False when none can be.</summary>
        public bool UpgradeRandomCard()
        {
            if (Pool.UpgradeOf == null)
                return false;
            List<CardInstance> candidates = Run.Deck.Where(c => !c.Upgraded && Pool.UpgradeOf(c.Def) != null).ToList();
            if (candidates.Count == 0)
            {
                log.Add("강화할 카드가 없습니다.");
                return false;
            }
            CardInstance card = candidates[Rng.Next(candidates.Count)];
            card.Def = Pool.UpgradeOf(card.Def);
            card.Upgraded = true;
            Result.CardUpgraded = card;
            log.Add("카드 1장을 강화했습니다.");
            return true;
        }

        public void StartAmbush()
        {
            Result.StartsCombat = true;
            log.Add("기습 전투가 시작됩니다!");
        }

        public void Note(string line) => log.Add(line);
    }

    /// <summary>
    /// Choice-based "?" events (StS-style) on Lumia Island. Pure C#, deterministic: the event roll and every choice
    /// roll come from RunState.Rng.Reward. MysteryRoomResolver (one-shot random outcome) stays available unchanged.
    /// </summary>
    public static class MysteryEventCatalog
    {
        public const string Hospital = "ev_abandoned_hospital";
        public const string ResearchLab = "ev_research_lab";
        public const string WildAnimals = "ev_wild_animals";
        public const string SupplyCrate = "ev_supply_crate";
        public const string Merchant = "ev_wandering_merchant";
        public const string Campfire = "ev_campfire";

        public const int MerchantPrice = 50;

        /// <summary>Crate: chance (out of 100) that opening it is good.</summary>
        public const int CrateGoodChance = 70;
        /// <summary>Sneaking past the animals: chance (out of 100) to be noticed and take a scratch.</summary>
        public const int SneakScratchChance = 50;

        public static readonly IReadOnlyList<MysteryEvent> All = new[]
        {
            new MysteryEvent(Hospital, "버려진 병원",
                "인적 끊긴 병원 응급실. 아직 작동하는 치료 장비와 굴러다니는 약품, 그리고 누군가 두고 간 크레딧이 보입니다.",
                "#5FB7A8",
                new MysteryChoice("treat", "치료 장비를 쓴다", "최대 체력의 20% 회복 · 무작위 카드 1장 강화(+)",
                    c => { c.HealPercent(20); c.UpgradeRandomCard(); }),
                new MysteryChoice("credits", "크레딧을 챙긴다", "크레딧 35~50 (+챕터당 15)",
                    c => c.GainCredits(c.ScaledCredits(35, 50, 15))),
                new MysteryChoice("medicine", "약품을 챙긴다", "무작위 소모품 1개",
                    c => c.GainConsumable(40))),

            new MysteryEvent(ResearchLab, "비밀 연구소",
                "실험체 데이터가 흐르는 연구 단말기. 위험한 실험에 몸을 맡기면 강력한 기술을 얻을 수 있을지도 모릅니다.",
                "#9B6BE0",
                new MysteryChoice("experiment", "실험에 참여한다", "체력 8 (+챕터당 3) 잃음 · 희귀 카드 1장",
                    c => { c.LoseHp(8 + 3 * c.ChapterStep); c.GainCard(true, 60); }),
                new MysteryChoice("serum", "강화 혈청을 맞는다", "체력 12 (+챕터당 3) 잃음 · 최대 체력 +6",
                    c => { c.LoseHp(12 + 3 * c.ChapterStep); c.GainMaxHp(6); }),
                new MysteryChoice("leave", "조용히 떠난다", "아무 일도 일어나지 않습니다",
                    c => c.Note("연구소를 뒤로하고 떠났습니다."))),

            new MysteryEvent(WildAnimals, "야생동물 무리",
                "숲길 너머에서 낮은 울음소리가 들립니다. 굶주린 들개와 늑대가 먹잇감을 찾고 있습니다.",
                "#C8743A",
                new MysteryChoice("fight", "싸운다", "기습 전투 시작 (승리 시 전투 보상)",
                    c => c.StartAmbush()),
                new MysteryChoice("sneak", "몰래 지나간다", "50% 확률로 들켜 체력 3~6 잃음",
                    c =>
                    {
                        if (c.Rng.Next(100) < SneakScratchChance)
                            c.LoseHp(c.Rng.Next(3, 7) + c.ChapterStep);
                        else
                            c.Note("들키지 않고 무사히 지나갔습니다.");
                    })),

            new MysteryEvent(SupplyCrate, "수상한 보급 상자",
                "하늘에서 떨어진 보급 상자. 잠금장치에 작은 장치가 붙어 있습니다. 함정일까요, 행운일까요?",
                "#E0B341",
                new MysteryChoice("open", "연다", "70%: 크레딧·소모품·카드 중 하나 / 30%: 함정 피해 4~7",
                    c =>
                    {
                        if (c.Rng.Next(100) >= CrateGoodChance)
                        {
                            c.Result.Trapped = true;
                            c.Note("함정이 작동했습니다!");
                            c.LoseHp(c.Rng.Next(4, 8) + 2 * c.ChapterStep);
                            return;
                        }
                        switch (c.Rng.Next(3))
                        {
                            case 0: c.GainCredits(c.ScaledCredits(40, 60, 15)); break;
                            case 1: c.GainConsumable(50); break;
                            default: c.GainCard(false, 50); break;
                        }
                    }),
                new MysteryChoice("leave", "그냥 둔다", "아무 일도 일어나지 않습니다",
                    c => c.Note("상자를 건드리지 않았습니다."))),

            new MysteryEvent(Merchant, "떠돌이 상인",
                "하이퍼루프 정거장 옆, 코트를 깊게 눌러쓴 상인이 손짓합니다. \"좋은 물건 있어. 싸게 줄게.\"",
                "#4F8FE0",
                new MysteryChoice("buy", $"크레딧 {MerchantPrice} 지불", "무작위 소모품 1개 · 무작위 카드 1장 강화(+)",
                    c =>
                    {
                        if (!c.SpendCredits(MerchantPrice))
                            return;
                        c.GainConsumable(0);
                        c.UpgradeRandomCard();
                    },
                    run => run.Wallet.CanAfford(MerchantPrice)),
                new MysteryChoice("refuse", "거절한다", "아무 일도 일어나지 않습니다",
                    c => c.Note("상인은 어깨를 으쓱하고 사라졌습니다."))),

            new MysteryEvent(Campfire, "꺼져가는 모닥불",
                "누군가 급히 떠난 흔적. 아직 온기가 남은 모닥불 곁에서 잠시 쉬거나 수련할 수 있습니다.",
                "#E06A4F",
                new MysteryChoice("rest", "쉰다", "최대 체력의 15% 회복",
                    c => c.HealPercent(15)),
                new MysteryChoice("train", "수련한다", "무작위 카드 1장 강화(+)",
                    c =>
                    {
                        if (!c.UpgradeRandomCard())
                            c.HealPercent(10);
                    })),
        };

        public static MysteryEvent Find(string eventId) => All.FirstOrDefault(e => e.Id == eventId);

        /// <summary>Picks an event (one Reward roll), skipping excluded ids unless that leaves nothing.</summary>
        public static MysteryEvent Roll(RunState run, IEnumerable<string> exclude = null)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            var skip = new HashSet<string>(exclude ?? Enumerable.Empty<string>());
            List<MysteryEvent> options = All.Where(e => !skip.Contains(e.Id)).ToList();
            if (options.Count == 0)
                options = All.ToList();
            return options[run.Rng.Reward.Next(options.Count)];
        }

        /// <summary>Applies a choice. Out of combat only; unavailable choices (CanChoose false) do nothing.</summary>
        public static MysteryChoiceResult Execute(RunState run, MysteryEvent ev, string choiceId, MysteryEventPool pool = null)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            if (ev == null)
                throw new ArgumentNullException(nameof(ev));
            if (run.InCombat)
                throw new InvalidOperationException("Mystery events resolve out of combat.");
            MysteryChoice choice = ev.FindChoice(choiceId)
                ?? throw new ArgumentException($"Event {ev.Id} has no choice {choiceId}.", nameof(choiceId));

            var result = new MysteryChoiceResult { EventId = ev.Id, ChoiceId = choice.Id };
            var context = new MysteryEventContext(run, pool ?? new MysteryEventPool(), result);
            if (!choice.CanChoose(run))
            {
                result.Summary = "선택할 수 없습니다.";
                return result;
            }
            choice.Run(context);
            result.Summary = context.Log;
            return result;
        }

        public static MysteryChoiceResult Execute(RunState run, string eventId, string choiceId, MysteryEventPool pool = null) =>
            Execute(run, Find(eventId) ?? throw new ArgumentException($"Unknown event {eventId}.", nameof(eventId)),
                choiceId, pool);
    }
}
