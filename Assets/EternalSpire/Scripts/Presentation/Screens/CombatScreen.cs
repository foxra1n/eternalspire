using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Cards;
using EternalSpire.Combat;
using EternalSpire.Data;
using EternalSpire.Effects;
using EternalSpire.Map;
using EternalSpire.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static EternalSpire.Presentation.LobbyScreen;
using static EternalSpire.Presentation.UiKit;
using Object = UnityEngine.Object;

namespace EternalSpire.Presentation
{
    public sealed class CombatScreen
    {
        internal const string PotionId = "potion_berserker";
        internal const string FoodId = "food_baked_potato";
        private const int ShopCardPrice = 50;
        private const int ShopCardSalePrice = 20;
        private const int MinimumDeckSize = 5;
        private static readonly string[] KioskMaterialIds = { "life_tree", "meteorite", "mithril", "force_core", "blood_pack" };
        private static readonly Color PipColor = new Color32(56, 66, 82, 255);
        private static readonly Color Well = new Color32(20, 28, 42, 255);
        private static readonly Color PotionColor = new Color32(93, 57, 115, 255);
        private static readonly Color FoodColor = new Color32(96, 66, 40, 255);

        private readonly GameDatabase database;
        private readonly RunState run;
        private readonly CharacterDef selectedHero;
        private readonly Action onBack;
        private readonly RunAutosave autosave;
        private readonly CombatFeedback feedback;
        private readonly RectTransform playerVisual;
        private readonly RectTransform root;
        private readonly MapOverlay map;
        private readonly VictoryRewardOverlay rewards;
        private readonly GearOverlay gear;
        private readonly CardViewer cardViewer;
        private Selectable viewerReturnFocus;
        private readonly RoundModal shop;
        private readonly MysteryEventScreen mystery;
        private readonly RectTransform enemyFormation;
        private readonly List<EnemyView> enemies = new List<EnemyView>();
        private const int TargetingNodes = 18;
        private static Sprite targetingNodeSprite;
        private static Sprite targetingHeadSprite;
        private readonly RectTransform targetingLine;
        private readonly RectTransform[] targetingSegments;
        private readonly Image[] targetingImages;
        private readonly RectTransform kioskStage;
        private readonly Button shopOpen;
        private readonly RectTransform restStage;
        private readonly Button restHeal;
        private readonly Button restUpgrade;
        private readonly Button restGear;
        private readonly Text restFeedback;
        private readonly List<CardDef> shopCards = new List<CardDef>(4);
        private readonly GameObject[] playerCombatDetails;
        private readonly CanvasGroup topBar;
        private readonly Text topHp;
        private readonly Text credits, deckCount;
        private Text foodStack;
        private readonly Text stop;
        private readonly List<(Button Button, Text Label, Image Icon, ConsumableKind Kind, int Index)> slots =
            new List<(Button, Text, Image, ConsumableKind, int)>();
        private readonly Button mapButton;
        private readonly Button gearButton;
        private readonly Button drawButton, discardButton, exhaustButton, deckButton;
        private readonly CanvasGroup battlefield;
        private readonly RectTransform stage, intentTips;
        private readonly RectTransform hand;
        private readonly RectTransform supplies;
        private readonly Text notice;
        private readonly RegionArena arena;
        private readonly Image stunNotice;
        private readonly Text discardNotice;
        private readonly Outline endTurnHighlight;
        private readonly Button roomAction;
        private readonly Text roomActionLabel;
        private readonly Text turn;
        private readonly Text energy;
        private readonly Text draw;
        private readonly Text discard, exhaust;
        private readonly RectTransform flightLayer;
        private readonly RectTransform roomFade;
        private readonly TurnPlayback turnPlayback;
        private readonly Button endTurn;
        private readonly UiKit.HealthBar playerHp;
        private readonly ActorStatusRow statuses;
        private readonly Text mechanicLabel;
        private readonly Image[] gaugePips;
        private readonly Image vfFill;
        private readonly List<(CardInstance Card, Button Button, RectTransform Fill, Text Label, DealDamageEffect Hit)> timers =
            new List<(CardInstance, Button, RectTransform, Text, DealDamageEffect)>();

        private CombatContext ctx;
        private CardInstance targetingCard;
        private EnemyCombatant hoveredEnemy;
        private RectTransform draggedCard;
        private int dragPointerId;
        private int dragSiblingIndex;
        private Vector2 dragHome;
        private Vector2 dragStart;
        private RectTransform handCards;
        private RectTransform cardTooltip;
        private CombatCardDrag tooltipOwner;
        private readonly Vector3[] tooltipCorners = new Vector3[4];
        private bool returnToShopFromGear;
        private bool kioskActionUsed;
        private bool paused;
        private Action dismissShop;
        private string restActionResult;
        private string roomMessage = "";
        private string eventId;
        private string eventMessage;
        private ConsumableDef eventDrop;
        private bool eventCombat;
        private CardInstance feedbackCard;
        private CombatFeedback.Tier impactTier;
        private readonly Dictionary<RectTransform, int> impactCounts = new Dictionary<RectTransform, int>();
        private readonly Dictionary<CardInstance, CombatCardDrag> handViews =
            new Dictionary<CardInstance, CombatCardDrag>();
        private float endFeedback;

        public CombatScreen(RectTransform parent, GameDatabase database, RunState run, Action onBack)
            : this(parent, database, run, onBack, null, null) { }

        internal CombatScreen(RectTransform parent, GameDatabase database, RunState run, Action onBack,
            RunAutosave autosave, RoomCheckpoint checkpoint)
        {
            this.database = database;
            this.run = run;
            this.onBack = onBack;
            this.autosave = autosave;
            restActionResult = string.IsNullOrEmpty(checkpoint?.restResult) ? null : checkpoint.restResult;
            eventId = checkpoint?.eventId;
            eventMessage = string.IsNullOrEmpty(checkpoint?.eventMessage) ? null : checkpoint.eventMessage;
            eventDrop = database.FindConsumable(checkpoint?.eventDrop);
            eventCombat = checkpoint?.eventCombat == true;
            selectedHero = database.FindCharacter(run.CharacterId)
                ?? database.roster.FirstOrDefault(def => def && def.hero == run.Hero);
            string heroName = selectedHero ? database.T(selectedHero.nameKey) : run.Hero.ToString();
            Color heroColor = selectedHero ? selectedHero.accentColor : Accent;

            root = Panel(parent, "Encounter", Background).rectTransform;
            var body = Panel(root, "Battlefield", Color.clear).rectTransform;
            battlefield = body.gameObject.AddComponent<CanvasGroup>();
            arena = new RegionArena(body);

            var stageBackground = Panel(body, "Stage", Color.clear);
            stage = stageBackground.rectTransform;
            stageBackground.raycastTarget = true;
            var stageClick = stage.gameObject.AddComponent<CombatPointerClick>();
            stageClick.Click = () =>
            {
                if (!draggedCard)
                    ClearTargeting();
            };
            turn = Label(stage, "Turn", "", 15, Muted, 0, -59, 104, 24, FontStyle.Bold);
            turn.rectTransform.anchorMin = turn.rectTransform.anchorMax = new Vector2(0.5f, 1);

            var player = PanelAt(stage, "Player", Color.clear, 0, 0, 184, 150).rectTransform;
            player.anchorMin = player.anchorMax = new Vector2(0.22f, 0.385f);
            enemyFormation = Panel(stage, "Enemies", Color.clear).rectTransform;
            intentTips = Panel(stage, "IntentTips", Color.clear).rectTransform;
            kioskStage = PanelAt(stage, "KioskStage", Color.clear, 0, 0, 184, 150).rectTransform;
            kioskStage.anchorMin = kioskStage.anchorMax = new Vector2(0.73f, 0.40f);
            var playerShadow = Disc(player, "Shadow", new Color32(12, 19, 31, 160), 0, 0, 96);
            playerShadow.rectTransform.localScale = new Vector3(1, 0.15f, 1);
            playerVisual = PanelAt(player, "ActorArt", Color.clear, 0, 50, 124, 124).rectTransform;
            Sprite heroArt = selectedHero ? selectedHero.sdSprite : null;
            if (heroArt)
                CombatPortrait.Draw(playerVisual, heroArt, 0, 124, 124);
            else
            {
                Disc(playerVisual, "HeroAura", Color.Lerp(new Color32(26, 38, 51, 255), heroColor, 0.42f), 0, -8, 77);
                Silhouette(playerVisual, 0, -14, 83, 116);
            }
            playerHp = PlaceHpBar(player, "HP", 0, -19, 118);

            var gauge = PanelAt(player, "MechanicGauge", new Color32(22, 24, 30, 235), 0, 132, 136, 27).rectTransform;
            mechanicLabel = Label(gauge, "Mechanic", "", 12, Foreground, 0, 5, 134, 16, FontStyle.Bold);
            mechanicLabel.resizeTextForBestFit = true;
            mechanicLabel.resizeTextMinSize = 9;
            mechanicLabel.resizeTextMaxSize = 12;
            gaugePips = new Image[BacMechanic.MaxBac];
            for (int i = 0; i < gaugePips.Length; i++)
                gaugePips[i] = PanelAt(gauge, $"GaugePip_{i + 1}", PipColor, (i - 2) * 21, -8, 17, 5);
            var vfTrack = PanelAt(gauge, "VFTrack", PipColor, 0, -8, 104, 4).rectTransform;
            vfFill = Panel(vfTrack, "Fill", heroColor);
            statuses = new ActorStatusRow(player, -40, StatusName);

            playerCombatDetails = new[] { gauge.gameObject };

            BuildKioskArtwork();
            shopOpen = ButtonAt(kioskStage, "OpenShop", "키오스크 열기", Accent, Background,
                0, -86, 166, 36, () => ShowShop());
            HudArt.FrameButton(shopOpen, new Color32(118, 76, 41, 255), HudArt.Gold);
            shopOpen.GetComponentInChildren<Text>().color = HudArt.Gold;
            var leaveShop = ButtonAt(kioskStage, "LeaveShop", "나가기 (지도)", Surface, Foreground,
                0, -127, 166, 34, LeaveShop);
            HudArt.FrameButton(leaveShop, Surface, HudArt.Bronze);

            restStage = Panel(body, "RestStage", Background).rectTransform;
            restStage.offsetMax = new Vector2(0, -40);

            var campfireFrame = PanelAt(restStage, "CampfireIllustration", new Color32(106, 68, 36, 255),
                -166, 0, 400, 338).rectTransform;
            var campfirePanel = PanelAt(campfireFrame, "IllustrationWell", new Color32(43, 29, 21, 255),
                0, 0, 394, 332).rectTransform;
            var campfireArt = ArtworkAt(campfirePanel, "CampfireArtwork", database.campfireIllustration, 0, 0, 394, 332);
            if (!campfireArt.enabled)
                Label(campfirePanel, "IllustrationPlaceholder", "모닥불 일러스트", 22,
                    new Color32(224, 177, 118, 255), 0, 0, 370, 40);

            var restPanel = PanelAt(restStage, "RestChoices", Well, 212, 0, 308, 338).rectTransform;
            Label(restPanel, "RestTitle", "휴식", 28, Foreground, 0, 132, 268, 40, FontStyle.Bold);
            PanelAt(restPanel, "RestRule", Accent, 0, 108, 244, 2);
            restFeedback = Label(restPanel, "RestFeedback", "", 15, Muted, 0, 76, 264, 40);
            restHeal = ButtonAt(restPanel, "RestHeal", "휴식하기 (체력 +30%)", Accent, Background,
                0, 27, 264, 42, HealAtRest);
            restUpgrade = ButtonAt(restPanel, "RestUpgrade", "단련하기 (덱 카드 1장 선택)", Surface, Foreground,
                0, -23, 264, 42, () =>
                {
                    if (run.Phase != RunPhase.Rest || restActionResult != null)
                        return;
                    map.ShowRestUpgrades(database, run, UpgradeRestCard, CloseMap);
                    SyncInteraction();
                });
            restGear = ButtonAt(restPanel, "RestGear", "장비 진화", Surface, Foreground, 0, -73, 264, 42, OpenGear);
            ButtonAt(restPanel, "LeaveRest", "나가기 (지도)", Surface, Foreground, 0, -123, 264, 42,
                () => FinishRoom("연결된 다음 지점을 선택하세요."));

            hand = PanelAt(body, "Hand", Color.clear, 0, 86, 654, 164).rectTransform;
            hand.anchorMin = hand.anchorMax = new Vector2(0.5f, 0);
            supplies = Panel(body, "Supplies", Color.clear).rectTransform;
            energy = HudArt.Energy(supplies);
            drawButton = PileButton(supplies, "DrawPile", "뽑을 덱", Vector2.zero, 65,
                () => OpenCardViewer(CardZone.Draw), out draw);
            discardButton = PileButton(supplies, "DiscardPile", "버린 덱", Vector2.right, -80,
                () => OpenCardViewer(CardZone.Discard), out discard);
            exhaustButton = ButtonAt(supplies, "ExhaustPile", "", Surface, Foreground, -80, 64, 71, 16,
                () => OpenCardViewer(CardZone.Exhaust));
            var exhaustRect = (RectTransform)exhaustButton.transform;
            exhaustRect.anchorMin = exhaustRect.anchorMax = Vector2.right;
            exhaust = exhaustButton.GetComponentInChildren<Text>();
            exhaust.fontSize = 12;
            flightLayer = Panel(body, "CardFlights", Color.clear).rectTransform;
            endTurn = ButtonAt(supplies, "EndTurn", "턴 종료  [E]", Background, HudArt.Gold, -80, 94, 132, 39,
                EndPlayerTurn);
            HudArt.FrameButton(endTurn, new Color32(57, 39, 33, 255), HudArt.Bronze);
            endTurnHighlight = endTurn.targetGraphic.gameObject.AddComponent<Outline>();
            endTurnHighlight.effectColor = new Color32(255, 222, 140, 255);
            endTurnHighlight.effectDistance = new Vector2(3, 3);
            endTurnHighlight.enabled = false;
            targetingLine = Panel(body, "TargetingArrow", Color.clear).rectTransform;
            EnsureTargetingSprites();
            targetingSegments = new RectTransform[TargetingNodes + 1];
            targetingImages = new Image[TargetingNodes + 1];
            for (int i = 0; i < TargetingNodes; i++)
            {
                var node = PanelAt(targetingLine, $"ArrowNode_{i}", Color.white, 0, 0, 26, 26);
                node.sprite = targetingNodeSprite;
                targetingSegments[i] = node.rectTransform;
                targetingImages[i] = node;
            }
            var head = PanelAt(targetingLine, "ArrowHead", Color.white, 0, 0, 44, 44);
            head.sprite = targetingHeadSprite;
            targetingSegments[TargetingNodes] = head.rectTransform;
            targetingImages[TargetingNodes] = head;
            targetingLine.gameObject.SetActive(false);

            var endTurnRect = (RectTransform)endTurn.transform;
            endTurnRect.anchorMin = endTurnRect.anchorMax = Vector2.right;

            stunNotice = PanelAt(body, "StunNotice", new Color32(109, 38, 55, 255), 214, -84, 396, 35);
            stunNotice.rectTransform.anchorMin = stunNotice.rectTransform.anchorMax = Vector2.up;
            Text(stunNotice.transform, "Notice", "기절 상태! 이번 턴은 턴 종료만 가능합니다", 16,
                Foreground, FontStyle.Bold);
            stunNotice.gameObject.SetActive(false);

            var discardPrompt = PanelAt(body, "DiscardNotice", new Color32(37, 33, 43, 251),
                0, 175, 360, 25);
            discardPrompt.rectTransform.anchorMin = discardPrompt.rectTransform.anchorMax = new Vector2(.5f, 0);
            var promptOutline = discardPrompt.gameObject.AddComponent<Outline>();
            promptOutline.effectColor = HudArt.Bronze;
            promptOutline.effectDistance = new Vector2(1, -1);
            discardNotice = Label(discardPrompt.transform, "Notice", "", 16, HudArt.Gold,
                0, 0, 345, 23, FontStyle.Bold);
            FitCardText(discardNotice, 15, 16);
            discardPrompt.gameObject.SetActive(false);
            notice = Label(body, "RoomMessage", "", 28, Foreground, 0, 5, 680, 78, FontStyle.Bold);
            roomAction = ButtonAt(body, "RoomAction", "지도 열기", Accent, Background, 0, -65, 180, 44, () =>
            {
                if (run.Phase == RunPhase.Ended)
                    onBack();
                else
                    OpenMap();
            });
            roomActionLabel = roomAction.GetComponentInChildren<Text>();
            roomFade = Panel(body, "RoomFade", Background).rectTransform;
            roomFade.gameObject.SetActive(false);
            turnPlayback = new TurnPlayback(body);

            feedback = new CombatFeedback(body);
            map = new MapOverlay(root);
            var top = Panel(root, "TopBar", new Color32(36, 30, 29, 255)).rectTransform;
            topBar = top.gameObject.AddComponent<CanvasGroup>();
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = Vector2.one;
            top.offsetMin = new Vector2(0, -40);
            top.offsetMax = Vector2.zero;
            HudArt.TopTrim(top);

            var stats = PanelAt(top, "Stats", Color.clear, 0, 0, 0, 0).rectTransform;
            stats.anchorMin = stats.anchorMax = new Vector2(0, 0.5f);
            Label(stats, "HeroName", heroName, 17, Foreground, 57, 0, 90, 32, FontStyle.Bold);
            var healthInk = new Color32(255, 130, 140, 255);
            HudArt.Glyph(stats, "Heart", HudSymbol.Heart, healthInk, 115, 0, 17);
            topHp = Label(stats, "HeroHP", "", 15, healthInk, 157, 0, 64, 32, FontStyle.Bold);
            HudArt.Glyph(stats, "Coin", HudSymbol.Coin, HudArt.Gold, 206, 0, 18);
            credits = Label(stats, "Credits", "", 14, HudArt.Gold, 251, 0, 68, 32, FontStyle.Bold);
            for (int i = 0; i < ConsumableSlots.DefaultPotionCap; i++)
                MakeSlot(stats, ConsumableKind.Potion, i, 317 + i * 54);
            MakeSlot(stats, ConsumableKind.Food, 0, 490);
            stop = Label(stats, "Stop", "", 13, Foreground, 648, 0, 148, 32);
            stop.resizeTextForBestFit = true;
            stop.resizeTextMinSize = 11;
            stop.resizeTextMaxSize = 13;

            var tools = PanelAt(top, "Tools", Color.clear, 0, 0, 0, 0).rectTransform;
            tools.anchorMin = tools.anchorMax = new Vector2(1, 0.5f);
            gearButton = ButtonAt(tools, "GearDeck", "장비", Surface, Foreground, -206, 0, 52, 30, OpenGear);
            mapButton = ButtonAt(tools, "Map", "지도", Surface, Foreground, -151, 0, 52, 30, ToggleMap);
            deckButton = ButtonAt(tools, "MasterDeck", "덱", Surface, Foreground, -93, 0, 56, 30,
                () => OpenCardViewer(CardZone.Deck));
            HudArt.FrameButton(gearButton, new Color32(35, 37, 43, 255), HudArt.Bronze);
            gearButton.GetComponentInChildren<Text>().fontSize = 14;
            HudArt.IconButton(mapButton, HudSymbol.Scroll);
            HudArt.IconButton(deckButton, HudSymbol.Deck, 1, -16);
            deckCount = HudArt.Count(deckButton.transform, "DeckCount", 19, 8, 16);

            shop = new RoundModal(root, "ShopOverlay", 820, 434);
            mystery = new MysteryEventScreen(root);
            gear = new GearOverlay(root, database, run, CloseGear, SaveProgress);
            cardViewer = new CardViewer(root, database, CloseCardViewer);
            rewards = new VictoryRewardOverlay(root, database, run, Refresh, FinishVictory, OpenGear, SaveProgress);

            if (run.MapProgress == null)
                run.BeginChapter(1);
            if (run.Phase == RunPhase.InCombat)
                run.Phase = RunPhase.Prep;
            LoadRoom(checkpoint);
        }

        private bool CanAct => !paused && !map.IsOpen && !gear.IsOpen && !rewards.IsOpen && !shop.IsOpen && !mystery.IsOpen
            && !cardViewer.IsOpen && !turnPlayback.IsPlaying && ctx?.Phase == CombatPhase.PlayerInput;

        private bool InputReady => CanAct && !UiMotion.IsPlayingWithin(root);
        private bool AwaitingDiscard => ctx?.IsAwaitingDiscard == true;

        private EnemyCombatant FirstLivingEnemy => ctx?.Enemies.FirstOrDefault(enemy => !enemy.IsDead);

        private bool CanPlay(CardInstance card) =>
            ctx.CanPlay(card, card.Def.Target == TargetMode.Enemy ? FirstLivingEnemy : null) == PlayFail.None;

        internal void SetPaused(bool value)
        {
            paused = value;
            if (paused)
            {
                ctx?.PushPause("PauseMenu");
                CancelTargeting();
            }
            else
            {
                ctx?.PopPause("PauseMenu");
            }
        }

        internal bool TryConsumeEscape()
        {
            if (CancelTargeting())
                return true;
            if (cardViewer.IsOpen)
                CloseCardViewer();
            else if (gear.IsOpen)
                CloseGear();
            else if (shop.IsOpen)
                dismissShop();
            else if (map.IsOpen)
                CloseMap();
            else if (!rewards.TryConsumeEscape())
                return false;
            return true;
        }

        private bool CancelTargeting()
        {
            if (targetingCard == null)
                return false;

            bool wasDragging = draggedCard;
            ClearTargeting();
            if (wasDragging)
                RefreshHand();
            return true;
        }

        public void Tick(float deltaTime)
        {
            UpdateCardTooltip();
            if (paused)
                return;

            feedback.Tick(deltaTime);
            if (turnPlayback.Tick(deltaTime))
                return;

            if (UiMotion.IsPlayingWithin(root))
                return;
            if (endFeedback > 0)
            {
                endFeedback = Mathf.Max(0, endFeedback - deltaTime);
                if (endFeedback == 0)
                {
                    if (run.Phase == RunPhase.Reward)
                        rewards.ShowRewards();
                    else
                        Refresh();
                }
            }

            if (run.InCombat && AwaitingDiscard != discardNotice.transform.parent.gameObject.activeSelf)
                Refresh();

            if (Mouse.current?.rightButton.wasPressedThisFrame == true)
                CancelTargeting();

            if (Keyboard.current?.eKey.wasPressedThisFrame == true && InputReady && !AwaitingDiscard &&
                !draggedCard && targetingCard == null)
            {
                EndPlayerTurn();
                return;
            }

            if (!CanAct || !ctx.IsClockRunning)
                return;

            int count = ctx.Hand.Count;
            ctx.Tick(deltaTime);
            if (ctx.Hand.Count != count && (!draggedCard || !CanPlay(targetingCard)))
                Refresh();
            else
            {
                if (ctx.Hand.Count != count)
                    RefreshPiles();
                RefreshTimers();
            }
        }

        private void SaveProgress()
        {
            if (autosave == null || run.Phase == RunPhase.Ended ||
                (run.Phase == RunPhase.Reward && run.Chapter == ChapterRouteGenerator.MaxChapter &&
                 run.MapProgress.CurrentKind == RoomKind.Boss))
                return;

            autosave.Save(run, new RoomCheckpoint
            {
                restResult = restActionResult,
                shopCards = run.Phase == RunPhase.Shop ? shopCards.Select(card => card.id).ToArray() : null,
                kioskActionUsed = run.Phase == RunPhase.Shop && kioskActionUsed,
                eventId = eventId,
                eventMessage = eventMessage,
                eventDrop = eventDrop ? eventDrop.id : null,
                eventCombat = eventCombat,
                rewards = run.Phase == RunPhase.Reward ? rewards.Capture() : null
            });
        }

        private void LoadRoom(RoomCheckpoint checkpoint = null)
        {
            arena.Show(run.Chapter, database.FindRegion(run.Chapter));
            roomFade.gameObject.SetActive(true);
            var curtain = roomFade.GetComponent<CanvasGroup>();
            if (!curtain)
                curtain = roomFade.gameObject.AddComponent<CanvasGroup>();
            curtain.alpha = 0.72f;
            curtain.blocksRaycasts = curtain.interactable = false;
            UiMotion.Fade(roomFade, null, false, () => roomFade.gameObject.SetActive(false), 0.21f);
            var progress = run.MapProgress;
            if (progress.RoomComplete || run.Phase == RunPhase.Ended)
            {
                Refresh();
                if (run.Phase != RunPhase.Ended)
                    OpenMap();
                return;
            }

            if (run.Phase == RunPhase.Reward)
            {
                roomMessage = "전투 승리";
                if (checkpoint?.rewards != null)
                    rewards.Restore(progress.CurrentKind, checkpoint.rewards);
                else
                    FinishVictory();
                return;
            }

            switch (progress.CurrentKind)
            {
                case RoomKind.Start:
                    ShowStartBlessing();
                    return;
                case RoomKind.Rest:
                    run.Phase = RunPhase.Rest;
                    Refresh();
                    (restHeal.interactable ? restHeal : restUpgrade.interactable ? restUpgrade : restGear).Select();
                    return;
                case RoomKind.Shop:
                    shopCards.Clear();
                    bool restoringShop = run.Phase == RunPhase.Shop && checkpoint != null;
                    kioskActionUsed = restoringShop && checkpoint.kioskActionUsed;
                    if (restoringShop && checkpoint.shopCards != null)
                        shopCards.AddRange(checkpoint.shopCards.Select(database.FindCard).Where(IsKioskCard));
                    else
                    {
                        var candidates = VictoryRewardOverlay.EligibleCards(database, run).Where(IsKioskCard).ToList();
                        run.Rng.Reward.Shuffle(candidates);
                        shopCards.AddRange(candidates.Take(4));
                    }
                    run.Phase = RunPhase.Shop;
                    Refresh();
                    shopOpen.Select();
                    return;
                case RoomKind.Event:
                    if (eventCombat && run.Phase == RunPhase.Prep)
                    {
                        BeginEncounter(RoomKind.Combat);
                        Refresh();
                    }
                    else if (eventMessage != null)
                    {
                        run.Phase = RunPhase.Event;
                        mystery.Open(MysteryEventCatalog.Find(eventId));
                        ShowMysteryOutcome();
                        Refresh();
                    }
                    else
                        ShowMystery();
                    return;
                default:
                    BeginEncounter(progress.CurrentKind);
                    Refresh();
                    return;
            }
        }

        private void BeginEncounter(RoomKind kind)
        {
            ClearTargeting();
            feedback.Clear();
            handViews.Clear();
            foreach (var view in enemies)
            {
                view.Root.gameObject.SetActive(false);
                Object.Destroy(view.Root.gameObject);
                view.IntentTooltip.transform.parent.gameObject.SetActive(false);
                Object.Destroy(view.IntentTooltip.transform.parent.gameObject);
            }
            enemies.Clear();

            var pack = EncounterCatalog.Pick(kind, run.Chapter, run.Rng.Ai)
                ?? throw new InvalidOperationException($"No encounter for {kind} in chapter {run.Chapter}.");
            var definitions = pack.EnemyIds.Select(id => database.FindEnemy(id)
                ?? throw new InvalidOperationException($"GameDatabase has no enemy with id '{id}'.")).ToArray();
            var combatants = definitions.Select(def => def.CreateCombatant()).ToArray();
            for (int i = 0; i < combatants.Length; i++)
                enemies.Add(CreateEnemyView(definitions[i], combatants[i], i, combatants.Length));

            ctx = run.BeginCombat(combatants, selectedHero?.CreateMechanic(database));
            var encounter = ctx;
            encounter.DamageDealt += OnDamage;
            encounter.CardExpired += card =>
            {
                if (card.Def.Id == CharacterDef.ShoichiBiyakId && handViews.TryGetValue(card, out var view) && view)
                    feedback.Ember(view.Visual);
            };
            encounter.CombatEnded += _ =>
            {
                HideCardTooltip();
                run.EndCombat(encounter);
                endFeedback = 0.32f;
                if (encounter.Phase == CombatPhase.Victory)
                {
                    CloseGear();
                    map.Close();
                    roomMessage = "전투 승리";
                    rewards.Prepare(kind);
                    if (kind == RoomKind.Boss && run.Chapter == ChapterRouteGenerator.MaxChapter)
                        autosave?.Delete();
                    else
                        SaveProgress();
                }
                else
                {
                    roomMessage = "패배";
                    autosave?.Delete();
                }
            };
            encounter.Start();
            if (!encounter.IsOver && run.Loadout.Weapon?.WeaponSkillCard is ICardData weaponSkill)
                encounter.AddToHand(weaponSkill);
        }

        private EnemyView CreateEnemyView(EnemyDef definition, EnemyCombatant enemy, int index, int count)
        {
            float span = count <= 1 ? 0f : count == 2 ? 0.20f : count == 3 ? 0.34f : 0.435f;
            float centerX = count >= 4 ? 0.7075f : 0.72f;
            float x = count <= 1 ? centerX : centerX - span * 0.5f + span * index / (count - 1);
            float boxWidth = count >= 4 ? 136f : count == 3 ? 152f : 170f;
            float artWidth = count >= 4 ? 100f : 116f;
            float artHeight = count >= 4 ? 66f : 72f;
            var hitbox = PanelAt(enemyFormation, $"Enemy_{index + 1}", Color.clear,
                0, 32, boxWidth, 146);
            hitbox.canvasRenderer.cullTransparentMesh = false;
            var foe = hitbox.rectTransform;
            foe.anchorMin = foe.anchorMax = new Vector2(x, 0.385f);
            var click = foe.gameObject.AddComponent<CombatPointerClick>();
            click.Click = () =>
            {
                if (targetingCard != null && !draggedCard)
                    PlayCard(targetingCard, enemy);
            };

            var highlight = Panel(foe, "TargetHighlight", Color.clear);
            var shadow = Disc(foe, "Shadow", new Color32(12, 19, 31, 160), 0, -32, 92);
            shadow.rectTransform.localScale = new Vector3(1, 0.12f, 1);
            var visual = PanelAt(foe, "ActorArt", Color.clear, 0, 0, artWidth, artHeight).rectTransform;
            if (definition.sprite)
                ArtworkAt(visual, "Sprite", definition.sprite, 0, 0, artWidth, artHeight).color = definition.tint;
            else
                Silhouette(visual, 0, 0, 75, 62, beast: true);
            var name = Label(foe, "Name", database.T(definition.nameKey), 14, Foreground,
                0, 47, 160, 18, FontStyle.Bold);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 10;
            name.resizeTextMaxSize = 14;
            var hp = PlaceHpBar(foe, "HP", 0, -44, 114);

            var badge = PanelAt(foe, "IntentBadge", Well, 0, 74, 74, 27);
            badge.raycastTarget = true;
            var disc = Disc(badge.transform, "IntentBadgeIcon", new Color32(74, 57, 47, 255), -23, 0, 22);
            var glyph = new GameObject("Icon", typeof(RectTransform), typeof(IntentGlyph));
            glyph.layer = disc.gameObject.layer;
            glyph.transform.SetParent(disc.transform, false);
            var icon = glyph.GetComponent<IntentGlyph>();
            icon.raycastTarget = false;
            Center(icon.rectTransform, 0, 20, 20);
            var intent = Label(badge.transform, "Intent", "", 14, Accent, 10, 0, 49, 24, FontStyle.Bold);
            var bleed = HudArt.Glyph(badge.transform, "Bleed", HudSymbol.Drop, new Color32(255, 99, 116, 255),
                -8, 0, 13);
            var thresholdBox = PanelAt(badge.transform, "ChargeBreakBadge", new Color32(62, 41, 31, 255),
                33, -9, 25, 17);
            var threshold = Label(thresholdBox.transform, "ChargeBreakRemaining", "", 10, HudArt.Gold,
                0, 0, 25, 16, FontStyle.Bold);

            var tooltip = PanelAt(intentTips, "IntentTooltip", new Color32(30, 24, 25, 255), 0, 0, 340, 86);
            var border = tooltip.gameObject.AddComponent<Outline>();
            border.effectColor = HudArt.Bronze;
            border.effectDistance = new Vector2(1, 1);
            var explanation = Text(tooltip.transform, "Details", "", 13, Foreground, alignment: TextAnchor.MiddleLeft);
            explanation.rectTransform.offsetMin = new Vector2(13, 4);
            explanation.rectTransform.offsetMax = new Vector2(-13, -4);
            badge.gameObject.AddComponent<HoverTooltip>().Initialize(tooltip.gameObject, anchor: badge.rectTransform);
            var enemyStatuses = new ActorStatusRow(foe, -65, StatusName);

            return new EnemyView
            {
                Enemy = enemy, Root = foe, Visual = visual, Hitbox = hitbox, Highlight = highlight, Hp = hp,
                IntentBadge = badge, Intent = intent, IntentIcon = icon, IntentIconDisc = disc,
                BleedIcon = bleed, ChargeThreshold = threshold, IntentTooltip = explanation, Statuses = enemyStatuses,
                Slam = definition.intentPattern.FirstOrDefault(entry => entry?.kind == IntentKind.HeavyStunAttack),
                Group = foe.gameObject.AddComponent<CanvasGroup>()
            };
        }

        private void FinishVictory()
        {
            if (run.Phase != RunPhase.Reward || !run.MapProgress.TryCompleteRoom())
                return;
            if (run.MapProgress.ChapterComplete)
            {
                AdvanceChapter();
                return;
            }

            run.Phase = RunPhase.Map;
            SaveProgress();
            Refresh();
            OpenMap();
        }

        private void AdvanceChapter()
        {
            if (!run.MapProgress.ChapterComplete || run.Phase == RunPhase.Ended)
                return;
            if (run.Chapter == ChapterRouteGenerator.MaxChapter)
            {
                run.Phase = RunPhase.Ended;
                autosave?.Delete();
                onBack();
                return;
            }

            ctx = null;
            roomMessage = "";
            map.Close();
            run.BeginChapter(run.Chapter + 1);
            ResetRoomFeedback();
            SaveProgress();
            LoadRoom();
            if (run.InCombat)
                endTurn.Select();
        }

        private void SelectExit(int id)
        {
            if (run.InCombat || rewards.IsOpen || run.Phase == RunPhase.Ended || !run.MapProgress.TryEnter(id))
                return;

            map.Close();
            ctx = null;
            roomMessage = "";
            ResetRoomFeedback();
            run.Phase = RunPhase.Prep;
            SaveProgress();
            LoadRoom();
            if (run.InCombat)
                endTurn.Select();
        }

        private void ResetRoomFeedback()
        {
            restActionResult = null;
            eventId = null;
            eventMessage = null;
            eventDrop = null;
            eventCombat = false;
            feedback.Clear();
        }

        private void ToggleMap()
        {
            if (map.IsOpen)
                CloseMap();
            else
                OpenMap();
        }

        private void OpenMap()
        {
            if (endFeedback > 0 || rewards.IsOpen || shop.IsOpen || mystery.IsOpen)
                return;

            gear.Close();
            var progress = run.MapProgress;
            string message = run.InCombat ? "전투를 마치면 다음 지점을 선택할 수 있습니다."
                : string.IsNullOrEmpty(roomMessage) ? "연결된 다음 지점을 선택하세요." : roomMessage;
            map.Show(progress, !run.InCombat && run.Phase != RunPhase.Ended, message, SelectExit, CloseMap,
                BuildRoomActions, database.RegionName(run.Chapter));
            SyncInteraction();
        }

        private void CloseMap()
        {
            map.Close();
            SyncInteraction();
            mapButton.Select();
        }

        private void BuildRoomActions(RectTransform side)
        {
            var progress = run.MapProgress;
            if (progress.ChapterComplete && run.Phase != RunPhase.Ended)
            {
                ButtonAt(side, "NextChapter", VictoryRewardOverlay.ContinueLabel(run.Chapter), Accent, Background,
                    0, 26, 228, 42, AdvanceChapter);
            }
        }

        private void HealAtRest()
        {
            if (run.Phase != RunPhase.Rest || restActionResult != null || run.Hp >= run.MaxHp)
                return;

            int heal = run.Heal(Mathf.RoundToInt(run.MaxHp * 0.3f));
            restActionResult = $"휴식 · HP {heal} 회복";
            if (heal > 0)
                feedback.Heal(restFeedback.rectTransform, heal);
            SaveProgress();
            Refresh();
            restGear.Select();
        }

        private void UpgradeRestCard(CardInstance card)
        {
            if (run.Phase != RunPhase.Rest || restActionResult != null || !run.Deck.Contains(card) || !MapOverlay.CanUpgrade(card))
                return;

            card.Def = ((CardDef)card.Def).upgraded;
            card.Upgraded = true;
            restActionResult = $"카드 강화 · {GearOverlay.CardName(database, card)}";
            SaveProgress();
            CloseMap();
            Refresh();
            restGear.Select();
        }

        private void FinishRoom(string message)
        {
            if (!run.MapProgress.TryCompleteRoom())
                return;
            run.Phase = RunPhase.Map;
            roomMessage = message;
            SaveProgress();
            Refresh();
            OpenMap();
        }

        private void BuildKioskArtwork()
        {
            var shadow = Disc(kioskStage, "KioskShadow", new Color32(12, 19, 31, 160), 0, -55, 112);
            shadow.rectTransform.localScale = new Vector3(1, 0.16f, 1);
            // Anchor the stand socket at the horizon so the pad extends toward the viewer across the floor.
            var artwork = ArtworkAt(kioskStage, "KioskArtwork", database.kioskSprite, 0, 20, 130, 160);
            artwork.raycastTarget = true;
            artwork.gameObject.AddComponent<CombatPointerClick>().Click = () => ShowShop();
        }

        private void ShowShop(string result = null)
        {
            if (run.Phase != RunPhase.Shop)
                return;

            var panel = ShowKioskPanel("KIOSK", true);
            Label(panel, "KioskPrompt", "아이템을 선택하세요.", 16, Muted, -176, 184, 230, 35,
                alignment: TextAnchor.MiddleLeft);

            var materialSection = PanelAt(panel, "MaterialSection", Well, 0, 52, 772, 180).rectTransform;
            Label(materialSection, "Materials", "물품 구매 · 특수 재료", 19, Foreground, -240, 70, 260, 27,
                FontStyle.Bold, TextAnchor.MiddleLeft);

            var materials = KioskMaterialIds.Select(database.FindMaterial)
                .Where(material => material).ToArray();
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                int price = material.shopPrice;
                string name = database.T(material.nameKey);
                string unavailable = !material.IsUnlocked(run.Chapter) ? "2챕터부터 구매 가능"
                    : !run.Wallet.CanAfford(price) ? "크레딧 부족"
                    : kioskActionUsed ? "이번 상점 이용 완료" : null;
                bool canBuy = unavailable == null;
                var card = PanelAt(materialSection, $"Material_{material.id}",
                    canBuy ? Surface : new Color32(69, 28, 37, 255),
                    (i - (materials.Length - 1) * 0.5f) * 149, -16, 137, 120);
                Label(card.transform, "MaterialName", name, 16, Foreground, 0, 42, 126, 24, FontStyle.Bold);
                ArtworkAt(card.transform, "Icon", material.icon, 0, 4, 60, 60);
                var buy = ButtonAt(card.transform, $"Buy_{material.id}", $"{price} 크레딧",
                    canBuy ? Accent : Color.white, canBuy ? Background : new Color32(255, 206, 208, 255),
                    0, -39, 117, 29, () =>
                    {
                        if (!CanUseKiosk(panel) || !material.IsUnlocked(run.Chapter) || !run.Wallet.TrySpend(price))
                            return;

                        run.Materials.Add(material.id);
                        CompleteKioskAction($"{name} 구매");
                    });
                buy.GetComponentInChildren<Text>().fontSize = 15;
                if (!canBuy)
                {
                    buy.transition = Selectable.Transition.None;
                    ((TacticalCardFrame)buy.targetGraphic).SetPalette(new Color32(109, 38, 48, 255),
                        new Color32(173, 80, 89, 255));
                    card.raycastTarget = true;
                    var tooltip = PanelAt(card.transform, "UnavailableTooltip", Background, 0, 100, 172, 28);
                    var outline = tooltip.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color32(163, 87, 96, 255);
                    Text(tooltip.transform, "Reason", unavailable, 14, Foreground, FontStyle.Bold);
                    card.gameObject.AddComponent<HoverTooltip>().Initialize(tooltip.gameObject, raiseOwner: true);
                }
                buy.interactable = canBuy;
            }
            if (materials.Length == 0)
                Label(materialSection, "NoMaterials", "구매할 수 있는 재료가 없습니다.", 16, Muted, 0, -16, 720, 42);

            var equipmentSection = PanelAt(panel, "EquipmentSection", Well, -242, -96, 288, 100).rectTransform;
            Label(equipmentSection, "Equipment", "장비 강화", 19, Foreground, 0, 27, 260, 28,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            ButtonAt(equipmentSection, "ShopGear", "장비 강화 / 진화", Accent, Background, 0, -15, 260, 38, () =>
            {
                shop.Close();
                returnToShopFromGear = true;
                OpenGear();
            });

            var cardSection = PanelAt(panel, "CardSection", Well, 150, -96, 472, 100).rectTransform;
            Label(cardSection, "Cards", "카드", 19, Foreground, 0, 27, 444, 28,
                FontStyle.Bold, TextAnchor.MiddleLeft);
            Color cardActionText = kioskActionUsed ? Muted : Foreground;
            ButtonAt(cardSection, "ShopUpgrade", "카드 강화", Surface, cardActionText, -151, -15, 142, 38,
                () => ShowKioskDeckPicker(true)).interactable = !kioskActionUsed;
            ButtonAt(cardSection, "ShopSell", "카드 판매", Surface, cardActionText, 0, -15, 142, 38,
                () => ShowKioskDeckPicker(false)).interactable = !kioskActionUsed;
            ButtonAt(cardSection, "ShopBuy", "카드 구매", Surface, cardActionText, 151, -15, 142, 38,
                ShowKioskCardStock).interactable = !kioskActionUsed;

            if (kioskActionUsed)
            {
                Label(panel, "ShopStatus", "이번 상점 이용 완료", 18, Accent, 0, -169, 740, 28, FontStyle.Bold);
                if (!string.IsNullOrEmpty(result))
                    Label(panel, "ShopResult", result, 15, Muted, 0, -194, 740, 24);
            }
            else
            {
                Label(panel, "ShopServiceLimit", "이번 방문에서 재료 또는 카드 서비스 1회 이용 가능",
                    15, Muted, 0, -176, 740, 28);
            }

            Refresh();
        }

        private RectTransform ShowKioskPanel(string title, bool isMain = false)
        {
            var panel = shop.Show(title, TextAnchor.MiddleLeft);
            Label(panel, "ShopCredits", $"크레딧 {run.Wallet.Credits}", 17, Accent, 211, 184, 140, 35,
                FontStyle.Bold, TextAnchor.MiddleRight);
            dismissShop = isMain ? CloseShop : () => ShowShop();
            ButtonAt(panel, isMain ? "CloseShop" : "BackToShop", isMain ? "닫기" : "뒤로",
                Surface, Foreground, 345, 184, 82, 34, dismissShop).Select();
            return panel;
        }

        private void CloseShop()
        {
            shop.Close();
            SyncInteraction();
            shopOpen.Select();
        }

        private void ShowKioskDeckPicker(bool upgrade)
        {
            if (!CanUseKiosk())
                return;

            var panel = ShowKioskPanel(upgrade ? "카드 강화" : "카드 판매");
            var cards = (upgrade ? run.Deck.Where(MapOverlay.CanUpgrade) : run.Deck).ToArray();
            bool canSell = run.Deck.Count > MinimumDeckSize;
            string prompt = upgrade
                ? (cards.Length > 0 ? "강화할 카드 한 장을 선택하세요." : "강화할 수 있는 카드가 없습니다.")
                : $"덱 {run.Deck.Count}장 · 최소 {MinimumDeckSize}장 유지";
            Label(panel, "PickerPrompt", prompt, 16, Muted, 0, 124, 740, 32);

            const int rowHeight = 46;
            var list = ScrollList(panel, "DeckPicker", 0, -42, 772, 288, cards.Length * rowHeight);
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                string name = GearOverlay.CardName(database, card);
                string action = upgrade ? "UpgradeCard" : "SellCard";
                string label = upgrade ? "강화 +" : $"+{ShopCardSalePrice} 크레딧";
                var row = ButtonAt(list, $"{action}_{card.Uid}", "", Surface, Foreground, 0, 0, 756, 40, () =>
                {
                    if (!CanUseKiosk(panel) || !run.Deck.Contains(card))
                        return;

                    if (upgrade)
                    {
                        if (!MapOverlay.CanUpgrade(card))
                            return;

                        card.Def = ((CardDef)card.Def).upgraded;
                        card.Upgraded = true;
                        CompleteKioskAction($"{GearOverlay.CardName(database, card)} 강화");
                    }
                    else if (run.Deck.Count > MinimumDeckSize && run.RemoveCard(card.Uid))
                    {
                        run.Wallet.Add(ShopCardSalePrice);
                        CompleteKioskAction($"{name} 판매 · +{ShopCardSalePrice} 크레딧");
                    }
                });
                PlaceListRow((RectTransform)row.transform, i, rowHeight);
                Label(row.transform, "CardName", name, 17, Foreground, -78, 0, 564, 38,
                    alignment: TextAnchor.MiddleLeft);
                Label(row.transform, "CardAction", label, 15, upgrade || canSell ? Accent : Muted, 288, 0, 132, 38);
                row.interactable = upgrade || canSell;
            }
        }

        private bool IsKioskCard(CardDef card) =>
            card && (card.Keywords & CardKeywords.Token) == 0 &&
            (card.Owner == run.Hero || card.Owner == CharacterTag.Common);

        private void ShowKioskCardStock()
        {
            if (!CanUseKiosk())
                return;

            var panel = ShowKioskPanel("카드 구매");
            Label(panel, "PickerPrompt", shopCards.Count == 0 ? "구매할 수 있는 카드가 없습니다." : "구매할 카드 한 장을 선택하세요.",
                16, Muted, 0, 124, 740, 32);

            for (int i = 0; i < shopCards.Count; i++)
            {
                var card = shopCards[i];
                string name = database.T(card.nameKey);
                var offer = TacticalCardButton(panel, $"BuyCard_{card.id}", card, card.art, name,
                    database.T(card.descriptionKey), (i - (shopCards.Count - 1) * 0.5f) * 165, -6, 142, 211, () =>
                    {
                        if (!CanUseKiosk(panel) || !shopCards.Contains(card) || !run.Wallet.TrySpend(ShopCardPrice))
                            return;
                        run.AddCard(card);
                        CompleteKioskAction($"{name} 구매");
                    });
                Label(offer.transform, "Price", $"{ShopCardPrice} 크레딧", 16, Accent, 0, -125, 131, 27,
                    FontStyle.Bold);
                offer.interactable = run.Wallet.CanAfford(ShopCardPrice);
            }
        }

        private bool CanUseKiosk(RectTransform panel = null) =>
            shop.IsOpen && run.Phase == RunPhase.Shop && !kioskActionUsed &&
            (ReferenceEquals(panel, null) || panel && panel.gameObject.activeInHierarchy);

        private void CompleteKioskAction(string result)
        {
            kioskActionUsed = true;
            SaveProgress();
            ShowShop(result);
        }

        private void LeaveShop()
        {
            if (run.Phase != RunPhase.Shop)
                return;

            shop.Close();
            FinishRoom("연결된 다음 지점을 선택하세요.");
        }

        private void ShowStartBlessing()
        {
            run.Phase = RunPhase.Prep;
            mystery.Show(StartBlessingCatalog.Blessing, run, choice =>
            {
                if (!mystery.IsOpen || run.MapProgress.RoomComplete || !choice.CanChoose(run))
                    return;

                var pool = new MysteryEventPool(upgradeOf: card => (card as CardDef)?.upgraded);
                var result = StartBlessingCatalog.Execute(run, choice.Id, pool);
                mystery.Close();
                FinishRoom(result.Summary);
            }, selectedHero ? selectedHero.sdSprite : null, selectedHero ? selectedHero.accentColor : Accent);
            Refresh();
        }

        private void ShowMystery()
        {
            run.Phase = RunPhase.Event;
            var ev = MysteryEventCatalog.Roll(run);
            bool resolved = false;
            mystery.Show(ev, run, choice =>
            {
                if (resolved || !mystery.IsOpen || run.Phase != RunPhase.Event || !choice.CanChoose(run))
                    return;

                resolved = true;
                var cards = VictoryRewardOverlay.EligibleCards(database, run);
                var pool = new MysteryEventPool(database.consumables.Where(def => def).ToArray(), cards,
                    cards.Where(card => card.Rarity == CardRarity.Rare).ToArray(),
                    card => (card as CardDef)?.upgraded);
                var result = MysteryEventCatalog.Execute(run, ev, choice.Id, pool);
                var lines = new List<string> { result.Summary };
                if (result.CardUpgraded != null)
                    lines.Add($"강화 · {GearOverlay.CardName(database, result.CardUpgraded)}");
                if (result.CardAdded != null)
                    lines.Add($"획득 · {GearOverlay.CardName(database, result.CardAdded)}");
                if (result.Consumable != null)
                    lines.Add($"발견 · {database.T(result.Consumable.NameKey)}");
                eventId = ev.Id;
                eventMessage = string.Join("\n", lines);
                eventDrop = result.ConsumableGranted ? null : result.Consumable as ConsumableDef;
                eventCombat = result.StartsCombat;
                SaveProgress();
                ShowMysteryOutcome();
                Refresh();
            });
            Refresh();
        }

        private void ShowMysteryOutcome()
        {
            if (!eventDrop)
            {
                mystery.ShowOutcome(eventMessage, eventCombat, () =>
                {
                    if (!mystery.IsOpen || run.Phase != RunPhase.Event)
                        return;
                    mystery.Close();
                    if (eventCombat)
                    {
                        run.Phase = RunPhase.Prep;
                        SaveProgress();
                        BeginEncounter(RoomKind.Combat);
                        Refresh();
                        endTurn.Select();
                    }
                    else
                        FinishRoom(eventMessage);
                });
                return;
            }

            var names = run.Consumables.SlotsFor(eventDrop.Kind).Select(slot => database.T(slot.NameKey)).ToArray();
            mystery.ShowReplacement(eventMessage, names, index =>
            {
                if (run.Consumables.TryDiscard(eventDrop.Kind, index))
                {
                    run.Consumables.TryAdd(eventDrop);
                    ResolveDrop("선택한 슬롯을 교체했습니다.");
                }
            }, () => ResolveDrop("소모품을 두고 떠났습니다."));

            void ResolveDrop(string line)
            {
                eventMessage += "\n" + line;
                eventDrop = null;
                SaveProgress();
                ShowMysteryOutcome();
                Refresh();
            }
        }

        private void OpenGear()
        {
            gear.ShowEquipment();
            SyncInteraction();
        }

        private void CloseGear()
        {
            if (!gear.IsOpen)
                return;

            gear.Close();
            if (returnToShopFromGear)
            {
                returnToShopFromGear = false;
                ShowShop();
            }
            else if (rewards.IsOpen)
                rewards.ShowRewards();
            else
            {
                Refresh();
                gearButton.Select();
            }
        }

        private void MakeSlot(RectTransform top, ConsumableKind kind, int i, float x)
        {
            Button button = null;
            button = ButtonAt(top, $"{kind}_{i + 1}", "", kind == ConsumableKind.Food ? FoodColor : PotionColor,
                Foreground, x, 0, 52, 32, () =>
                {
                    if (!button.IsInteractable())
                        return;
                    bool food = kind == ConsumableKind.Food;
                    bool inCombat = run.InCombat;
                    int hpBefore = run.Hp;
                    bool used = food ? run.Consumables.TryEat(i, run, out _) :
                        ResolvePotion(i);
                    if (!used)
                        return;
                    if (food)
                    {
                        roomMessage = "음식을 사용해 HP를 회복했습니다.";
                        if (run.Hp > hpBefore)
                            feedback.Heal(stage.gameObject.activeInHierarchy ? playerVisual : topHp.rectTransform,
                                run.Hp - hpBefore);
                    }
                    if (!inCombat)
                        SaveProgress();
                    Refresh();
                    if (map.IsOpen)
                        OpenMap();
                });
            bool foodSlot = kind == ConsumableKind.Food;
            var ink = foodSlot ? FoodColor : PotionColor;
            HudArt.FrameButton(button, ink, HudArt.Bronze);
            var icon = ArtworkAt(button.transform, "Icon", null, 0, 0, 30, 27);
            if (foodSlot)
                foodStack = HudArt.Count(button.transform, "FoodStack", 19, 8, 20);
            else
                HudArt.Glyph(button.transform, "EmptyVial", HudSymbol.Vial, new Color32(175, 160, 142, 118),
                    0, 0, 17);
            var tooltip = PanelAt(button.transform, "ConsumableTooltip", new Color32(30, 24, 25, 255),
                0, -35, 163, 27);
            var tipLabel = Text(tooltip.transform, "Details", "", 12, Foreground, FontStyle.Bold);
            button.gameObject.AddComponent<HoverTooltip>().Initialize(tooltip.gameObject);
            slots.Add((button, tipLabel, icon, kind, i));
        }

        private void Refresh()
        {
            if (draggedCard || (AwaitingDiscard && targetingCard != null))
                ClearTargeting();

            bool active = run.InCombat;
            bool showingEncounter = active || endFeedback > 0;
            battlefield.gameObject.SetActive(!mystery.IsOpen);
            topHp.text = $"{(active ? ctx.Player.Hp : run.Hp)}/{run.MaxHp}";
            credits.text = $"크레딧 {run.Wallet.Credits}";
            deckCount.text = run.Deck.Count.ToString();
            stop.text = $"{run.Chapter}챕터 {database.RegionName(run.Chapter)} · " +
                $"{run.MapProgress.Current.Stop}/{run.MapProgress.Route.Stops} 지점";

            bool shopping = run.Phase == RunPhase.Shop;
            bool resting = run.Phase == RunPhase.Rest;
            stage.gameObject.SetActive(showingEncounter || shopping);
            enemyFormation.gameObject.SetActive(showingEncounter);
            kioskStage.gameObject.SetActive(shopping);
            restStage.gameObject.SetActive(resting);
            if (resting)
            {
                restHeal.interactable = restActionResult == null && run.Hp < run.MaxHp;
                restUpgrade.interactable = restActionResult == null && run.Deck.Any(MapOverlay.CanUpgrade);
                restFeedback.text = restActionResult ?? "휴식 또는 단련 중 하나를 선택하세요.";
            }
            turn.gameObject.SetActive(active);
            foreach (var detail in playerCombatDetails)
                detail.SetActive(active);
            if (shopping)
                playerHp.SetHp(run.Hp, run.MaxHp);
            hand.gameObject.SetActive(active);
            supplies.gameObject.SetActive(active);
            bool stunned = active && ctx.IsPlayerStunned;
            bool focusEndTurn = stunned && !stunNotice.gameObject.activeSelf;
            stunNotice.gameObject.SetActive(stunned);
            bool selectingDiscard = active && AwaitingDiscard;
            discardNotice.transform.parent.gameObject.SetActive(selectingDiscard);
            if (selectingDiscard)
            {
                string instruction = $"버릴 카드를 {ctx.PendingDiscardCount}장 선택하세요";
                if (discardNotice.text != instruction)
                    discardNotice.text = instruction;
            }
            if (!active)
                statuses.Show(null);
            notice.gameObject.SetActive(!showingEncounter && !shopping && !resting);
            roomAction.gameObject.SetActive(!showingEncounter && !shopping && !resting);
            notice.text = string.IsNullOrEmpty(roomMessage) ? "다음 지점을 선택하세요." : roomMessage;
            roomActionLabel.text = run.Phase == RunPhase.Ended ? "로비로" : "지도 열기";

            if (showingEncounter)
            {
                playerHp.SetHp(ctx.Player.Hp, ctx.Player.MaxHp);
                turn.text = $"턴 {ctx.Turn}";
                energy.text = $"{ctx.Energy}/{ctx.Config.EnergyPerTurn + ctx.EquipmentEnergyBonus}";
                RefreshPiles();
                playerHp.SetBlock(ctx.Player.Block);
                if (active)
                    statuses.Show(ctx.Player);
                foreach (var view in enemies)
                {
                    var enemy = view.Enemy;
                    if (enemy.IsDead)
                        AnimateDefeatedEnemy(view);
                    view.Hp.SetHp(enemy.Hp, enemy.MaxHp);
                    view.Hp.SetBlock(enemy.Block);
                    RefreshIntentBadge(view);
                    view.Statuses.Show(enemy);
                }
                RefreshMechanic();
                RefreshHand();
            }

            SyncInteraction();
            if (focusEndTurn && endTurn.interactable)
                endTurn.Select();
            else if (ctx?.Phase == CombatPhase.Defeat && endFeedback == 0)
                roomAction.Select();
        }

        private static Button PileButton(Transform parent, string name, string title, Vector2 anchor, float x,
            Action open, out Text count)
        {
            var button = ButtonAt(parent, name, "", Background, Foreground, x, 31, 110, 49, open);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            HudArt.FrameButton(button, new Color32(37, 31, 31, 255), HudArt.Bronze);
            var back = PanelAt(rect, "StackBack", new Color32(117, 90, 67, 255), -30, 2, 20, 29);
            back.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
            var front = PanelAt(rect, "StackFront", new Color32(213, 182, 133, 255), -26, -1, 19, 25);
            front.rectTransform.localRotation = Quaternion.Euler(0, 0, -4);
            PanelAt(front.transform, "StackInset", new Color32(112, 71, 59, 255), 0, 0, 14, 20);
            HudArt.Glyph(front.transform, "CardStamp", HudSymbol.Gem, HudArt.Gold, 0, 0, 12);
            Label(rect, "PileTitle", title, 12, Foreground, 6, 0, 47, 18, FontStyle.Bold);
            count = HudArt.Count(rect, "PileCount", 39, -9, 22);
            return button;
        }

        private void OpenCardViewer(CardZone zone)
        {
            if (paused || cardViewer.IsOpen || turnPlayback.IsPlaying || targetingCard != null ||
                gear.IsOpen || rewards.IsOpen || shop.IsOpen || mystery.IsOpen || endFeedback > 0 ||
                UiMotion.IsPlayingWithin(root) || (zone != CardZone.Deck && !CanAct))
                return;

            viewerReturnFocus = zone switch
            {
                CardZone.Draw => drawButton,
                CardZone.Discard => discardButton,
                CardZone.Exhaust => exhaustButton,
                _ => deckButton
            };
            var cards = zone switch
            {
                CardZone.Draw => ctx.DrawPile,
                CardZone.Discard => ctx.DiscardPile,
                CardZone.Exhaust => ctx.ExhaustPile,
                _ => (IReadOnlyList<CardInstance>)run.Deck
            };
            ctx?.PushPause("CardViewer");
            cardViewer.Show(zone, cards);
            SyncInteraction();
        }

        private void CloseCardViewer()
        {
            cardViewer.Close(() =>
            {
                ctx?.PopPause("CardViewer");
                if (viewerReturnFocus && viewerReturnFocus.IsInteractable())
                    viewerReturnFocus.Select();
                viewerReturnFocus = null;
            });
            SyncInteraction();
        }

        private void RefreshPiles()
        {
            draw.text = ctx.DrawPile.Count.ToString();
            discard.text = ctx.DiscardPile.Count.ToString();
            exhaust.text = $"소멸 {ctx.ExhaustPile.Count}";
        }

        private void SyncInteraction()
        {
            if (targetingCard != null && (!CanAct || !CanPlay(targetingCard)))
            {
                bool wasDragging = draggedCard;
                ClearTargeting();
                if (wasDragging && run.InCombat)
                    RefreshHand();
            }
            bool blocking = endFeedback > 0 || cardViewer.IsOpen || turnPlayback.IsPlaying || gear.IsOpen ||
                rewards.IsOpen || shop.IsOpen || mystery.IsOpen;
            topBar.interactable = !blocking;
            map.SetInteractive(!blocking);
            battlefield.interactable = !map.IsOpen && !blocking;
            battlefield.blocksRaycasts = battlefield.interactable;
            endTurn.interactable = CanAct && !AwaitingDiscard;
            bool ready = endTurn.interactable && (ctx.IsPlayerStunned || !ctx.Hand.Any(CanPlay));
            endTurnHighlight.enabled = ready;
            ((TacticalCardFrame)endTurn.targetGraphic).SetPalette(
                ready ? new Color32(114, 69, 32, 255) : new Color32(57, 39, 33, 255),
                ready ? HudArt.Gold : HudArt.Bronze);
            RefreshTargets();

            foreach (var slot in slots)
            {
                var carried = run.Consumables.SlotsFor(slot.Kind);
                bool food = slot.Kind == ConsumableKind.Food;
                string kind = food ? "음식" : "물약";
                var item = slot.Index < carried.Count ? carried[slot.Index] : null;
                bool validPhase = item != null && ConsumableSlots.CanUseIn(item, run.Phase);
                bool usable = validPhase && run.Phase != RunPhase.Ended && !blocking &&
                    (run.InCombat ? CanAct && !AwaitingDiscard && !ctx.IsPlayerStunned : !food || run.Hp < run.MaxHp);
                string note = item == null ? "빈 슬롯" : food && run.InCombat ? "전투 후"
                    : food && run.Hp >= run.MaxHp ? "HP 최대" : !validPhase ? "전투용" : "";
                var definition = item as ConsumableDef ?? (item == null ? null : database.FindConsumable(item.Id));
                slot.Icon.sprite = definition ? definition.icon : null;
                slot.Icon.enabled = slot.Icon.sprite != null;
                if (!food)
                    slot.Button.transform.Find("EmptyVial").gameObject.SetActive(item == null);
                else
                {
                    foodStack.text = "x2";
                    foodStack.transform.parent.gameObject.SetActive(carried.Count == 2);
                }
                slot.Button.interactable = usable;
                slot.Label.color = usable ? Foreground : Muted;
                slot.Label.text = item == null
                    ? $"{kind} · {note}"
                    : $"{database.T(item.NameKey)}{(note.Length > 0 ? " · " + note : "")}";
            }
        }

        private void RefreshMechanic()
        {
            var view = ctx.Mechanic.Snapshot();
            var bac = ctx.Mechanic as BacMechanic;
            bool dagger = ctx.Mechanic is DaggerMechanic;
            Color filled = dagger ? (Color)new Color32(250, 54, 92, 255) : Accent;
            for (int i = 0; i < gaugePips.Length; i++)
            {
                gaugePips[i].gameObject.SetActive(bac != null || dagger);
                gaugePips[i].color = i < view.Gauge ? filled : PipColor;
            }

            bool vf = ctx.Mechanic is VfMechanic;
            vfFill.transform.parent.gameObject.SetActive(vf);
            if (vf)
                vfFill.rectTransform.anchorMax = new Vector2((float)view.Gauge / view.GaugeMax, 1);
            if (bac != null)
            {
                string overloaded = bac.OverdrunkThisTurn ? "  |  과음" : "";
                string blocked = bac.DrinkBlockedThisTurn ? "  |  음주 금지"
                    : bac.DrinkBlockedNextTurn ? "  |  다음 턴 음주 금지" : "";
                mechanicLabel.text = $"취기 {view.Gauge}/{view.GaugeMax}{overloaded}{blocked}";
            }
            else
            {
                mechanicLabel.text = ctx.Mechanic switch
                {
                    DaggerMechanic => "부당이득",
                    VfMechanic => $"VF {view.Gauge}/{view.GaugeMax}",
                    _ => ""
                };
            }
        }

        private void EndPlayerTurn()
        {
            if (!InputReady || AwaitingDiscard || draggedCard || targetingCard != null)
                return;

            var enemyActions = enemies.Where(view => !view.Enemy.IsDead && view.Enemy.CurrentIntent != null &&
                    !view.Enemy.CurrentIntent.Cancelled)
                .Select(view => (view.Enemy, view.Visual, view.Enemy.CurrentIntent, Caption: EnemyBeatCaption(view.Enemy.CurrentIntent)))
                .ToArray();
            var oldHand = new HashSet<CardInstance>(ctx.Hand.Where(card => !card.Has(CardKeywords.Retain)));
            var damage = new List<(Combatant Source, Combatant Target, int Amount, int Blocked, int Hp, int Block, bool Bleed)>();
            void Capture(Combatant source, Combatant target, int amount, int blocked) =>
                damage.Add((source, target, amount, blocked, target.Hp, target.Block, IsBleedTick(source, target)));

            ctx.DamageDealt -= OnDamage;
            ctx.DamageDealt += Capture;
            bool resolved;
            try
            {
                resolved = ctx.EndTurn();
            }
            finally
            {
                ctx.DamageDealt -= Capture;
                ctx.DamageDealt += OnDamage;
            }
            if (!resolved)
                return;

            var beats = new Queue<Action>();
            foreach (var action in enemyActions)
            {
                var hits = damage.Where(hit => hit.Source == action.Enemy ||
                    (hit.Source == null && hit.Target == action.Enemy)).ToArray();
                damage.RemoveAll(hit => hits.Contains(hit));
                if (hits.Length == 0 && (action.Enemy.IsDead || action.CurrentIntent.Cancelled))
                    continue;
                beats.Enqueue(() =>
                {
                    impactTier = CombatFeedback.Tier.None;
                    impactCounts.Clear();
                    if (hits.Length == 0 && !action.CurrentIntent.IsAttack)
                        feedback.Pop(action.Visual, action.Caption, Accent);
                    foreach (var hit in hits)
                        PlayHit(hit.Source, hit.Target, hit.Amount, hit.Blocked, hit.Hp, hit.Block, hit.Bleed);
                });
                if (hits.Any(hit => hit.Target == ctx.Player && hit.Hp == 0))
                    break;
            }
            if (damage.Count > 0)
                beats.Enqueue(() =>
                {
                    impactTier = CombatFeedback.Tier.None;
                    impactCounts.Clear();
                    foreach (var hit in damage)
                        PlayHit(hit.Source, hit.Target, hit.Amount, hit.Blocked, hit.Hp, hit.Block, hit.Bleed);
                });
            turnPlayback.Play(beats, Refresh, () =>
            {
                SyncInteraction();
                var selected = EventSystem.current?.currentSelectedGameObject;
                if (CanAct && (ctx.IsPlayerStunned || !selected))
                    endTurn.Select();
            }, !ctx.IsOver);
            AnimateDepartures(oldHand);
            SyncInteraction();
        }

        private void PlayHit(Combatant source, Combatant target, int amount, int blocked, int hp, int block, bool bleed)
        {
            ShowDamage(source, target, amount, blocked, bleed, hp == 0);
            if (target == ctx.Player)
            {
                playerHp.SetHp(hp, target.MaxHp);
                playerHp.SetBlock(block);
                topHp.text = $"{hp}/{run.MaxHp}";
                return;
            }
            var view = enemies.FirstOrDefault(enemy => enemy.Enemy == target);
            if (view == null)
                return;
            view.Hp.SetHp(hp, target.MaxHp);
            view.Hp.SetBlock(block);
        }

        private void ClickCard(CardInstance card)
        {
            if (!InputReady || draggedCard)
                return;

            if (AwaitingDiscard)
            {
                ctx.TryDiscardFromHand(card);
                // Refresh also reconciles a timed card that expired just before the selection.
                Refresh();
                return;
            }
            if (!CanPlay(card))
                return;

            ClearTargeting();
            if (card.Def.Target == TargetMode.Enemy && ctx.Enemies.Count(enemy => !enemy.IsDead) > 1)
            {
                targetingCard = card;
                RefreshTargets();
                return;
            }

            PlayCard(card, card.Def.Target == TargetMode.Enemy ? FirstLivingEnemy : null);
        }

        private void PlayCard(CardInstance card, EnemyCombatant target)
        {
            ClearTargeting();
            if (InputReady && !AwaitingDiscard && (card.Def.Target != TargetMode.Enemy || target != null) &&
                ctx.CanPlay(card, target) == PlayFail.None)
            {
                feedbackCard = card;
                try
                {
                    if (ResolveCombatAction(() => ctx.TryPlay(card, target)))
                    {
                        if ((card.Def.Id == "eva_binding_light" || card.Def.Id == "eva_binding_light_plus") && target != null)
                            feedback.Bind(VisualFor(target));
                    }
                }
                finally
                {
                    feedbackCard = null;
                }
            }
            Refresh();
        }

        private bool ResolvePotion(int index)
        {
            bool Drink() => run.Consumables.TryUsePotion(index, run, ctx, FirstLivingEnemy, out _);
            return run.InCombat ? !AwaitingDiscard && ResolveCombatAction(Drink) : Drink();
        }

        private bool ResolveCombatAction(Func<bool> resolve)
        {
            impactTier = CombatFeedback.Tier.None;
            impactCounts.Clear();
            var before = new List<(Combatant Actor, int Weak, int Block, bool Cancelled)>
            {
                (ctx.Player, ctx.Player.StacksOf(StatusIds.Weak), ctx.Player.Block, false)
            };
            foreach (var enemy in ctx.Enemies)
                before.Add((enemy, enemy.StacksOf(StatusIds.Weak), enemy.Block, enemy.CurrentIntent?.Cancelled == true));

            var daggers = ctx.Mechanic as DaggerMechanic;
            int hpBefore = ctx.Player.Hp;
            int buffBefore = PlayerBuffStacks();
            int passiveBefore = daggers?.PassiveStacks ?? 0;
            int bonusBiyakBefore = daggers?.FreeBiyakThisCombat ?? 0;
            if (!resolve())
                return false;

            int healed = ctx.Player.Hp - hpBefore;
            if (healed > 0)
                feedback.Heal(playerVisual, healed);
            if (PlayerBuffStacks() > buffBefore)
                feedback.Buff(playerVisual, "강화");
            if (daggers != null)
            {
                int bonusBiyak = daggers.FreeBiyakThisCombat - bonusBiyakBefore;
                if (bonusBiyak > 0)
                {
                    feedback.Buff(playerVisual, $"비약 +{bonusBiyak}");
                    feedback.Ember(playerVisual);
                }
                else if (feedbackCard?.Def is CardDef { weaponSkillSlot: true } && daggers.PassiveStacks > passiveBefore)
                    feedback.Buff(playerVisual, $"스택 +{daggers.PassiveStacks - passiveBefore}");
            }

            foreach (var state in before)
            {
                if (state.Actor.IsDead)
                    continue;
                var visual = VisualFor(state.Actor);
                if (state.Actor.StacksOf(StatusIds.Weak) > state.Weak)
                    feedback.Pop(visual, "약화!", new Color32(241, 196, 105, 255));
                if (!state.Cancelled && state.Actor is EnemyCombatant enemy && enemy.CurrentIntent?.Cancelled == true)
                    feedback.Pop(visual, "무효!", new Color32(192, 172, 255, 255));
                if (state.Actor.Block > state.Block)
                {
                    int gained = state.Actor.Block - state.Block;
                    if (state.Actor == ctx.Player)
                    {
                        feedback.Impact(CombatFeedback.Tier.Small, impactTier);
                        playerHp.SetBlock(ctx.Player.Block);
                        feedback.Block(visual, playerHp.BlockBadge, gained);
                    }
                    else
                        feedback.Pop(visual, $"방어 {gained}", new Color32(128, 215, 255, 255));
                }
            }
            return true;
        }

        private int PlayerBuffStacks() => ctx.Player.StacksOf(StatusIds.Strength) +
            ctx.Player.StacksOf(StatusIds.StrengthThisTurn) + ctx.Player.StacksOf(StatusIds.Dexterity);

        private void AnimateDefeatedEnemy(EnemyView view)
        {
            if (view.DefeatStarted)
                return;
            view.DefeatStarted = true;
            feedback.Defeat(view.Group);
        }

        private static bool IsBleedTick(Combatant source, Combatant target) =>
            source == null && target.HasStatus(StatusIds.Bleed);

        private void OnDamage(Combatant source, Combatant target, int damage, int blocked) =>
            ShowDamage(source, target, damage, blocked, IsBleedTick(source, target), target.IsDead);

        private void ShowDamage(Combatant source, Combatant target, int damage, int blocked, bool bleed, bool defeated)
        {
            if (defeated && target is EnemyCombatant enemy)
            {
                var view = enemies.Find(candidate => candidate.Enemy == enemy);
                if (view != null)
                    AnimateDefeatedEnemy(view);
            }
            var visual = VisualFor(target);
            if (!visual)
                return;
            if (bleed)
            {
                feedback.Bleed(visual, damage);
                return;
            }

            var card = source == ctx.Player ? ctx.Resolving ?? feedbackCard : null;
            var style = ImpactStyle(card);
            int total = damage + blocked;
            var tier = total >= 16 || card?.Def.Rarity == CardRarity.Ultimate ||
                style == CombatFeedback.Style.LiShockwave ? CombatFeedback.Tier.Large
                : total >= 5 ? CombatFeedback.Tier.Medium : CombatFeedback.Tier.Small;

            var sourceVisual = VisualFor(source);
            if (impactCounts.Count == 0 && style == CombatFeedback.Style.LiSplash)
                feedback.SplashWave(sourceVisual, enemies.Where(view => view.Enemy == target || !view.Enemy.IsDead)
                    .Select(view => view.Visual));

            feedback.Impact(tier, impactTier);
            if (tier > impactTier)
                impactTier = tier;
            impactCounts.TryGetValue(visual, out int repeat);
            impactCounts[visual] = repeat + 1;
            feedback.Hit(sourceVisual, visual, damage, blocked, tier, style, repeat);
        }

        private CombatFeedback.Style ImpactStyle(CardInstance card)
        {
            if (card == null)
                return CombatFeedback.Style.Impact;

            return card.Def.Id switch
            {
                CharacterDef.LiHoyeongakId or CharacterDef.LiHoyeongak2Id or CharacterDef.LiHoyeongak3Id or
                    CharacterDef.LiOverdrunkTokenId => CombatFeedback.Style.LiSlashes,
                CharacterDef.LiBoozeSplashId => CombatFeedback.Style.LiSplash,
                "li_ultimate" or "li_weapon_d" or "li_weapon_d_iron" or "li_weapon_d_meteor" or "li_weapon_d_legend"
                    => CombatFeedback.Style.LiShockwave,
                CharacterDef.ShoichiPyoriId or CharacterDef.ShoichiQ2Id => CombatFeedback.Style.ShoichiDagger,
                CharacterDef.ShoichiBiyakId or "shoichi_ultimate" => CombatFeedback.Style.ShoichiCross,
                "eva_ultimate" => CombatFeedback.Style.EvaBeam,
                _ => run.Hero switch
                {
                    CharacterTag.Shoichi => card.Def.Target == TargetMode.AllEnemies
                        ? CombatFeedback.Style.ShoichiCross : CombatFeedback.Style.ShoichiDagger,
                    CharacterTag.Eva => CombatFeedback.Style.EvaBolt,
                    _ => CombatFeedback.Style.Impact
                }
            };
        }

        private RectTransform VisualFor(Combatant actor) => actor == ctx.Player
            ? playerVisual : enemies.Find(view => view.Enemy == actor)?.Visual;

        private void BeginDrag(CardInstance card, RectTransform cardRect, PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || draggedCard || !InputReady || AwaitingDiscard || !CanPlay(card))
                return;

            ClearTargeting();
            data.eligibleForClick = false;
            targetingCard = card;
            draggedCard = cardRect;
            cardRect.GetComponent<CombatCardDrag>().SetDragging(true);
            dragPointerId = data.pointerId;
            dragSiblingIndex = cardRect.GetSiblingIndex();
            dragHome = cardRect.anchoredPosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(handCards,
                data.pressPosition, data.pressEventCamera, out dragStart);
            cardRect.GetComponent<Image>().raycastTarget = false;
            cardRect.SetAsLastSibling();
            if (card.Def.Target == TargetMode.Enemy)
            {
                cardRect.anchoredPosition += Vector2.up * 12f;
                targetingLine.gameObject.SetActive(true);
            }
            MoveDrag(data);
        }

        private void MoveDrag(PointerEventData data)
        {
            if (!draggedCard || data.pointerId != dragPointerId)
                return;

            if (targetingCard.Def.Target != TargetMode.Enemy)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(handCards,
                    data.position, data.pressEventCamera, out var pointer);
                draggedCard.anchoredPosition = dragHome + pointer - dragStart;
                return;
            }

            hoveredEnemy = EnemyUnderPointer(data);
            RefreshTargets();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(targetingLine,
                data.position, data.pressEventCamera, out var tip);
            Vector2 start = targetingLine.InverseTransformPoint(
                draggedCard.TransformPoint(new Vector3(0, draggedCard.rect.yMax * 0.72f, 0)));

            float dist = Vector2.Distance(start, tip);
            float arch = Mathf.Clamp(dist * 0.56f, 84f, 230f);
            Vector2 p1 = start + new Vector2((tip.x - start.x) * 0.14f, arch);
            Vector2 p2 = Vector2.Lerp(start, tip, 0.64f) + new Vector2(0, arch * 0.42f);
            Color tint = hoveredEnemy != null
                ? new Color32(255, 76, 68, 255)
                : new Color32(246, 248, 255, 238);

            for (int i = 0; i < TargetingNodes; i++)
            {
                float t = (i + 0.5f) / (TargetingNodes + 0.6f);
                Vector2 pos = CubicBezier(start, p1, p2, tip, t);
                Vector2 tangent = CubicBezierTangent(start, p1, p2, tip, t);
                float scale = Mathf.Lerp(0.42f, 0.96f, t);
                var seg = targetingSegments[i];
                seg.gameObject.SetActive(dist > 14f);
                seg.anchoredPosition = pos;
                seg.localScale = new Vector3(scale, scale, 1f);
                seg.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                targetingImages[i].color = tint;
            }

            Vector2 headDir = CubicBezierTangent(start, p1, p2, tip, 0.985f);
            if (headDir.sqrMagnitude < 0.001f)
                headDir = (tip - start).sqrMagnitude > 0.001f ? (tip - start).normalized : Vector2.up;
            var headRect = targetingSegments[TargetingNodes];
            headRect.anchoredPosition = tip;
            headRect.localScale = hoveredEnemy != null ? Vector3.one * 1.12f : Vector3.one;
            headRect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(headDir.y, headDir.x) * Mathf.Rad2Deg);
            targetingImages[TargetingNodes].color = tint;
        }

        private static Vector2 CubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        private static Vector2 CubicBezierTangent(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
        }

        private static void EnsureTargetingSprites()
        {
            if (targetingNodeSprite && targetingHeadSprite)
                return;

            targetingNodeSprite = BuildArrowSprite(48, (px, py) =>
            {
                // Tapered chevron / block segment pointing +X, with dark outline
                float x = px * 2f - 1f;
                float y = Mathf.Abs(py * 2f - 1f);
                float tipEdge = 0.78f - y * 0.58f;
                float backEdge = -0.35f - y * 0.35f;
                float halfH = Mathf.Lerp(0.46f, 0.54f, (x + 1f) * 0.5f);
                bool inside = x <= tipEdge && x >= backEdge && y <= halfH;
                bool core = x <= tipEdge - 0.14f && x >= backEdge + 0.12f && y <= halfH - 0.13f;
                return (inside, core);
            });

            targetingHeadSprite = BuildArrowSprite(64, (px, py) =>
            {
                // Bold StS-style winged arrowhead pointing +X, with dark outline
                float x = px * 2f - 1f;
                float y = Mathf.Abs(py * 2f - 1f);
                float outerEdge = 0.88f - y * 1.48f;
                float innerNotch = -0.20f - y * 0.52f;
                bool inside = x <= outerEdge && x >= innerNotch && y <= 0.82f;
                bool core = x <= outerEdge - 0.16f && x >= innerNotch + 0.13f && y <= 0.66f;
                return (inside, core);
            });
        }

        private static Sprite BuildArrowSprite(int size, Func<float, float, (bool inside, bool core)> shape)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var (inside, core) = shape((x + 0.5f) / size, (y + 0.5f) / size);
                    if (!inside)
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    else if (core)
                        pixels[y * size + x] = new Color32(255, 255, 255, 255);
                    else
                        pixels[y * size + x] = new Color32(14, 18, 28, 245);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void EndDrag(PointerEventData data)
        {
            if (!draggedCard || data.pointerId != dragPointerId)
                return;

            var card = targetingCard;
            if (card.Def.Target == TargetMode.Enemy)
            {
                PlayCard(card, EnemyUnderPointer(data));
                return;
            }

            var hit = data.pointerCurrentRaycast.gameObject;
            if (hit && hit.transform.IsChildOf(stage) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(hand, data.position,
                    data.pressEventCamera, out var point) && point.y > hand.rect.yMax)
                PlayCard(card, null);
            else
            {
                ClearTargeting();
                RefreshHand();
            }
        }

        private EnemyCombatant EnemyUnderPointer(PointerEventData data)
        {
            var target = data.pointerCurrentRaycast.gameObject;
            return target ? enemies.FirstOrDefault(view => !view.Enemy.IsDead &&
                target.transform.IsChildOf(view.Root))?.Enemy : null;
        }

        private void ClearTargeting()
        {
            if (draggedCard)
            {
                draggedCard.anchoredPosition = dragHome;
                draggedCard.SetSiblingIndex(dragSiblingIndex);
                draggedCard.GetComponent<Image>().raycastTarget = true;
                draggedCard.GetComponent<CombatCardDrag>().SetDragging(false);
            }
            draggedCard = null;
            targetingCard = null;
            hoveredEnemy = null;
            targetingLine.gameObject.SetActive(false);
            RefreshTargets();
        }

        private void RefreshTargets()
        {
            bool pickingEnemy = !AwaitingDiscard && targetingCard?.Def.Target == TargetMode.Enemy;
            foreach (var view in enemies)
            {
                bool eligible = pickingEnemy && !view.Enemy.IsDead &&
                    ctx.CanPlay(targetingCard, view.Enemy) == PlayFail.None;
                view.Hitbox.raycastTarget = eligible;
                view.Highlight.color = !eligible ? Color.clear : view.Enemy == hoveredEnemy
                    ? new Color32(255, 197, 91, 145)
                    : new Color32(255, 197, 91, 68);
            }
        }

        private void AnimateDepartures(HashSet<CardInstance> departingAtEndTurn = null)
        {
            float delay = 0;
            foreach (var pair in handViews.ToArray())
            {
                var card = pair.Key;
                var previous = pair.Value;
                if (ctx.Hand.Contains(card) && departingAtEndTurn?.Contains(card) != true)
                    continue;

                bool exhausted = ctx.ExhaustPile.Contains(card) ||
                    (departingAtEndTurn?.Contains(card) == true && (card.IsToken || card.Has(CardKeywords.Ethereal)));
                if (exhausted || ctx.DiscardPile.Contains(card) || departingAtEndTurn?.Contains(card) == true)
                {
                    var destination = (RectTransform)(exhausted ? exhaustButton : discardButton).transform;
                    CardFlight.Depart(flightLayer, previous.Visual, destination, delay);
                    delay += 0.028f;
                }
                previous.gameObject.SetActive(false);
                Object.Destroy(previous.gameObject);
                handViews.Remove(card);
            }
        }

        private void SetCardTooltip(CombatCardDrag card, string keywords, string description, bool hovered)
        {
            if (!hovered)
            {
                if (tooltipOwner == card)
                    HideCardTooltip();
                return;
            }
            if (!InputReady || draggedCard || targetingCard != null)
                return;

            var terms = CardKeywordHints(keywords, description).Take(4).ToArray();
            HideCardTooltip();
            if (terms.Length == 0)
                return;

            float width = Mathf.Min(268, root.rect.width - 16);
            var panel = PanelAt(root, "CardKeywordTooltip", new Color32(22, 24, 32, 245), 0, 0, width, 1);
            cardTooltip = panel.rectTransform;
            tooltipOwner = card;
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(159, 123, 79, 255);
            outline.effectDistance = new Vector2(1, -1);
            var rows = new List<(RectTransform Rect, float Offset)>();
            float y = 8;
            for (int i = 0; i < terms.Length; i++)
            {
                var term = terms[i];
                var title = Label(cardTooltip, "KeywordTitle", term.Term, 14, term.Ink,
                    0, 0, width - 22, 18, FontStyle.Bold, TextAnchor.MiddleLeft);
                FitCardText(title, 14, 14);
                rows.Add((title.rectTransform, y + 9));
                y += 18;
                var explanation = Label(cardTooltip, "KeywordExplanation", term.Explanation, 12, Foreground,
                    0, 0, width - 22, 48, FontStyle.Normal, TextAnchor.UpperLeft);
                FitCardText(explanation, 12, 12);
                float bodyHeight = Mathf.Max(16, Mathf.Ceil(explanation.preferredHeight * .5f) + 3);
                explanation.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight * 2);
                rows.Add((explanation.rectTransform, y + bodyHeight / 2));
                y += bodyHeight + 4;
                if (i < terms.Length - 1)
                {
                    var rule = PanelAt(cardTooltip, "KeywordRule", new Color32(114, 88, 61, 160),
                        0, 0, width - 22, .7f);
                    rows.Add((rule.rectTransform, y));
                    y += 6;
                }
            }
            float height = y + 4;
            cardTooltip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            foreach (var row in rows)
                row.Rect.anchoredPosition = Vector2.up * (height / 2 - row.Offset);

            UpdateCardTooltip();
        }

        private void UpdateCardTooltip()
        {
            if (!cardTooltip)
                return;
            if (!InputReady || draggedCard || targetingCard != null || !tooltipOwner ||
                !tooltipOwner.gameObject.activeInHierarchy)
            {
                HideCardTooltip();
                return;
            }

            var face = tooltipOwner.Visual;
            face.GetWorldCorners(tooltipCorners);
            Vector2 center = root.InverseTransformPoint(face.position);
            float top = float.MinValue;
            foreach (var point in tooltipCorners)
                top = Mathf.Max(top, root.InverseTransformPoint(point).y);
            if (AwaitingDiscard)
            {
                var prompt = (RectTransform)discardNotice.transform.parent;
                prompt.GetWorldCorners(tooltipCorners);
                top = Mathf.Max(top, root.InverseTransformPoint(tooltipCorners[1]).y);
            }
            var bounds = root.rect;
            const float margin = 8;
            float halfWidth = cardTooltip.rect.width / 2;
            float halfHeight = cardTooltip.rect.height / 2;
            cardTooltip.anchoredPosition = new Vector2(
                Mathf.Clamp(center.x, bounds.xMin + halfWidth + margin, bounds.xMax - halfWidth - margin),
                Mathf.Clamp(top + halfHeight + 10, bounds.yMin + halfHeight + margin,
                    bounds.yMax - halfHeight - margin));
        }

        private void HideCardTooltip()
        {
            tooltipOwner = null;
            if (!cardTooltip)
                return;
            cardTooltip.gameObject.SetActive(false);
            Object.Destroy(cardTooltip.gameObject);
            cardTooltip = null;
        }

        private void RefreshHand()
        {
            HideCardTooltip();
            var selected = EventSystem.current?.currentSelectedGameObject;
            bool hadCardFocus = handCards && selected && selected.transform.IsChildOf(handCards);
            AnimateDepartures();
            var previousViews = new Dictionary<CardInstance, CombatCardDrag>(handViews);
            if (handCards)
            {
                handCards.gameObject.SetActive(false);
                Object.Destroy(handCards.gameObject);
            }
            timers.Clear();
            handViews.Clear();
            handCards = Panel(hand, "Cards", Color.clear).rectTransform;
            float spacing = Mathf.Min(103, 638f / Mathf.Max(1, ctx.Hand.Count));
            float width = spacing + 8;
            const float height = 146;
            Vector2 pileOrigin = handCards.InverseTransformPoint(drawButton.transform.position);
            Button firstPlayable = null;
            Button restoreFocus = null;
            int newCards = 0;

            for (int i = 0; i < ctx.Hand.Count; i++)
            {
                var card = ctx.Hand[i];
                bool selectable = AwaitingDiscard || CanPlay(card);
                float offset = i - (ctx.Hand.Count - 1) * 0.5f;
                float fan = ctx.Hand.Count > 1 ? offset * 2 / (ctx.Hand.Count - 1) : 0;
                Vector2 slot = new Vector2(offset * spacing, -8 * fan * fan);
                Quaternion angle = Quaternion.Euler(0, 0, -3.4f * fan);
                var pointerSurface = PanelAt(handCards, $"Card_{card.Uid}", Color.clear, slot.x, slot.y, width, height);
                pointerSurface.raycastTarget = true;
                pointerSurface.canvasRenderer.cullTransparentMesh = false;
                var button = pointerSurface.gameObject.AddComponent<Button>();
                var hitbox = pointerSurface.rectTransform;
                var drag = hitbox.gameObject.AddComponent<CombatCardDrag>();
                drag.RaiseOnHover = !AwaitingDiscard;
                drag.Begin = data => BeginDrag(card, hitbox, data);
                drag.Move = MoveDrag;
                drag.End = EndDrag;

                var definition = card.Def as CardDef ?? database.FindCard(card.Def.Id);
                string name = GearOverlay.CardName(database, card);
                if (definition && definition.weaponSkillSlot)
                    name = $"D · {name}";
                var keywords = new List<string>(3);
                if (card.Has(CardKeywords.Exhaust))
                    keywords.Add("소멸");
                if (card.IsToken)
                    keywords.Add("토큰");
                if (card.Def.Target == TargetMode.AllEnemies)
                    keywords.Add("모든 적");

                bool timed = card.Timer != null;
                var hit = timed ? card.Def.Effects.OfType<DealDamageEffect>().FirstOrDefault() : null;
                string desc = definition ? database.T(definition.descriptionKey) : "";
                if (timed && card.Def.Id == CharacterDef.ShoichiBiyakId)
                    desc = "시간에 따라 피해 감소\n부당이득 +1";
                else if (ctx.Mechanic is BacMechanic bac)
                {
                    var next = card.Def.Effects.OfType<DrunkenChainEffect>().FirstOrDefault();
                    if (next != null || card.Def.Id == CharacterDef.LiHoyeongak3Id)
                    {
                        var chainHit = card.Def.Effects.OfType<DealDamageEffect>().FirstOrDefault();
                        if (chainHit != null)
                            desc = PreviewChain(card, bac, chainHit, next);
                    }
                }
                string keywordLine = CardKeywordLine(card.Def, string.Join(" · ", keywords));
                var face = CardWidget(hitbox, "Face", card.Def, definition ? definition.art : null, name, desc,
                    card.Cost, width, height, keywordLine, timed, card.Upgraded);
                drag.HoverChanged = over => SetCardTooltip(drag, keywordLine, desc, over);
                var colors = button.colors;
                colors.fadeDuration = 0;
                colors.selectedColor = new Color32(251, 231, 172, 255);
                colors.highlightedColor = Color.white;
                colors.disabledColor = Color.white;
                button.colors = colors;
                button.targetGraphic = face.GetComponent<TacticalCardFrame>();
                button.onClick.AddListener(() => ClickCard(card));
                button.interactable = selectable;
                previousViews.TryGetValue(card, out var previous);
                var previousRect = previous ? (RectTransform)previous.transform : null;
                Vector2 start = previousRect ? previousRect.anchoredPosition : pileOrigin;
                Quaternion initialAngle = previousRect ? previousRect.localRotation : Quaternion.Euler(0, 0, -18);
                float size = previousRect ? previousRect.localScale.x : 0.36f;
                drag.Configure(button, face, start, slot, initialAngle, angle, size,
                    previous ? 0 : newCards++ * 0.035f, !previous);
                handViews.Add(card, drag);
                if (selectable && !firstPlayable)
                    firstPlayable = button;
                if (selectable && previous && selected == previous.gameObject)
                    restoreFocus = button;

                if (timed)
                {
                    var (fill, caption) = CardCountdown(face, width, height, card.Timer.Duration);
                    timers.Add((card, button, fill, caption, hit));
                }
                if (card.Sealed)
                {
                    var seal = PanelAt(face, "SealedOverlay", new Color32(102, 36, 46, 245), 0, -17, width - 4, 27);
                    Label(seal.transform, "Seal", "봉인", 16, Foreground, 0, 0, width - 8, 26, FontStyle.Bold);
                }
                if (!selectable)
                    DimCard(face);
            }

            RefreshTimers();
            if (hadCardFocus && CanAct)
                (restoreFocus ?? firstPlayable ?? endTurn).Select();
        }

        private string PreviewChain(CardInstance card, BacMechanic bac, DealDamageEffect hit, DrunkenChainEffect next)
        {
            bool spendsBac = !card.InheritedDrunken && card.Has(CardKeywords.Drunken) && bac.Bac > 0;
            bool empowered = card.InheritedDrunken || spendsBac;
            int amount = hit.Amount + card.TempDamageBonus + (empowered ? bac.DrunkenBonusDamage : 0);
            int hits = Math.Max(hit.Hits, empowered ? BacMechanic.DrunkenHits : 1);
            int damage = ctx.CalculateAttackDamage(ctx.Player, FirstLivingEnemy, amount, null);
            string preview = hits > 1 ? $"피해 {damage} × {hits}" : $"피해 {damage}";
            if (empowered)
                preview += card.InheritedDrunken ? "\n취기 강화 계승" : "\n취기 1 소모";
            var nextCard = next != null ? database.FindCard(next.NextCardId) : null;
            if (nextCard)
                preview += $"\n{database.T(nextCard.nameKey)} 생성";
            return preview;
        }

        private void RefreshTimers()
        {
            foreach (var timer in timers)
            {
                bool inHand = ctx.Hand.Contains(timer.Card);
                timer.Button.gameObject.SetActive(inHand);
                if (!inHand)
                    continue;
                var state = timer.Card.Timer;
                timer.Fill.anchorMax = new Vector2((float)state.Fraction(ctx.Now), 1);
                string caption = $"{state.Remaining(ctx.Now):0.0}초";
                if (timer.Hit != null && ctx.Mechanic is DaggerMechanic daggers)
                {
                    // Apply decay at the same step as Core, after Strength and equipment and before target modifiers.
                    int bonus = ctx.Player.StacksOf(StatusIds.Strength) + ctx.Player.StacksOf(StatusIds.StrengthThisTurn)
                        + ctx.EquipmentDamageBonus;
                    int raw = timer.Hit.Amount + timer.Card.TempDamageBonus + bonus;
                    int decayed = Mathf.Max(0, (int)Math.Floor(raw * daggers.CurrentMultiplier(timer.Card, ctx) + 1e-9));
                    int lowest = int.MaxValue;
                    int highest = 0;
                    foreach (var enemy in ctx.Enemies)
                    {
                        if (enemy.IsDead)
                            continue;
                        int damage = ctx.CalculateAttackDamage(ctx.Player, enemy, decayed - bonus, null);
                        lowest = Mathf.Min(lowest, damage);
                        highest = Mathf.Max(highest, damage);
                    }
                    caption += lowest < highest ? $" · 광역 {lowest}–{highest}" : $" · 광역 {highest}";
                }
                if (timer.Label.text != caption)
                    timer.Label.text = caption;
            }
        }


        private void RefreshIntentBadge(EnemyView view)
        {
            var enemy = view.Enemy;
            var next = enemy.CurrentIntent;
            var kind = next == null || next.Cancelled ? IntentKind.Unknown : next.Kind;
            Color ink = kind switch
            {
                IntentKind.Charge => new Color32(255, 211, 126, 255),
                IntentKind.HeavyStunAttack => new Color32(255, 134, 149, 255),
                IntentKind.Attack or IntentKind.AttackDefend => new Color32(255, 180, 134, 255),
                IntentKind.Defend => new Color32(145, 211, 250, 255),
                IntentKind.Buff or IntentKind.PackBuff => new Color32(175, 235, 208, 255),
                IntentKind.Debuff => new Color32(211, 184, 248, 255),
                _ => Muted
            };
            var background = new Color32(30, 24, 27, 255);
            var slam = view.Slam;
            int slamDamage = kind == IntentKind.Charge && slam != null
                ? ctx.CalculateAttackDamage(enemy, ctx.Player, slam.damage, null) : -1;
            bool bleed = next?.InflictsStatus == true && !next.Cancelled && next.StatusId == StatusIds.Bleed;
            int remaining = enemy.ChargeBreakRemaining;
            string hit = next?.IsAttack == true && !next.Cancelled ? ctx.PreviewIntentDamage(enemy).ToString() : "";
            if (next?.Hits > 1 && hit.Length > 0)
                hit += $" × {next.Hits}";

            view.IntentBadge.gameObject.SetActive(!enemy.IsDead);
            view.IntentBadge.color = background;
            view.IntentIcon.Show(kind, ink);
            view.IntentIconDisc.color = Color.Lerp(background, ink, 0.24f);
            view.Intent.text = kind switch
            {
                IntentKind.Attack or IntentKind.HeavyStunAttack => hit,
                IntentKind.AttackDefend => $"{hit} / {next.Block}",
                IntentKind.Defend => next.Block.ToString(),
                IntentKind.Charge when slamDamage >= 0 => slamDamage.ToString(),
                _ => ""
            };
            view.Intent.color = ink;
            view.Intent.rectTransform.anchoredPosition = new Vector2(bleed ? 18 : 9, 0);
            view.IntentIconDisc.rectTransform.anchoredPosition = new Vector2(
                view.Intent.text.Length == 0 ? 0 : -23, 0);
            view.IntentBadge.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, view.Intent.text.Length == 0 ? 30 : 74);
            view.BleedIcon.gameObject.SetActive(bleed);
            view.ChargeThreshold.transform.parent.gameObject.SetActive(kind == IntentKind.Charge && remaining > 0);
            view.ChargeThreshold.text = remaining.ToString();
            view.IntentTooltip.text = IntentExplanation(enemy, next, slamDamage);
        }

        private string IntentExplanation(EnemyCombatant enemy, Intent next, int slamDamage)
        {
            if (next == null)
                return "예고된 행동이 없습니다.";
            if (next.Cancelled)
                return next.IsInterruptible ? "강타가 차단되었습니다." : "이 적의 행동이 취소되었습니다.";
            if (next.IsAttack)
            {
                int damage = ctx.PreviewIntentDamage(enemy);
                string hit = next.Hits == 1 ? $"{damage}의 피해를 입힙니다."
                    : $"한 번에 {damage}의 피해를 {next.Hits}회 입힙니다.";
                if (next.Kind == IntentKind.AttackDefend)
                    hit += $" 방어도 {next.Block}을 얻습니다.";
                if (!next.InflictsStatus)
                    return hit;
                string status = $" {StatusName(next.StatusId)} {next.StatusStacks}을 부여합니다.";
                if (next.StatusId == StatusIds.Bleed)
                    status += "\n출혈: 턴 시작 시 방어도를 무시하고 수치만큼 피해를 입은 뒤 1 감소합니다.";
                else if (next.StatusId == StatusIds.Stun)
                    status += "\n기절: 카드와 물약을 사용할 수 없습니다.";
                return hit + status;
            }
            if (next.Kind == IntentKind.Charge)
            {
                string preparation = slamDamage < 0 ? "다음 턴의 강타를 준비합니다."
                    : $"다음 턴 강타로 피해를 {slamDamage} 입히고 기절을 부여할 예정입니다.";
                if (next.Block > 0)
                    preparation += $" 이번 턴 방어도 {next.Block}을 얻습니다.";
                string interrupt = enemy.ChargeBreakRemaining > 0
                    ? $"기절시키거나 체력에 피해 {enemy.ChargeBreakRemaining}을 더 주면 차단됩니다."
                    : "기절시키면 차단됩니다.";
                return preparation + "\n" + interrupt;
            }
            return next.Kind switch
            {
                IntentKind.Defend => $"이 적은 방어도 {next.Block}을 얻습니다.",
                IntentKind.PackBuff => $"모든 살아 있는 적에게 {StatusName(next.StatusId)} {next.StatusStacks}을 부여합니다.",
                IntentKind.Buff => $"이 적은 {StatusName(next.StatusId)} {next.StatusStacks}을 얻습니다.",
                IntentKind.Debuff => $"플레이어에게 {StatusName(next.StatusId)} {next.StatusStacks}을 부여합니다.",
                _ => "행동을 알 수 없습니다."
            };
        }

        private static string EnemyBeatCaption(Intent next) => next?.Kind switch
        {
            IntentKind.Charge => "강타 준비",
            IntentKind.Defend => $"방어 +{next.Block}",
            IntentKind.PackBuff => "무리 강화",
            IntentKind.Buff => "강화",
            IntentKind.Debuff => "약화",
            _ => ""
        };

        private string StatusName(string id) => id switch
        {
            StatusIds.Strength => "힘",
            StatusIds.StrengthThisTurn => "이번 턴 힘",
            StatusIds.Dexterity => "민첩",
            StatusIds.Weak => "약화",
            StatusIds.Vulnerable => "취약",
            StatusIds.Bleed => LocalizedStatus("status.bleed.name", "출혈"),
            StatusIds.Stun => LocalizedStatus("status.stun.name", "기절"),
            _ => id
        };

        private string LocalizedStatus(string key, string fallback)
        {
            string label = database.T(key);
            return string.IsNullOrEmpty(label) || label == key ? fallback : label;
        }

        private sealed class EnemyView
        {
            public EnemyCombatant Enemy;
            public RectTransform Root;
            public RectTransform Visual;
            public Image Hitbox;
            public Image Highlight;
            public UiKit.HealthBar Hp;
            public Image IntentBadge;
            public Text Intent;
            public IntentGlyph IntentIcon;
            public Image IntentIconDisc;
            public HudGlyph BleedIcon;
            public Text ChargeThreshold;
            public Text IntentTooltip;
            public IntentEntry Slam;
            public ActorStatusRow Statuses;
            public CanvasGroup Group;
            public bool DefeatStarted;
        }

        private static UiKit.HealthBar PlaceHpBar(Transform parent, string name, float x, float y, float width)
        {
            var bar = HpBar(parent, name, 0, 1);
            Center(bar.Root, x, y, width, 18);
            bar.Root.GetComponentInChildren<Text>().fontSize = 12;
            return bar;
        }
    }

    internal sealed class CombatPointerClick : MonoBehaviour, IPointerClickHandler
    {
        public Action Click;

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                Click();
        }
    }

    internal sealed class HoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private GameObject tooltip;
        private bool raiseOwner;
        private RectTransform anchor;

        public void Initialize(GameObject content, bool raiseOwner = false, RectTransform anchor = null)
        {
            this.raiseOwner = raiseOwner;
            this.anchor = anchor;
            tooltip = content;
            tooltip.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (raiseOwner)
                transform.SetAsLastSibling();
            if (anchor)
            {
                var rect = (RectTransform)tooltip.transform;
                var parent = (RectTransform)rect.parent;
                Vector2 position = parent.InverseTransformPoint(anchor.position);
                float padding = rect.rect.width / 2 + 12;
                position.x = Mathf.Clamp(position.x, parent.rect.xMin + padding, parent.rect.xMax - padding);
                rect.anchoredPosition = position + new Vector2(0, 83);
                rect.SetAsLastSibling();
            }
            tooltip.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData) => tooltip.SetActive(false);

        private void OnDisable()
        {
            if (tooltip)
                tooltip.SetActive(false);
        }
    }

    internal sealed class CombatCardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public Action<PointerEventData> Begin;
        public Action<PointerEventData> Move;
        public Action<PointerEventData> End;
        public Action<bool> HoverChanged;
        public bool RaiseOnHover { get; set; } = true;

        public RectTransform Visual { get; private set; }
        private Button button;
        private RectTransform slot;
        private Image hitbox;
        private bool hovered, dragging, drawing;
        private Vector2 from, to;
        private Quaternion initialAngle, targetAngle;
        private float initialScale, duration, elapsed, lift;

        public void Configure(Button cardButton, RectTransform visual, Vector2 start, Vector2 destination,
            Quaternion fromAngle, Quaternion toAngle, float scale, float delay, bool fromDrawPile)
        {
            button = cardButton;
            Visual = visual;
            slot = (RectTransform)transform;
            hitbox = GetComponent<Image>();
            from = start;
            to = destination;
            initialAngle = fromAngle;
            targetAngle = toAngle;
            initialScale = scale;
            drawing = fromDrawPile;
            duration = drawing ? 0.34f : 0.18f;
            elapsed = -delay;
            UpdateVisual();
        }

        public void SetDragging(bool active)
        {
            dragging = active;
            if (active)
            {
                hovered = false;
                lift = 0;
                elapsed = duration;
                ApplySlot(1);
                UpdateVisual();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            elapsed = Mathf.Min(duration, elapsed + dt);
            bool raised = RaiseOnHover && hovered && !dragging && button.IsInteractable();
            lift = Mathf.MoveTowards(lift, raised ? 1f : 0f, dt / 0.12f);
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            if (!dragging)
            {
                ApplySlot(UiMotion.EaseOut(elapsed / duration));
                hitbox.raycastTarget = !drawing || elapsed >= duration * 0.58f;
            }
            float hover = Mathf.SmoothStep(0f, 1f, lift);
            Visual.anchoredPosition = Vector2.up * (12f * hover);
            Visual.localScale = Vector3.one * (1f + 0.068f * hover);
        }

        private void ApplySlot(float t)
        {
            float arc = drawing && t > 0 && t < 1 ? Mathf.Sin(t * Mathf.PI) * 30f : 0;
            slot.anchoredPosition = Vector2.Lerp(from, to, t) + Vector2.up * arc;
            slot.localScale = Vector3.one * Mathf.Lerp(initialScale, 1, t);
            slot.localRotation = Quaternion.Slerp(initialAngle, targetAngle, t);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            hovered = true;
            if (!dragging)
                HoverChanged?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData data)
        {
            hovered = false;
            HoverChanged?.Invoke(false);
        }

        public void OnBeginDrag(PointerEventData data)
        {
            HoverChanged?.Invoke(false);
            Begin(data);
        }
        public void OnDrag(PointerEventData data) => Move(data);
        public void OnEndDrag(PointerEventData data) => End(data);
    }
}
