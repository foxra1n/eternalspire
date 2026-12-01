using System.Collections.Generic;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Data
{
    [CreateAssetMenu(menuName = "EternalSpire/Character")]
    public sealed class CharacterDef : ScriptableObject
    {
        public string id;
        public CharacterTag hero = CharacterTag.Common;
        public string nameKey;
        public string roleKey;
        public string summaryKey;
        [Tooltip("Large background illustration (character select / combat).")]
        public Sprite portrait;
        [Tooltip("SD sprite shown on the combat / shop stage.")]
        public Sprite sdSprite;
        [Tooltip("Small icon for the bottom hero selector button.")]
        public Sprite icon;
        [Tooltip("Distinct styling color used until final art is in.")]
        public Color accentColor = Color.white;
        public int maxHp = 80;
        public int startingCredits = 100;
        public List<CardDef> starterDeck = new List<CardDef>();
        public EquipmentDef startingWeapon;
        [Tooltip("Starting Body/Head/Arm/Leg gear. Empty = GameDatabase.startingArmor.")]
        public List<EquipmentDef> startingArmor = new List<EquipmentDef>();
        [Tooltip("Shown on character select; not added to the deck.")]
        public List<CardDef> signaturePreviewCards = new List<CardDef>();
        [Tooltip("Mechanic card: Li = overdrink token (취권 연타), Shoichi = 비약. Falls back to a database lookup.")]
        public CardDef mechanicCard;

        public const string LiDrinkCardId = "li_drink";
        public const string LiOverdrunkTokenId = "li_drunken_flurry";
        public const string LiHoyeongakId = "li_hoyeongak";
        public const string LiHoyeongak2Id = "li_hoyeongak_2";
        public const string LiHoyeongak3Id = "li_hoyeongak_3";
        /// <summary>Li E 술 뿌리기 (replaced 기합 as her E).</summary>
        public const string LiBoozeSplashId = "li_booze_splash";
        /// <summary>Shoichi W 비약: the 3s timed AoE token (replaced the old 단검 회수 token).</summary>
        public const string ShoichiDaggerCardId = "shoichi_biyak";
        public const string ShoichiBiyakId = ShoichiDaggerCardId;
        public const string ShoichiPyoriId = "shoichi_pyori";
        /// <summary>Shoichi Q2 단검 분사, spawned by 표리.</summary>
        public const string ShoichiQ2Id = "shoichi_q2";
        public const string ShoichiNegotiationId = "shoichi_negotiation";

        /// <summary>
        /// Fresh per-combat mechanic for this hero: BacMechanic (Li), DaggerMechanic wired to 비약 (Shoichi),
        /// VfMechanic (Eva). Returns NoMechanic when the hero has none or Shoichi's dagger card is missing.
        /// </summary>
        public CharacterMechanic CreateMechanic(GameDatabase db = null)
        {
            switch (hero)
            {
                case CharacterTag.Li:
                {
                    CardDef token = ResolveCard(db, LiOverdrunkTokenId);
                    return new BacMechanic(token != null ? () => token : (System.Func<ICardData>)null, 5, LiDrinkCardId,
                        db != null ? cardId => db.FindCard(cardId) : (System.Func<string, ICardData>)null);
                }
                case CharacterTag.Shoichi:
                {
                    CardDef dagger = ResolveCard(db, ShoichiDaggerCardId);
                    if (dagger == null)
                        return NoMechanic.Instance;
                    double seconds = dagger.timedSeconds > 0 ? dagger.timedSeconds : DaggerMechanic.DefaultTimedSeconds;
                    return new DaggerMechanic(() => dagger, seconds, null,
                        db != null ? cardId => db.FindCard(cardId) : (System.Func<string, ICardData>)null);
                }
                case CharacterTag.Eva:
                    return new VfMechanic();
                default:
                    return NoMechanic.Instance;
            }
        }

        private CardDef ResolveCard(GameDatabase db, string fallbackId)
        {
            if (mechanicCard != null)
                return mechanicCard;
            return db != null ? db.FindCard(fallbackId) : null;
        }

        /// <summary>Fresh run for this hero: HP, credits, starter deck and all 5 starting slots equipped.</summary>
        public RunState CreateRun(int seed, GameDatabase db = null)
        {
            var run = new RunState(seed, hero, maxHp) { CharacterId = id };
            run.Wallet.Add(startingCredits);
            foreach (CardDef card in starterDeck)
                if (card != null)
                    run.AddCard(card);
            if (startingWeapon != null)
                run.Loadout.TryEquip(startingWeapon, run.Phase, hero, out _);
            List<EquipmentDef> armor = startingArmor != null && startingArmor.Count > 0 ? startingArmor : db?.startingArmor;
            if (armor != null)
                foreach (EquipmentDef piece in armor)
                    if (piece != null && piece.slot != EquipSlot.Weapon)
                        run.Loadout.TryEquip(piece, run.Phase, hero, out _);
            run.SetHp(run.MaxHp);
            return run;
        }
    }
}
