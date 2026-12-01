using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Run;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Editor
{
    /// <summary>
    /// Generates the sample content set (Phase 2-9) under Assets/EternalSpire/Content: 3 playable heroes with
    /// starter decks, weapon D skills and ultimates, ally defense cards, consumables, 9 enemies (grouped by EncounterCatalog), and the 5-slot
    /// ER gear ladder (Rare -> Epic -> Legend -> Blood) driven by 생명의 나무 / 운석 / 미스릴 / 포스 코어 / 혈액팩.
    /// Safe to re-run: existing assets are updated in place so GUID references stay valid.
    /// </summary>
    public static class SampleContentBuilder
    {
        public const string ContentRoot = "Assets/EternalSpire/Content";
        public const string DatabasePath = ContentRoot + "/GameDatabase.asset";
        public const string ArtRoot = "Assets/EternalSpire/Art";

        /// <summary>Phase 1 placeholder assets that Phase 2 content replaced.</summary>
        private static readonly string[] ObsoleteAssets =
        {
            "Cards/weapon_skill_d.asset", "Cards/li_drunken_fist.asset", "Cards/eva_vf_charge.asset",
            // Phase 4 replaced the Phase 3 materials with the 5 ER special materials.
            "Materials/mat_iron_ore.asset", "Materials/mat_meteorite.asset", "Materials/mat_mithril.asset",
            // Phase 18: 비약 became Shoichi's timed token, replacing 단검 회수; tokens have no "+" variant.
            "Cards/shoichi_dagger.asset", "Cards/shoichi_biyak_plus.asset",
            // Phase 35: 침착한 대응 was redundant with 수비 + draw cards; replaced by the draw+discard commons.
            "Cards/common_guard_draw.asset", "Cards/common_guard_draw_plus.asset"
        };

        /// <summary>Renamed assets (old -> new path under Content). Moved, not recreated, so GUID references survive.</summary>
        private static readonly (string from, string to)[] RenamedAssets =
        {
            // Phase 5: 호연각 became a 3-hit chain with id li_hoyeongak.
            ("Cards/li_hoyeon_kick.asset", "Cards/li_hoyeongak.asset"),
            ("Cards/li_hoyeon_kick_plus.asset", "Cards/li_hoyeongak_plus.asset")
        };

        [MenuItem("EternalSpire/Build Sample Content")]
        public static void Build()
        {
            EnsureFolder(ContentRoot);
            foreach (string sub in new[] { "Cards", "Characters", "Equipment", "Enemies", "Consumables", "Materials", "Text" })
                EnsureFolder(ContentRoot + "/" + sub);
            foreach ((string from, string to) in RenamedAssets)
            {
                string fromPath = $"{ContentRoot}/{from}", toPath = $"{ContentRoot}/{to}";
                if (AssetDatabase.LoadAssetAtPath<Object>(fromPath) == null)
                    continue;
                if (AssetDatabase.LoadAssetAtPath<Object>(toPath) == null)
                    AssetDatabase.MoveAsset(fromPath, toPath);
                else
                    AssetDatabase.DeleteAsset(fromPath);
            }
            foreach (string obsolete in ObsoleteAssets)
            {
                string path = $"{ContentRoot}/{obsolete}";
                if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
                    AssetDatabase.DeleteAsset(path);
            }

            var texts = new List<TextEntry>();
            void Text(string key, string value) => texts.Add(new TextEntry(key, value));
            var cardNames = new Dictionary<CardDef, string>();
            var upgrades = new List<CardDef>();
            void Named(CardDef card, string name, string desc)
            {
                cardNames[card] = name;
                Text(card.nameKey, name);
                Text(card.descriptionKey, desc);
            }
            // "+" variant for Rest/Campfire upgrades: same shape as the base card, stronger numbers.
            void Plus(CardDef baseCard, int cost, string desc, params IEffect[] effects)
            {
                CardDef plus = Upgraded(baseCard, cost, effects);
                Named(plus, cardNames[baseCard] + "+", desc);
                upgrades.Add(plus);
            }

            EquipmentDef Armor(string id, EquipSlot slot, EquipmentGrade grade, string name, int hp = 0, int dmg = 0,
                int energy = 0)
            {
                EquipmentDef item = Equipment(id, slot, grade, null, null, hp, dmg, energy);
                Text(item.nameKey, name);
                return item;
            }

            // ── Common ──
            CardDef strike = Card("strike", CardType.Attack, CardRarity.Starter, CharacterTag.Common, TargetMode.Enemy, 1,
                new DealDamageEffect(6));
            Named(strike, "타격", "피해를 6 줍니다.");

            CardDef defend = Card("defend", CardType.Skill, CardRarity.Starter, CharacterTag.Common, TargetMode.Self, 1,
                new GainBlockEffect(5));
            Named(defend, "수비", "방어도를 5 얻습니다.");

            // ── Ally defense ──
            CardDef estelle = Ally("ally_estelle_shield", "estelle", TargetMode.Self, new GainBlockEffect(8));
            Named(estelle, "에스텔: 방패 방어", "에스텔이 방패를 듭니다. 방어도를 8 얻습니다.");

            CardDef johan = Ally("ally_johan_blessing", "johan", TargetMode.Enemy, new GainBlockEffect(5),
                new ApplyStatusEffect(StatusIds.Weak, 1, 2, TargetMode.Enemy));
            Named(johan, "요한: 축복의 빛", "방어도를 5 얻습니다. 적에게 약화 2턴을 부여합니다.");

            CardDef mai = Ally("ally_mai_couture", "mai", TargetMode.Self, new GainBlockEffect(6), new DrawCardsEffect(1));
            Named(mai, "마이: 오뜨 꾸뛰르", "방어도를 6 얻습니다. 카드를 1장 뽑습니다.");

            // ── Weapon skills (D) ──
            // Li's D skills are plain attacks (no Drunken): they never spend BAC.
            CardDef liD = WeaponSkill("li_weapon_d", CharacterTag.Li, CardType.Attack, TargetMode.AllEnemies,
                new DealDamageEffect(5, 1, TargetMode.AllEnemies));
            Named(liD, "맹룡과강", "모든 적에게 피해를 5 줍니다. 재사용 대기 2턴.");

            CardDef shoichiD = WeaponSkill("shoichi_weapon_d", CharacterTag.Shoichi, CardType.Skill, TargetMode.Self,
                new DrawCardsEffect(1), new GainPassiveStackEffect(1));
            Named(shoichiD, "망토와 단검", "카드를 1장 뽑습니다. 부당이득 1을 얻습니다. 재사용 대기 2턴.");

            CardDef evaD = WeaponSkill("eva_weapon_d", CharacterTag.Eva, CardType.Attack, TargetMode.Enemy,
                new GainGaugeEffect(2), new DealDamageEffect(5));
            Named(evaD, "별의 소용돌이", "VF 2를 충전합니다. 피해를 5 줍니다. 재사용 대기 2턴.");

            // ── Li Dailin ──
            CardDef liDrink = Card(CharacterDef.LiDrinkCardId, CardType.Skill, CardRarity.Common, CharacterTag.Li,
                TargetMode.Self, 0, new DrinkEffect(1));
            Named(liDrink, "술 마시기", "취기 1을 얻습니다. 취기 5에 도달하면 만취합니다.");

            // 호연각 3-hit chain: only the opener spends BAC; 2타/3타 are free tokens that inherit its empowerment.
            CardDef liKick3 = Card(CharacterDef.LiHoyeongak3Id, CardType.Attack, CardRarity.Special, CharacterTag.Li,
                TargetMode.Enemy, 0, new DealDamageEffect(4));
            liKick3.keywords = CardKeywords.Token | CardKeywords.Exhaust;
            Named(liKick3, "호연각 3타", "토큰. 피해를 4 줍니다. 1타가 취기를 소모했다면 2회 타격하고 타격당 피해 +3. 소멸.");

            CardDef liKick2 = Card(CharacterDef.LiHoyeongak2Id, CardType.Attack, CardRarity.Special, CharacterTag.Li,
                TargetMode.Enemy, 0, new DealDamageEffect(4), new DrunkenChainEffect(CharacterDef.LiHoyeongak3Id));
            liKick2.keywords = CardKeywords.Token | CardKeywords.Exhaust;
            Named(liKick2, "호연각 2타", "토큰. 피해를 4 줍니다. 호연각 3타를 손에 놓습니다. 1타가 취기를 소모했다면 2회 타격하고 타격당 피해 +3. 소멸.");

            CardDef liKick = Card(CharacterDef.LiHoyeongakId, CardType.Attack, CardRarity.Common, CharacterTag.Li,
                TargetMode.Enemy, 1, new DealDamageEffect(6), new DrunkenChainEffect(CharacterDef.LiHoyeongak2Id));
            liKick.keywords = CardKeywords.Drunken;
            Named(liKick, "호연각", "취권. 피해를 6 줍니다. 호연각 2타를 손에 놓습니다. 취기가 있으면 1 소모해 2회 타격하고 타격당 피해 +3 (2타·3타도 강화).");

            // E 술 뿌리기 (replaces 기합 as Li's E): AoE drunken attack; when it spends BAC, Weak 1 to every enemy.
            CardDef liBooze = Card(CharacterDef.LiBoozeSplashId, CardType.Attack, CardRarity.Common, CharacterTag.Li,
                TargetMode.AllEnemies, 1, new DealDamageEffect(7, 1, TargetMode.AllEnemies),
                new DrunkenStatusEffect(StatusIds.Weak, 1, 1, TargetMode.AllEnemies));
            liBooze.keywords = CardKeywords.Drunken;
            Named(liBooze, "술 뿌리기", "취권. 모든 적에게 피해를 7 줍니다. 취기가 있으면 1 소모해 2회 타격하고 타격당 피해 +3, 모든 적에게 약화 1턴을 부여합니다.");

            CardDef liUltimate = Card("li_ultimate", CardType.Attack, CardRarity.Ultimate, CharacterTag.Li,
                TargetMode.Enemy, 3, new DrunkenUltimateEffect(6));
            liUltimate.keywords = CardKeywords.Exhaust;
            Named(liUltimate, "취호격파산", "취기를 모두 소모해 그 수만큼 6 피해를 줍니다. 3 이상이면 적의 행동을 취소합니다. 소멸.");

            CardDef liToken = Card(CharacterDef.LiOverdrunkTokenId, CardType.Attack, CardRarity.Special, CharacterTag.Li,
                TargetMode.Enemy, 0, new DealDamageEffect(3));
            liToken.keywords = CardKeywords.Token | CardKeywords.Exhaust;
            Named(liToken, "취권 연타", "토큰. 피해를 3 줍니다.");

            // ── Shoichi ──
            // Passive 부당이득: 5 stacks → a free 비약. W 비약 is the 3s timed AoE token (never in deck, reward or shop).
            CardDef biyak = Card(CharacterDef.ShoichiBiyakId, CardType.Attack, CardRarity.Special, CharacterTag.Shoichi,
                TargetMode.AllEnemies, 0, new DealDamageEffect(5, 1, TargetMode.AllEnemies), new GainPassiveStackEffect(1));
            biyak.keywords = CardKeywords.Token | CardKeywords.Timed | CardKeywords.Exhaust;
            biyak.timedSeconds = DaggerMechanic.DefaultTimedSeconds;
            Named(biyak, "비약", "토큰. 모든 적에게 피해를 5 줍니다. 부당이득 1을 얻습니다. 3초 뒤 사라지며, 늦게 쓸수록 피해가 줄어듭니다. 소멸.");

            CardDef q2 = Card(CharacterDef.ShoichiQ2Id, CardType.Attack, CardRarity.Special, CharacterTag.Shoichi,
                TargetMode.Enemy, 0, new DealDamageEffect(4), new GainPassiveStackEffect(1), new DropDaggerEffect(1));
            q2.keywords = CardKeywords.Token | CardKeywords.Exhaust;
            Named(q2, "단검 분사", "토큰. 피해를 4 줍니다. 부당이득 1을 얻습니다. 비약 1장을 손에 놓습니다. 소멸.");

            CardDef pyori = Card(CharacterDef.ShoichiPyoriId, CardType.Attack, CardRarity.Common, CharacterTag.Shoichi,
                TargetMode.Enemy, 1, new DealDamageEffect(5), new SpawnShoichiCardEffect(CharacterDef.ShoichiQ2Id));
            Named(pyori, "표리", "피해를 5 줍니다. 단검 분사를 손에 놓습니다.");

            CardDef negotiation = Card(CharacterDef.ShoichiNegotiationId, CardType.Skill, CardRarity.Common,
                CharacterTag.Shoichi, TargetMode.Self, 1, new GainBlockEffect(3), new DropDaggerEffect(1));
            Named(negotiation, "협상", "방어도를 3 얻습니다. 비약 1장을 손에 놓습니다.");

            CardDef shoichiUltimate = Card("shoichi_ultimate", CardType.Attack, CardRarity.Ultimate,
                CharacterTag.Shoichi, TargetMode.Enemy, 3, new DealDamageEffect(5), new DropDaggerEffect(4));
            shoichiUltimate.keywords = CardKeywords.None;
            Named(shoichiUltimate, "무자비", "피해를 5 줍니다. 비약 4장을 손에 놓습니다.");

            // ── Eva ──
            CardDef triad = Card("eva_light_triad", CardType.Attack, CardRarity.Common, CharacterTag.Eva,
                TargetMode.Enemy, 1, new DealDamageEffect(3, 2), new GainGaugeEffect(2));
            Named(triad, "빛의 트라이어드", "피해를 3씩 2번 줍니다. VF 2를 충전합니다.");

            CardDef binding = Card("eva_binding_light", CardType.Skill, CardRarity.Rare, CharacterTag.Eva,
                TargetMode.Enemy, 1, new BindingLightEffect(BindingLightEffect.DefaultVfCost, 2));
            binding.keywords = CardKeywords.Exhaust;
            Named(binding, "속박의 빛", "VF 6 소모. 적에게 약화 2턴을 부여합니다. 소멸.");

            CardDef vfRelease = Card("eva_ultimate", CardType.Attack, CardRarity.Ultimate, CharacterTag.Eva,
                TargetMode.Enemy, 1, new VfBarrageEffect(3, 3));
            vfRelease.keywords = CardKeywords.Exhaust;
            Named(vfRelease, "VF 방출", "VF를 모두 소모합니다(최소 3). VF 1당 피해를 3 줍니다. 소멸.");

            // ── This-turn Strength buffs ──
            CardDef kihap = Card("common_kihap", CardType.Skill, CardRarity.Common, CharacterTag.Common, TargetMode.Self, 1,
                new GainStrengthThisTurnEffect(2));
            Named(kihap, "기합", "이번 턴 동안 힘 2를 얻습니다.");

            CardDef deadlyPrep = Card("shoichi_deadly_prep", CardType.Skill, CardRarity.Uncommon, CharacterTag.Shoichi,
                TargetMode.Self, 1, new GainStrengthThisTurnEffect(3), new DrawCardsEffect(1));
            Named(deadlyPrep, "치명적 준비", "이번 턴 동안 힘 3을 얻습니다. 카드를 1장 뽑습니다.");

            // ── Energy ──
            CardDef focus = Card("common_battle_focus", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 0, new GainEnergyEffect(1));
            focus.keywords = CardKeywords.Exhaust;
            Named(focus, "전투 집중", "에너지를 1 얻습니다. 소멸.");

            CardDef reserve = Card("common_reserve", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 1, new GainNextTurnEnergyEffect(2));
            Named(reserve, "여력 축적", "다음 턴 시작 시 에너지를 2 얻습니다.");

            // ── Draw ──
            CardDef tacticalDraw = Card("common_tactical_draw", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 1, new DrawCardsEffect(3));
            Named(tacticalDraw, "전술 재정비", "카드를 3장 뽑습니다.");

            CardDef quickSearch = Card("common_quick_search", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 0, new DrawCardsEffect(2));
            quickSearch.keywords = CardKeywords.Exhaust;
            Named(quickSearch, "빠른 탐색", "카드를 2장 뽑습니다. 소멸.");

            // ── Phase 35: shared attack / draw+discard commons (no healing) ──
            CardDef bash = Card("common_bash", CardType.Attack, CardRarity.Common, CharacterTag.Common, TargetMode.Enemy, 2,
                new DealDamageEffect(10), new ApplyStatusEffect(StatusIds.Vulnerable, 1, 2, TargetMode.Enemy));
            Named(bash, "강타", "피해를 10 줍니다. 적에게 취약 2턴을 부여합니다.");

            CardDef twinStrike = Card("common_twin_strike", CardType.Attack, CardRarity.Common, CharacterTag.Common,
                TargetMode.Enemy, 1, new DealDamageEffect(4, 2));
            Named(twinStrike, "연속 베기", "피해를 4씩 2번 줍니다.");

            CardDef cleave = Card("common_cleave", CardType.Attack, CardRarity.Common, CharacterTag.Common,
                TargetMode.AllEnemies, 1, new DealDamageEffect(7, 1, TargetMode.AllEnemies));
            Named(cleave, "회전 베기", "모든 적에게 피해를 7 줍니다.");

            CardDef daggerThrow = Card("common_dagger_throw", CardType.Attack, CardRarity.Common, CharacterTag.Common,
                TargetMode.Enemy, 1, new DealDamageEffect(7), new DrawCardsEffect(1), new DiscardFromHandEffect(1));
            Named(daggerThrow, "단검 투척", "피해를 7 줍니다. 카드를 1장 뽑고 1장 버립니다.");

            CardDef acrobatics = Card("common_acrobatics", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 1, new DrawCardsEffect(2), new DiscardFromHandEffect(1));
            Named(acrobatics, "곡예", "카드를 2장 뽑고 손에서 1장 버립니다.");

            CardDef prepared = Card("common_prepared", CardType.Skill, CardRarity.Common, CharacterTag.Common,
                TargetMode.Self, 0, new DrawCardsEffect(1), new DiscardFromHandEffect(1));
            Named(prepared, "사전 준비", "카드를 1장 뽑고 손에서 1장 버립니다.");

            // ── Upgrades (+) ──
            Plus(strike, 1, "피해를 9 줍니다.", new DealDamageEffect(9));
            Plus(defend, 1, "방어도를 8 얻습니다.", new GainBlockEffect(8));
            Plus(estelle, 1, "에스텔이 방패를 듭니다. 방어도를 11 얻습니다.", new GainBlockEffect(11));
            Plus(johan, 1, "방어도를 7 얻습니다. 적에게 약화 3턴을 부여합니다.", new GainBlockEffect(7),
                new ApplyStatusEffect(StatusIds.Weak, 1, 3, TargetMode.Enemy));
            Plus(mai, 1, "방어도를 8 얻습니다. 카드를 2장 뽑습니다.", new GainBlockEffect(8), new DrawCardsEffect(2));
            Plus(liDrink, 0, "취기 2를 얻습니다. 취기 5에 도달하면 만취합니다.", new DrinkEffect(2));
            Plus(liKick, 1, "취권. 피해를 9 줍니다. 호연각 2타를 손에 놓습니다. 취기가 있으면 1 소모해 2회 타격하고 타격당 피해 +3 (2타·3타도 강화).",
                new DealDamageEffect(9), new DrunkenChainEffect(CharacterDef.LiHoyeongak2Id));
            Plus(liBooze, 1, "취권. 모든 적에게 피해를 10 줍니다. 취기가 있으면 1 소모해 2회 타격하고 타격당 피해 +3, 모든 적에게 약화 1턴을 부여합니다.",
                new DealDamageEffect(10, 1, TargetMode.AllEnemies), new DrunkenStatusEffect(StatusIds.Weak, 1, 1, TargetMode.AllEnemies));
            Plus(liUltimate, 3, "취기를 모두 소모해 그 수만큼 8 피해를 줍니다. 3 이상이면 적의 행동을 취소합니다. 소멸.",
                new DrunkenUltimateEffect(8));
            Plus(q2, 0, "토큰. 피해를 6 줍니다. 부당이득 1을 얻습니다. 비약 1장을 손에 놓습니다. 소멸.",
                new DealDamageEffect(6), new GainPassiveStackEffect(1), new DropDaggerEffect(1));
            Plus(pyori, 1, "피해를 7 줍니다. 단검 분사+를 손에 놓습니다.", new DealDamageEffect(7),
                new SpawnShoichiCardEffect(CharacterDef.ShoichiQ2Id + "_plus"));
            Plus(negotiation, 1, "방어도를 5 얻습니다. 비약 1장을 손에 놓습니다.", new GainBlockEffect(5), new DropDaggerEffect(1));
            Plus(shoichiUltimate, 3, "피해를 7 줍니다. 비약 4장을 손에 놓습니다.", new DealDamageEffect(7), new DropDaggerEffect(4));
            Plus(triad, 1, "피해를 4씩 2번 줍니다. VF 3을 충전합니다.", new DealDamageEffect(4, 2), new GainGaugeEffect(3));
            Plus(binding, 0, "VF 6 소모. 적에게 약화 3턴을 부여합니다. 소멸.",
                new BindingLightEffect(BindingLightEffect.DefaultVfCost, 3));
            Plus(vfRelease, 1, "VF를 모두 소모합니다(최소 3). VF 1당 피해를 4 줍니다. 소멸.", new VfBarrageEffect(4, 3));
            Plus(kihap, 0, "이번 턴 동안 힘 2를 얻습니다.", new GainStrengthThisTurnEffect(2));
            Plus(deadlyPrep, 1, "이번 턴 동안 힘 4를 얻습니다. 카드를 2장 뽑습니다.", new GainStrengthThisTurnEffect(4),
                new DrawCardsEffect(2));
            Plus(focus, 0, "에너지를 2 얻습니다. 소멸.", new GainEnergyEffect(2));
            Plus(reserve, 1, "다음 턴 시작 시 에너지를 3 얻습니다.", new GainNextTurnEnergyEffect(3));
            Plus(tacticalDraw, 1, "카드를 4장 뽑습니다.", new DrawCardsEffect(4));
            Plus(quickSearch, 0, "카드를 3장 뽑습니다. 소멸.", new DrawCardsEffect(3));
            Plus(bash, 2, "피해를 13 줍니다. 적에게 취약 3턴을 부여합니다.", new DealDamageEffect(13),
                new ApplyStatusEffect(StatusIds.Vulnerable, 1, 3, TargetMode.Enemy));
            Plus(twinStrike, 1, "피해를 5씩 2번 줍니다.", new DealDamageEffect(5, 2));
            Plus(cleave, 1, "모든 적에게 피해를 10 줍니다.", new DealDamageEffect(10, 1, TargetMode.AllEnemies));
            Plus(daggerThrow, 1, "피해를 10 줍니다. 카드를 1장 뽑고 1장 버립니다.", new DealDamageEffect(10),
                new DrawCardsEffect(1), new DiscardFromHandEffect(1));
            Plus(acrobatics, 1, "카드를 3장 뽑고 손에서 1장 버립니다.", new DrawCardsEffect(3), new DiscardFromHandEffect(1));
            Plus(prepared, 0, "카드를 2장 뽑고 손에서 2장 버립니다.", new DrawCardsEffect(2), new DiscardFromHandEffect(2));

            // ── Evolution materials (ER special materials) ──
            EvolutionMaterialDef lifeTree = Material("life_tree", 80, 1, new Color(0.35f, 0.78f, 0.35f));
            Text(lifeTree.nameKey, "생명의 나무");
            EvolutionMaterialDef meteorite = Material("meteorite", 80, 1, new Color(0.65f, 0.35f, 0.25f));
            Text(meteorite.nameKey, "운석");
            EvolutionMaterialDef mithril = Material("mithril", 90, 1, new Color(0.6f, 0.85f, 0.95f));
            Text(mithril.nameKey, "미스릴");
            EvolutionMaterialDef forceCore = Material("force_core", 100, 1, new Color(0.62f, 0.4f, 0.9f));
            Text(forceCore.nameKey, "포스 코어");
            EvolutionMaterialDef bloodPack = Material("blood_pack", 140, 2,
                new Color(0.85f, 0.12f, 0.15f));
            Text(bloodPack.nameKey, "혈액팩");

            // ── Weapons: Rare start ──
            EquipmentDef liWeapon = Weapon("li_old_staff", CharacterTag.Li, liD, EquipmentGrade.Rare);
            Text("equip.li_old_staff.name", "낡은 봉");
            EquipmentDef shoichiWeapon = Weapon("shoichi_twin_daggers", CharacterTag.Shoichi, shoichiD, EquipmentGrade.Rare);
            Text("equip.shoichi_twin_daggers.name", "쌍단검");
            EquipmentDef evaWeapon = Weapon("eva_training_pistol", CharacterTag.Eva, evaD, EquipmentGrade.Rare);
            Text("equip.eva_training_pistol.name", "훈련용 권총");

            // ── Epic weapon skills (D) ──
            CardDef liIronD = WeaponSkill("li_weapon_d_iron", CharacterTag.Li, CardType.Attack, TargetMode.Enemy,
                new DealDamageEffect(10));
            Named(liIronD, "맹룡과강·철", "피해를 10 줍니다. 재사용 대기 2턴.");
            CardDef liMeteorD = WeaponSkill("li_weapon_d_meteor", CharacterTag.Li, CardType.Attack, TargetMode.AllEnemies,
                new DealDamageEffect(6, 1, TargetMode.AllEnemies));
            Named(liMeteorD, "유성낙하", "모든 적에게 피해를 6 줍니다. 재사용 대기 2턴.");

            CardDef shoichiIronD = WeaponSkill("shoichi_weapon_d_iron", CharacterTag.Shoichi, CardType.Skill,
                TargetMode.Self, new DrawCardsEffect(1), new GainPassiveStackEffect(1), new GainBlockEffect(5));
            Named(shoichiIronD, "강철 망토", "카드를 1장 뽑습니다. 부당이득 1을 얻습니다. 방어도를 5 얻습니다. 재사용 대기 2턴.");
            CardDef shoichiMeteorD = WeaponSkill("shoichi_weapon_d_meteor", CharacterTag.Shoichi, CardType.Skill,
                TargetMode.Self, new DrawCardsEffect(1), new GainPassiveStackEffect(2));
            Named(shoichiMeteorD, "운철 난무", "카드를 1장 뽑습니다. 부당이득 2를 얻습니다. 재사용 대기 2턴.");

            CardDef evaIronD = WeaponSkill("eva_weapon_d_iron", CharacterTag.Eva, CardType.Attack, TargetMode.Enemy,
                new GainGaugeEffect(3), new DealDamageEffect(7));
            Named(evaIronD, "강화 소용돌이", "VF 3을 충전합니다. 피해를 7 줍니다. 재사용 대기 2턴.");
            CardDef evaMeteorD = WeaponSkill("eva_weapon_d_meteor", CharacterTag.Eva, CardType.Attack, TargetMode.AllEnemies,
                new GainGaugeEffect(2), new DealDamageEffect(4, 1, TargetMode.AllEnemies));
            Named(evaMeteorD, "유성우 사격", "VF 2를 충전합니다. 모든 적에게 피해를 4 줍니다. 재사용 대기 2턴.");

            // ── Legend weapon skills (D); Blood weapons reuse them with bigger stats ──
            CardDef liLegendD = WeaponSkill("li_weapon_d_legend", CharacterTag.Li, CardType.Attack, TargetMode.Enemy,
                new DealDamageEffect(7, 2));
            Named(liLegendD, "용권풍", "피해를 7씩 2번 줍니다. 재사용 대기 2턴.");
            CardDef shoichiLegendD = WeaponSkill("shoichi_weapon_d_legend", CharacterTag.Shoichi, CardType.Skill,
                TargetMode.Self, new DrawCardsEffect(2), new GainPassiveStackEffect(2));
            Named(shoichiLegendD, "월광 난무", "카드를 2장 뽑습니다. 부당이득 2를 얻습니다. 재사용 대기 2턴.");
            CardDef evaLegendD = WeaponSkill("eva_weapon_d_legend", CharacterTag.Eva, CardType.Attack, TargetMode.Enemy,
                new GainGaugeEffect(4), new DealDamageEffect(10));
            Named(evaLegendD, "포스 블래스트", "VF 4를 충전합니다. 피해를 10 줍니다. 재사용 대기 2턴.");

            // ── Weapons: Epic (미스릴 = single target, 운석 = AoE), Legend (포스 코어), Blood (혈액팩) ──
            EquipmentDef liIron = Weapon("li_iron_staff", CharacterTag.Li, liIronD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.li_iron_staff.name", "미스릴 봉");
            EquipmentDef liMeteor = Weapon("li_meteor_staff", CharacterTag.Li, liMeteorD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.li_meteor_staff.name", "유성봉");
            EquipmentDef liLegend = Weapon("li_dragon_staff", CharacterTag.Li, liLegendD, EquipmentGrade.Legend, dmg: 2);
            Text("equip.li_dragon_staff.name", "용린봉");
            EquipmentDef liBlood = Weapon("li_blood_staff", CharacterTag.Li, liLegendD, EquipmentGrade.Blood, dmg: 4, energy: 1);
            Text("equip.li_blood_staff.name", "혈룡봉");

            EquipmentDef shoichiIron = Weapon("shoichi_steel_daggers", CharacterTag.Shoichi, shoichiIronD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.shoichi_steel_daggers.name", "미스릴 쌍단검");
            EquipmentDef shoichiMeteor = Weapon("shoichi_meteor_daggers", CharacterTag.Shoichi, shoichiMeteorD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.shoichi_meteor_daggers.name", "운철 단검");
            EquipmentDef shoichiLegend = Weapon("shoichi_moonlight_daggers", CharacterTag.Shoichi, shoichiLegendD,
                EquipmentGrade.Legend, dmg: 2);
            Text("equip.shoichi_moonlight_daggers.name", "월광 단검");
            EquipmentDef shoichiBlood = Weapon("shoichi_blood_daggers", CharacterTag.Shoichi, shoichiLegendD,
                EquipmentGrade.Blood, dmg: 4, energy: 1);
            Text("equip.shoichi_blood_daggers.name", "혈월 단검");

            EquipmentDef evaIron = Weapon("eva_reinforced_pistol", CharacterTag.Eva, evaIronD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.eva_reinforced_pistol.name", "미스릴 권총");
            EquipmentDef evaMeteor = Weapon("eva_meteor_rifle", CharacterTag.Eva, evaMeteorD, EquipmentGrade.Epic, dmg: 1);
            Text("equip.eva_meteor_rifle.name", "운석 소총");
            EquipmentDef evaLegend = Weapon("eva_force_rifle", CharacterTag.Eva, evaLegendD, EquipmentGrade.Legend, dmg: 2);
            Text("equip.eva_force_rifle.name", "포스 라이플");
            EquipmentDef evaBlood = Weapon("eva_blood_rifle", CharacterTag.Eva, evaLegendD, EquipmentGrade.Blood, dmg: 4, energy: 1);
            Text("equip.eva_blood_rifle.name", "블러드 라이플");

            // ── Armor (shared by every hero): Rare start -> Epic -> Legend -> Blood ──
            EquipmentDef bodyRare = Armor("body_windbreaker", EquipSlot.Body, EquipmentGrade.Rare, "윈드브레이커", hp: 5);
            EquipmentDef bodyEpic = Armor("body_mithril_plate", EquipSlot.Body, EquipmentGrade.Epic, "미스릴 흉갑", hp: 10);
            EquipmentDef bodyLegend = Armor("body_force_armor", EquipSlot.Body, EquipmentGrade.Legend, "포스 아머", hp: 16);
            EquipmentDef bodyBlood = Armor("body_blood_armor", EquipSlot.Body, EquipmentGrade.Blood, "혈갑", hp: 22, dmg: 1);

            EquipmentDef headRare = Armor("head_hairband", EquipSlot.Head, EquipmentGrade.Rare, "머리띠", hp: 3);
            EquipmentDef headEpic = Armor("head_meteor_helm", EquipSlot.Head, EquipmentGrade.Epic, "운석 투구", hp: 6);
            EquipmentDef headLegend = Armor("head_world_tree_crown", EquipSlot.Head, EquipmentGrade.Legend, "세계수 관",
                hp: 10, dmg: 1);
            EquipmentDef headBlood = Armor("head_blood_crown", EquipSlot.Head, EquipmentGrade.Blood, "혈관", hp: 14, dmg: 2);

            EquipmentDef armRare = Armor("arm_leather_bracelet", EquipSlot.Arm, EquipmentGrade.Rare, "가죽 팔찌", hp: 2);
            EquipmentDef armEpic = Armor("arm_force_gauntlet", EquipSlot.Arm, EquipmentGrade.Epic, "포스 건틀릿", hp: 2, dmg: 2);
            EquipmentDef armLegend = Armor("arm_meteor_bracer", EquipSlot.Arm, EquipmentGrade.Legend, "운석 팔찌",
                hp: 4, dmg: 3);
            EquipmentDef armBlood = Armor("arm_bloodstone_bracer", EquipSlot.Arm, EquipmentGrade.Blood, "혈석 팔찌",
                hp: 6, dmg: 4);

            EquipmentDef legRare = Armor("leg_running_shoes", EquipSlot.Leg, EquipmentGrade.Rare, "러닝화", hp: 2);
            EquipmentDef legEpic = Armor("leg_life_boots", EquipSlot.Leg, EquipmentGrade.Epic, "생명의 장화", hp: 6);
            EquipmentDef legLegend = Armor("leg_mithril_boots", EquipSlot.Leg, EquipmentGrade.Legend, "미스릴 부츠",
                hp: 8, energy: 1);
            EquipmentDef legBlood = Armor("leg_blood_boots", EquipSlot.Leg, EquipmentGrade.Blood, "혈주 부츠",
                hp: 12, dmg: 1, energy: 1);
            var startingArmor = new List<EquipmentDef> { bodyRare, headRare, armRare, legRare };

            // ── Characters ──
            CharacterDef li = Character("li_dailin", CharacterTag.Li, 80, new Color(0.86f, 0.32f, 0.24f),
                StarterDeck(strike, defend, liDrink, liKick, liUltimate, liBooze), liWeapon,
                new List<CardDef> { liDrink, liKick, liUltimate }, liToken, startingArmor);
            Text("char.li_dailin.name", "리다이린");
            Text("char.li_dailin.role", "취권 격투가");
            Text("char.li_dailin.summary", "취기를 쌓아 연타를 퍼붓습니다. 과음하면 카드가 봉인됩니다.");

            CharacterDef shoichi = Character("shoichi", CharacterTag.Shoichi, 70, new Color(0.38f, 0.42f, 0.78f),
                StarterDeck(strike, defend, pyori, negotiation, shoichiUltimate), shoichiWeapon,
                new List<CardDef> { pyori, negotiation, shoichiUltimate }, biyak, startingArmor);
            Text("char.shoichi.name", "쇼이치");
            Text("char.shoichi.role", "단검 암살자");
            Text("char.shoichi.summary", "비약을 빠르게 사용해 부당이득을 쌓고, 5스택마다 무료 비약을 얻습니다.");

            CharacterDef eva = Character("eva", CharacterTag.Eva, 75, new Color(0.30f, 0.74f, 0.86f),
                StarterDeck(strike, defend, triad, binding, vfRelease), evaWeapon,
                new List<CardDef> { triad, binding, vfRelease }, null, startingArmor);
            Text("char.eva.name", "이바");
            Text("char.eva.role", "VF 조종사");
            Text("char.eva.summary", "VF 게이지를 충전해 강력한 기술을 사용합니다.");

            // ── Consumables ──
            ConsumableDef potato = Consumable("food_baked_potato", ConsumableKind.Food, UseWindow.OutOfCombat, 15);
            // The only food: id kept from Phase 2 so saves and references stay valid.
            Text(potato.nameKey, "만년 수프");
            Text(potato.descriptionKey, "오래 끓인 만년 수프. 전투 밖에서 체력을 15 회복합니다. 음식은 최대 2개까지 소지합니다.");

            ConsumableDef berserker = Consumable("potion_berserker", ConsumableKind.Potion, UseWindow.InCombatPlayerTurn,
                0, new ApplyStatusEffect(StatusIds.Strength, 3, 1, TargetMode.Self));
            Text(berserker.nameKey, "광전사의 물약");
            Text(berserker.descriptionKey, "이번 턴 동안 힘 3을 얻습니다.");

            ConsumableDef steel = Consumable("potion_steel", ConsumableKind.Potion, UseWindow.InCombatPlayerTurn, 0,
                new GainBlockEffect(10), new ApplyStatusEffect(StatusIds.Dexterity, 2, 1, TargetMode.Self));
            Text(steel.nameKey, "강철의 물약");
            Text(steel.descriptionKey, "방어도를 10 얻습니다. 이번 턴 동안 민첩 2를 얻습니다.");

            // ── Enemies (grouped into fights by Core EncounterCatalog) ──
            EnemyDef chicken = Enemy("chicken", 14, false,
                IntentEntry.Attack(4), IntentEntry.Defend(3), IntentEntry.Attack(2, 2));
            Text(chicken.nameKey, "닭");
            EnemyDef eliteChicken = Enemy("elite_chicken", 22, false,
                IntentEntry.Attack(6), IntentEntry.Defend(5), IntentEntry.Attack(3, 2));
            Text(eliteChicken.nameKey, "변이 닭");
            // 들개 / 변이 들개 (무리 + 출혈): bites inflict Bleed and hit harder for every living pack member.
            EnemyDef dog = Enemy("wild_dog", 20, false,
                IntentEntry.PackAttack(3, 2, 1, StatusIds.Bleed, 2), IntentEntry.PackAttack(6, 1, 1),
                IntentEntry.Debuff(StatusIds.Weak, 1, 2));
            Text(dog.nameKey, "들개");
            EnemyDef mutantDog = Enemy("mutant_dog", 26, false,
                IntentEntry.PackAttack(4, 2, 1, StatusIds.Bleed, 3), IntentEntry.PackAttack(8, 1, 1, StatusIds.Bleed, 1),
                IntentEntry.Debuff(StatusIds.Weak, 1, 2));
            Text(mutantDog.nameKey, "변이 들개");
            // 박쥐: between 닭 and 들개, a light bonus fight (only ever 1-2 per pack).
            EnemyDef bat = Enemy("bat", 18, false,
                IntentEntry.Attack(4), IntentEntry.Defend(3), IntentEntry.Attack(5));
            Text(bat.nameKey, "박쥐");
            // 멧돼지: telegraphed (guards first) so one is easier than 들개, but it hits hard - x2 rivals 들개 x3.
            EnemyDef boar = Enemy("boar", 22, false,
                IntentEntry.Defend(4), IntentEntry.Attack(8), IntentEntry.AttackDefend(6, 4));
            Text(boar.nameKey, "멧돼지");
            // 늑대 (무리): pack attack scales with living allies; the rally gives every living enemy Strength.
            EnemyDef wolf = Enemy("wolf", 38, false,
                IntentEntry.PackAttack(8, 1, 2), IntentEntry.AttackDefend(6, 6), IntentEntry.PackBuff(StatusIds.Strength, 2));
            Text(wolf.nameKey, "늑대");
            // 곰 / 변이 곰: 1-turn Charge (강타 준비 중) -> Heavy Slam + Stun 1. Stun / cancel or chargeBreakDamage HP damage
            // taken while charging interrupts it (never Weak); 변이 곰 stays CancelImmune for its other intents.
            EnemyDef bear = Enemy("bear", 48, false,
                IntentEntry.Attack(11), IntentEntry.Charge(6), IntentEntry.HeavyStunAttack(20), IntentEntry.Defend(8),
                IntentEntry.Attack(5, 2));
            bear.chargeBreakDamage = 15;
            Text(bear.nameKey, "곰");
            EnemyDef mutantBear = Enemy("mutant_bear", 90, true,
                IntentEntry.Attack(14), IntentEntry.Charge(10), IntentEntry.HeavyStunAttack(26), IntentEntry.Defend(12),
                IntentEntry.Attack(6, 3), IntentEntry.Buff(StatusIds.Strength, 3));
            mutantBear.chargeBreakDamage = 22;
            Text(mutantBear.nameKey, "변이 곰");

            // ── ER bosses (Phase 15): ch1 변이 곰, ch2 알파 + 오메가, ch3 위클라인 ──
            EnemyDef alpha = Enemy("alpha", 75, false,
                IntentEntry.Attack(10), IntentEntry.PackAttack(5, 2, 1, StatusIds.Bleed, 3),
                IntentEntry.PackBuff(StatusIds.Strength, 2));
            Text(alpha.nameKey, "알파");
            EnemyDef omega = Enemy("omega", 85, false,
                IntentEntry.AttackDefend(8, 8), IntentEntry.Charge(8), IntentEntry.HeavyStunAttack(22),
                IntentEntry.Attack(12));
            omega.chargeBreakDamage = 20;
            Text(omega.nameKey, "오메가");
            EnemyDef wickeline = Enemy("wickeline", 160, true,
                IntentEntry.PackAttack(10, 1, 0, StatusIds.Bleed, 3), IntentEntry.Attack(5, 4),
                IntentEntry.Charge(12), IntentEntry.HeavyStunAttack(30));
            wickeline.chargeBreakDamage = 28;
            Text(wickeline.nameKey, "위클라인");

            // ── Statuses / intents (Phase 14) ──
            Text("status.bleed.name", "출혈");
            Text("status.bleed.desc", "턴 시작 시 출혈 수치만큼 체력을 잃고(방어도 무시), 출혈이 1 감소합니다.");
            Text("status.stun.name", "기절");
            Text("status.stun.desc", "다음 턴에 에너지가 0이 되고 카드를 사용할 수 없습니다. 턴 종료 시 해제됩니다.");
            Text("intent.charge", "강타 준비 중");
            Text("intent.heavy_slam", "강타");
            Text("intent.pack_buff", "무리 강화");

            // ── Chapter regions (Eternal Return): 1 숲, 2 학교, 3 연구소 ──
            var regions = new List<RegionEntry>();
            Color[] regionColors = { new Color(0.22f, 0.42f, 0.24f), new Color(0.55f, 0.47f, 0.36f), new Color(0.3f, 0.38f, 0.5f) };
            foreach (EternalSpire.Map.ChapterRegion region in EternalSpire.Map.ChapterRegions.All)
            {
                Text(region.NameKey, region.DefaultName);
                string backdropPath = $"{ArtRoot}/Regions/{region.Id}.png";
                regions.Add(new RegionEntry
                {
                    chapter = region.Chapter,
                    id = region.Id,
                    nameKey = region.NameKey,
                    // Optional art: silently null until Art/Regions/<id>.png exists.
                    backdrop = AssetDatabase.LoadAssetAtPath<Sprite>(backdropPath),
                    themeColor = regionColors[region.Chapter - 1]
                });
            }

            // ── Art (Assets/EternalSpire/Art) ──
            EnsureArtSpriteImport();
            Sprite lumi = LoadSprite(ArtRoot + "/Shop/Lumi.jpg");
            Sprite kiosk = LoadSprite(ArtRoot + "/Shop/Kiosk.png");
            Sprite campfire = LoadSprite(ArtRoot + "/Rooms/Campfire.png");
            // Mutant variants reuse the base animal sprite with a purple-crimson tint.
            var mutantTint = new Color(0.85f, 0.55f, 1f);
            void EnemyArt(EnemyDef enemy, string file, Color tint)
            {
                enemy.sprite = LoadSprite(ArtRoot + "/Enemies/" + file);
                enemy.tint = tint;
                EditorUtility.SetDirty(enemy);
            }
            EnemyArt(chicken, "Chicken.png", Color.white);
            EnemyArt(eliteChicken, "Chicken.png", mutantTint);
            EnemyArt(bat, "Bat.png", Color.white);
            EnemyArt(boar, "Boar.png", Color.white);
            EnemyArt(dog, "WildDog.png", Color.white);
            EnemyArt(mutantDog, "WildDog.png", mutantTint);
            EnemyArt(wolf, "Wolf.png", Color.white);
            EnemyArt(bear, "Bear.png", Color.white);
            EnemyArt(mutantBear, "Bear.png", mutantTint);
            // Bosses: dedicated art (Art/Enemies/<Name>.png) when present, else a tinted placeholder sprite.
            void BossArt(EnemyDef enemy, string file, string fallback, Color tint)
            {
                string path = ArtRoot + "/Enemies/" + file;
                if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null)
                    EnemyArt(enemy, file, Color.white);
                else
                    EnemyArt(enemy, fallback, tint);
            }
            BossArt(alpha, "Alpha.png", "Wolf.png", new Color(1f, 0.55f, 0.5f));
            BossArt(omega, "Omega.png", "Bear.png", new Color(0.55f, 0.7f, 1f));
            BossArt(wickeline, "Wickeline.png", "Bear.png", new Color(0.75f, 1f, 0.6f));
            const string liArt = ArtRoot + "/Characters/LiDailin/", shoichiArt = ArtRoot + "/Characters/Shoichi/",
                evaArt = ArtRoot + "/Characters/Eva/", weaponArt = ArtRoot + "/WeaponSkills/",
                materialArt = ArtRoot + "/Materials/";
            void HeroArt(CharacterDef hero, string full, string sd)
            {
                hero.portrait = LoadSprite(full);
                hero.sdSprite = LoadSprite(sd);
                hero.icon = hero.sdSprite;
                EditorUtility.SetDirty(hero);
            }
            HeroArt(li, liArt + "사관 리다 일러.png", liArt + "010_Li Dailin.png");
            HeroArt(shoichi, shoichiArt + "Shochi_Full_04.png", shoichiArt + "017_Shoichi.png");
            HeroArt(eva, evaArt + "Eva_Full_05.png", evaArt + "036_Eva.png");

            // Sets art on each card and its "+" upgrade.
            void CardArt(string path, params CardDef[] cards)
            {
                Sprite sprite = LoadSprite(path);
                foreach (CardDef card in cards)
                    for (CardDef c = card; c != null; c = c.upgraded == c ? null : c.upgraded)
                    {
                        c.art = sprite;
                        EditorUtility.SetDirty(c);
                    }
            }
            CardArt(weaponArt + "19. Nunchaku_Breath of the Dragon.png", liD, liIronD, liMeteorD, liLegendD);
            CardArt(weaponArt + "01. Dagger_Cloak and Dagger.png", shoichiD, shoichiIronD, shoichiMeteorD, shoichiLegendD);
            CardArt(weaponArt + "16. Throw_Smokescreen.png", evaD, evaIronD, evaMeteorD, evaLegendD);

            CardArt(liArt + "Li Dailin_W.png", liDrink);
            CardArt(liArt + "Li Dailin_Q.png", liKick, liKick2, liKick3);
            CardArt(liArt + "Li Dailin_R.png", liUltimate);
            CardArt(liArt + "Li Dailin_P.png", liToken);
            CardArt(liArt + "Li Dailin_E.png", liBooze);
            // 기합 lost the E art to 술 뿌리기; clear what earlier builds assigned.
            foreach (CardDef c in new[] { kihap, kihap.upgraded })
            {
                c.art = null;
                EditorUtility.SetDirty(c);
            }

            CardArt(shoichiArt + "Shoichi_Q.png", pyori);
            CardArt(shoichiArt + "Shoichi_Q2.png", q2);
            CardArt(shoichiArt + "Shoichi_E.png", negotiation);
            CardArt(shoichiArt + "Shoichi_W.png", biyak);
            CardArt(shoichiArt + "Shoichi_R.png", shoichiUltimate);
            CardArt(shoichiArt + "Shoichi_P.png", deadlyPrep);

            CardArt(evaArt + "Eva_Q.png", triad);
            CardArt(evaArt + "Eva_W.png", binding);
            CardArt(evaArt + "Eva_R.png", vfRelease);

            void MaterialArt(EvolutionMaterialDef material, string file)
            {
                material.icon = LoadSprite(materialArt + file);
                EditorUtility.SetDirty(material);
            }
            MaterialArt(lifeTree, "057. Tree of Life.png");
            MaterialArt(meteorite, "058. Meteorite.png");
            MaterialArt(mithril, "059. Mithril.png");
            MaterialArt(forceCore, "061. Force Core.png");
            MaterialArt(bloodPack, "060. VF Blood Sample.png");

            potato.icon = LoadSprite(ArtRoot + "/Consumables/035. Perpetual Stew.png");
            EditorUtility.SetDirty(potato);

            // ── Text / evolution / database ──
            StringTable table = Load<StringTable>(ContentRoot + "/Text/StringTable.asset");
            table.entries = texts;
            table.Invalidate();
            EditorUtility.SetDirty(table);

            EvolutionTable evolution = Load<EvolutionTable>(ContentRoot + "/EvolutionTable.asset");
            evolution.rules = new List<EvolutionRule>();
            void Evolve(EquipmentDef from, EvolutionMaterialDef material, params EquipmentDef[] results) =>
                evolution.rules.Add(new EvolutionRule { from = from, material = material, results = results });
            // Weapons: Rare + 미스릴 -> Epic single-target, Rare + 운석 -> Epic AoE; Epic + 포스 코어 -> Legend;
            // Legend + 혈액팩 -> Blood (chapter 3).
            var weaponLines = new[]
            {
                new[] { liWeapon, liIron, liMeteor, liLegend, liBlood },
                new[] { shoichiWeapon, shoichiIron, shoichiMeteor, shoichiLegend, shoichiBlood },
                new[] { evaWeapon, evaIron, evaMeteor, evaLegend, evaBlood }
            };
            foreach (EquipmentDef[] line in weaponLines)
            {
                Evolve(line[0], mithril, line[1]);
                Evolve(line[0], meteorite, line[2]);
                Evolve(line[1], forceCore, line[3]);
                Evolve(line[2], forceCore, line[3]);
                Evolve(line[3], bloodPack, line[4]);
            }
            // Armor: one material per step; each slot uses a different pair of shop materials.
            void Ladder(EquipmentDef rare, EvolutionMaterialDef toEpic, EquipmentDef epic, EvolutionMaterialDef toLegend,
                EquipmentDef legend, EquipmentDef blood)
            {
                Evolve(rare, toEpic, epic);
                Evolve(epic, toLegend, legend);
                Evolve(legend, bloodPack, blood);
            }
            Ladder(bodyRare, mithril, bodyEpic, forceCore, bodyLegend, bodyBlood);
            Ladder(headRare, meteorite, headEpic, lifeTree, headLegend, headBlood);
            Ladder(armRare, forceCore, armEpic, meteorite, armLegend, armBlood);
            Ladder(legRare, lifeTree, legEpic, mithril, legLegend, legBlood);
            EditorUtility.SetDirty(evolution);

            GameDatabase db = Load<GameDatabase>(DatabasePath);
            db.roster = new List<CharacterDef> { li, shoichi, eva };
            db.cards = new List<CardDef>
            {
                strike, defend, estelle, johan, mai,
                liD, shoichiD, evaD,
                liDrink, liKick, liKick2, liKick3, liUltimate, liToken, liBooze,
                biyak, pyori, q2, negotiation, shoichiUltimate,
                triad, binding, vfRelease,
                kihap, deadlyPrep, focus, reserve,
                tacticalDraw, quickSearch,
                bash, twinStrike, cleave, daggerThrow, acrobatics, prepared,
                liIronD, liMeteorD, shoichiIronD, shoichiMeteorD, evaIronD, evaMeteorD,
                liLegendD, shoichiLegendD, evaLegendD
            };
            db.cards.AddRange(upgrades);
            db.enemies = new List<EnemyDef>
            {
                chicken, eliteChicken, dog, mutantDog, bat, boar, wolf, bear, mutantBear, alpha, omega, wickeline
            };
            db.equipment = new List<EquipmentDef>
            {
                liWeapon, shoichiWeapon, evaWeapon,
                liIron, liMeteor, shoichiIron, shoichiMeteor, evaIron, evaMeteor,
                liLegend, shoichiLegend, evaLegend, liBlood, shoichiBlood, evaBlood,
                bodyRare, bodyEpic, bodyLegend, bodyBlood,
                headRare, headEpic, headLegend, headBlood,
                armRare, armEpic, armLegend, armBlood,
                legRare, legEpic, legLegend, legBlood
            };
            db.startingArmor = new List<EquipmentDef>(startingArmor);
            db.consumables = new List<ConsumableDef> { potato, berserker, steel };
            db.materials = new List<EvolutionMaterialDef> { lifeTree, meteorite, mithril, forceCore, bloodPack };
            db.evolutionTable = evolution;
            db.text = table;
            db.shopkeeperLumi = lumi;
            db.kioskSprite = kiosk;
            db.campfireIllustration = campfire;
            db.regions = regions;

            EditorUtility.SetDirty(li);
            EditorUtility.SetDirty(db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SampleContentBuilder] Built {DatabasePath}: {db.roster.Count} heroes, {db.cards.Count} cards, " +
                      $"{db.equipment.Count} equipment, {db.enemies.Count} enemies, {db.consumables.Count} consumables, " +
                      $"{db.materials.Count} materials, {evolution.rules.Count} evolution rules, " +
                      $"{texts.Count} strings.");
        }

        private static List<CardDef> StarterDeck(CardDef strike, CardDef defend, params CardDef[] extras)
        {
            var deck = new List<CardDef>();
            for (int i = 0; i < 4; i++) deck.Add(strike);
            for (int i = 0; i < 4; i++) deck.Add(defend);
            deck.AddRange(extras);
            return deck;
        }

        private static CardDef Card(string id, CardType type, CardRarity rarity, CharacterTag owner, TargetMode target,
            int cost, params IEffect[] effects)
        {
            CardDef card = Load<CardDef>($"{ContentRoot}/Cards/{id}.asset");
            card.id = id;
            card.nameKey = $"card.{id}.name";
            card.descriptionKey = $"card.{id}.desc";
            card.type = type;
            card.rarity = rarity;
            card.owner = owner;
            card.target = target;
            card.cost = cost;
            card.cooldownTurns = 0;
            card.timedSeconds = 0;
            card.keywords = CardKeywords.None;
            card.upgraded = null;
            card.allyId = "";
            card.weaponSkillSlot = false;
            card.effects = new List<IEffect>(effects);
            EditorUtility.SetDirty(card);
            return card;
        }

        private static CardDef Ally(string id, string allyId, TargetMode target, params IEffect[] effects)
        {
            CardDef card = Card(id, CardType.Skill, CardRarity.Common, CharacterTag.Ally, target, 1, effects);
            card.allyId = allyId;
            return card;
        }

        private static CardDef WeaponSkill(string id, CharacterTag hero, CardType type, TargetMode target,
            params IEffect[] effects)
        {
            CardDef card = Card(id, type, CardRarity.Special, hero, target, 1, effects);
            card.cooldownTurns = 2;
            card.weaponSkillSlot = true;
            return card;
        }

        private static ConsumableDef Consumable(string id, ConsumableKind kind, UseWindow window, int heal,
            params IEffect[] effects)
        {
            ConsumableDef def = Load<ConsumableDef>($"{ContentRoot}/Consumables/{id}.asset");
            def.id = id;
            def.nameKey = $"item.{id}.name";
            def.descriptionKey = $"item.{id}.desc";
            def.kind = kind;
            def.window = window;
            def.heal = heal;
            def.effects = new List<IEffect>(effects);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static EnemyDef Enemy(string id, int maxHp, bool cancelImmune, params IntentEntry[] pattern)
        {
            EnemyDef enemy = Load<EnemyDef>($"{ContentRoot}/Enemies/{id}.asset");
            enemy.id = id;
            enemy.nameKey = $"enemy.{id}.name";
            enemy.maxHp = maxHp;
            enemy.cancelImmune = cancelImmune;
            enemy.chargeBreakDamage = 0;
            enemy.intentPattern = new List<IntentEntry>(pattern);
            EditorUtility.SetDirty(enemy);
            return enemy;
        }

        private static CardDef Upgraded(CardDef baseCard, int cost, params IEffect[] effects)
        {
            CardDef plus = Card(baseCard.id + "_plus", baseCard.type, baseCard.rarity, baseCard.owner, baseCard.target,
                cost, effects);
            plus.cooldownTurns = baseCard.cooldownTurns;
            plus.timedSeconds = baseCard.timedSeconds;
            plus.keywords = baseCard.keywords;
            plus.allyId = baseCard.allyId;
            plus.weaponSkillSlot = baseCard.weaponSkillSlot;
            baseCard.upgraded = plus;
            EditorUtility.SetDirty(baseCard);
            return plus;
        }

        private static EvolutionMaterialDef Material(string id, int price, int minChapter, Color color)
        {
            EvolutionMaterialDef def = Load<EvolutionMaterialDef>($"{ContentRoot}/Materials/{id}.asset");
            def.id = id;
            def.nameKey = $"mat.{id}.name";
            def.shopPrice = price;
            def.minChapter = minChapter;
            def.color = color;
            EditorUtility.SetDirty(def);
            return def;
        }

        private static EquipmentDef Weapon(string id, CharacterTag hero, CardDef skill, EquipmentGrade grade,
            int hp = 0, int dmg = 0, int energy = 0) =>
            Equipment(id, EquipSlot.Weapon, grade, skill, hero, hp, dmg, energy);

        private static EquipmentDef Equipment(string id, EquipSlot slot, EquipmentGrade grade, CardDef skill,
            CharacterTag? hero, int hp, int dmg, int energy)
        {
            EquipmentDef item = Load<EquipmentDef>($"{ContentRoot}/Equipment/{id}.asset");
            item.id = id;
            item.nameKey = $"equip.{id}.name";
            item.slot = slot;
            item.grade = grade;
            item.weaponSkillCard = skill;
            item.allowedFor = hero.HasValue ? new List<CharacterTag> { hero.Value } : new List<CharacterTag>();
            item.maxHpBonus = hp;
            item.damageBonus = dmg;
            item.energyBonus = energy;
            EditorUtility.SetDirty(item);
            return item;
        }

        private static CharacterDef Character(string id, CharacterTag hero, int maxHp, Color accent,
            List<CardDef> starter, EquipmentDef weapon, List<CardDef> signatures, CardDef mechanicCard,
            List<EquipmentDef> armor)
        {
            CharacterDef def = Load<CharacterDef>($"{ContentRoot}/Characters/{id}.asset");
            def.id = id;
            def.hero = hero;
            def.nameKey = $"char.{id}.name";
            def.roleKey = $"char.{id}.role";
            def.summaryKey = $"char.{id}.summary";
            def.maxHp = maxHp;
            def.startingCredits = 100;
            def.starterDeck = new List<CardDef>(starter);
            def.startingWeapon = weapon;
            def.startingArmor = new List<EquipmentDef>(armor);
            def.signaturePreviewCards = new List<CardDef>(signatures);
            def.accentColor = accent;
            def.mechanicCard = mechanicCard;
            EditorUtility.SetDirty(def);
            return def;
        }

        /// <summary>Forces every PNG / JPG under Art/ to import as a Sprite, even if it was imported before the postprocessor existed.</summary>
        private static void EnsureArtSpriteImport()
        {
            if (!AssetDatabase.IsValidFolder(ArtRoot))
                return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!ArtSpritePostprocessor.IsArtPath(path))
                    continue;
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && ArtSpritePostprocessor.Configure(importer))
                    importer.SaveAndReimport();
            }
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogWarning($"[SampleContentBuilder] Missing sprite: {path}");
            return sprite;
        }

        private static T Load<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
