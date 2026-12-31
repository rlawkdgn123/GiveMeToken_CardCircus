using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Core.Shop;

namespace Game.App.Runs
{
    /// <summary>T77 카드 목록의 등급 순서.</summary>
    public enum CardGrade
    {
        Strong = 0,
        Normal = 1,
        Basic = 2
    }

    public enum RunPhase
    {
        ChapterSelect,
        NodePreview,
        NodeSelect,
        ElitePreview,
        BattleReady,
        Battle,
        Shop,
        Event,
        EventReward,
        BossReward,
        Cleared,
        Dead
    }

    public sealed partial class RunProgression
    {
        private const int LastChapter = 3;
        private readonly RunState run;
        private readonly CombatData combat;
        private readonly ShopSettings shopSettings;
        private readonly EventCatalog events;
        private readonly Random nodeRandom;
        private readonly Random battleRandom;
        private readonly Random shopRandom;
        private readonly Random shopCardRandom;
        private readonly Random rewardRandom;
        private ChapterNodes nodes;
        private EnemyDefinition pendingEnemy;
        private bool shopAfterElitePreview;
        private readonly List<int> clearedChapters = new List<int>();

        /// <summary>한 판의 챕터 수(팩 3개).</summary>
        public const int ChapterCount = LastChapter;

        public RunPhase Phase { get; private set; } = RunPhase.ChapterSelect;

        /// <summary>지금 들어가 있는 챕터(팩 번호 1~3, 보스 정체). 첫 진입 전 0.</summary>
        public int Chapter { get; private set; }

        /// <summary>
        /// 지금 챕터가 몇 번째로 들어간 챕터인가(T85 진입 순서 1~3). 일반·엘리트·이벤트 적은 「<see cref="Chapter"/> 팩 × 이 순서 × 등급」 행(N40-LIVE), 이벤트 상수는 이 순서의 행,
        /// 보스는 「<see cref="Chapter"/> 보스 × 이 순서」 행(T86). 첫 진입 전 0.
        /// </summary>
        public int ChapterOrder { get; private set; }

        /// <summary>보스를 이긴 챕터(팩 번호), 이긴 순서대로. 깬 팩은 테이블에서 빠진다(N39).</summary>
        public IReadOnlyList<int> ClearedChapters => clearedChapters.AsReadOnly();

        /// <summary>챕터 선택 단계에서 고를 수 있는 팩(아직 안 깬 챕터, 번호 순). 다른 단계면 빈 목록. 순서 자유(N39).</summary>
        public IReadOnlyList<int> AvailableChapters => Phase == RunPhase.ChapterSelect
            ? Enumerable.Range(1, LastChapter).Where(chapter => !clearedChapters.Contains(chapter)).ToArray()
            : Array.Empty<int>();

        /// <summary>지금 팩을 고르면 몇 번째 진입이 되는가(모든 팩이 같다). 화면의 「n번째 챕터」 명판 값.</summary>
        public int NextChapterOrder => clearedChapters.Count + 1;

        /// <summary>
        /// 팩 chapter의 보스가 이번 진입 순서에서 쓰는 행(T86·T89 보스 설명 패널: 이름 키 NameId, 인력, 공격 면·주사위 수,
        /// 카운트, 전환 조건·효과). 챕터 선택 단계면 <see cref="NextChapterOrder"/>, 챕터 안이면 <see cref="ChapterOrder"/> 기준.
        /// </summary>
        public EnemyDefinition PreviewBoss(int chapter)
        {
            if (chapter < 1 || chapter > LastChapter)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            int order = Phase == RunPhase.ChapterSelect || ChapterOrder == 0 ? NextChapterOrder : ChapterOrder;
            return combat.Enemies.GetBoss(chapter, order);
        }

        /// <summary>노드 선택 단계에서 지금 더 뒤집어야 하는 뒷면 카드 수(T87). 0이어야 앞면 카드로 진입할 수 있다.</summary>
        public int PendingNodeFlips => Phase == RunPhase.NodeSelect ? nodes.PendingFlips : 0;

        /// <summary>뒷면 노드 카드를 한 장 뒤집을 수 있는가(앞면이 3장 미만이고 뒷면 카드가 있을 때).</summary>
        public bool CanFlipNode => PendingNodeFlips > 0;

        /// <summary>일반 전투 3번 직후 엘리트를 공개하고 뒷면 카드에 섞는 차례인가(T88). <see cref="Phase"/>가 ElitePreview일 때.</summary>
        public bool IsElitePreviewPending => Phase == RunPhase.ElitePreview;

        /// <summary>이 챕터의 일반 전투·이벤트·엘리트를 다 끝내 보스전 차례인가(전투 시작 전 BattleReady이고 대기 적이 보스일 때).</summary>
        public bool IsBossNext => Phase == RunPhase.BattleReady && pendingEnemy != null && pendingEnemy.Tier == EnemyTier.Boss;
        public int ShopVisits { get; private set; }
        public int CompletedGeneralBattles => nodes?.CompletedGeneralBattles ?? 0;
        public IReadOnlyList<NodeKind> NodePreview => nodes?.Preview ?? Array.Empty<NodeKind>();
        public IReadOnlyList<NodeCardView> AvailableNodes => nodes?.Available ?? Array.Empty<NodeCardView>();
        public IReadOnlyList<NodeCardView> UsedNodes => nodes?.Used ?? Array.Empty<NodeCardView>();
        public NodeCardView? ActiveNode => nodes?.Active;
        public EnemyDefinition PendingEnemy => pendingEnemy;
        public BattleState Battle => run.Battle;
        public BigInteger Health => run.Health;
        public IReadOnlyList<CardDefinition> Deck => run.Deck;
        public int? MinimumDeckSize => shopSettings.CardRemoval?.MinimumDeckSize;

        /// <summary>런의 상점 카탈로그에 없는 ID는 T77에 따라 기본 등급으로 표시한다.</summary>
        public CardGrade GetCardGrade(string cardId)
        {
            var products = shopSettings.Cards?.Products;
            if (string.IsNullOrEmpty(cardId) || products == null) return CardGrade.Basic;

            foreach (var product in products)
            {
                if (product.Card.Id == cardId)
                    return product.Tier == ShopCardTier.Strong ? CardGrade.Strong : CardGrade.Normal;
            }

            // 상점 상품 목록에서는 기본 카드를 제외한다.
            return CardGrade.Basic;
        }

        public int CardGradeRank(CardDefinition card) => (int)GetCardGrade(card?.Id);

        /// <summary>적 덱(N40)의 카드 id를 전투 데이터의 카드 카탈로그(기본 카드 포함)에서 찾고, 없으면 상점 카드 목록에서 찾는다.</summary>
        private CardDefinition FindCatalogCard(string cardId) =>
            combat.FindEnemyCard(cardId) ?? shopSettings.Cards?.Products.FirstOrDefault(product => product.Card.Id == cardId)?.Card;

        public IReadOnlyList<SixSidedDie> Dice => run.Dice;
        public IReadOnlyList<ShopOffer> ModificationOffers => Phase == RunPhase.Shop ? run.ModificationOffers : Array.Empty<ShopOffer>();
        public IReadOnlyList<ShopCardOffer> CardOffers => Phase == RunPhase.Shop ? run.CardOffers : Array.Empty<ShopCardOffer>();
        public BigInteger? NextRerollCost => Phase == RunPhase.Shop ? run.NextRerollCost : null;

        private readonly bool shopAfterElite;
        public RunProgression(CombatData combat, ShopSettings shopSettings, IReadOnlyList<SixSidedDie> startingDice,
            int seed, EventCatalog events = null, IEnumerable<InnovationDefinition> innovations = null, bool shopAfterElite = true)
        {
            this.shopAfterElite = shopAfterElite;
            this.combat = combat ?? throw new ArgumentNullException(nameof(combat));
            this.shopSettings = shopSettings ?? throw new ArgumentNullException(nameof(shopSettings));
            // 데이터 불변식: 챕터마다 이벤트 노드 EventCount개가 있으니 그만큼 이벤트가 뽑혀야 한다. 어긋나면 챕터 중간에
            // 이벤트 노드에서 CurrentEvent가 null이 되어 화면이 막히므로 런을 시작할 때 데이터 오류로 잡는다.
            if (events != null && events.EventsPerChapter < ChapterNodes.EventCount)
                throw new ArgumentException(
                    $"Events per chapter ({events.EventsPerChapter}) must be at least the {ChapterNodes.EventCount} event nodes of a chapter.",
                    nameof(events));
            this.events = events;
            run = new RunState(combat, startingDice);
            innovationPool = (innovations ?? Array.Empty<InnovationDefinition>()).ToArray();
            if (innovationPool.Any(innovation => innovation == null) ||
                innovationPool.Select(innovation => innovation.Id).Distinct(StringComparer.Ordinal).Count() != innovationPool.Length)
                throw new ArgumentException("Innovation IDs must be present and unique.", nameof(innovations));
            OwnedInnovations = ownedInnovations.AsReadOnly();

            var seeds = new Random(seed);
            nodeRandom = new Random(seeds.Next());
            battleRandom = new Random(seeds.Next());
            shopRandom = new Random(seeds.Next());
            shopCardRandom = new Random(seeds.Next());
            rewardRandom = new Random(seeds.Next());
        }

        public void SelectChapter(int chapter)
        {
            RequirePhase(RunPhase.ChapterSelect);
            if (!AvailableChapters.Contains(chapter))
                throw new InvalidOperationException("Only a chapter that has not been cleared can be selected.");

            var chapterEvents = events?.PickChapterEvents(rewardRandom) ?? Array.Empty<EventDefinition>();
            Chapter = chapter;
            ChapterOrder = NextChapterOrder;
            nodes = new ChapterNodes(nodeRandom);
            pendingEvents = new Queue<EventDefinition>(chapterEvents);
            Phase = RunPhase.NodePreview;
        }

        public void ConfirmNodePreview()
        {
            if (Phase != RunPhase.NodePreview && Phase != RunPhase.ElitePreview)
                throw new InvalidOperationException("There is no public node preview to confirm.");
            if (!nodes.ConfirmPreview())
                throw new InvalidOperationException("The node preview could not be confirmed.");

            if (shopAfterElitePreview)
            {
                shopAfterElitePreview = false;
                Phase = RunPhase.Shop;
            }
            else
            {
                AdvanceNodes();
            }
        }

        /// <summary>
        /// 뒷면 노드 카드 nodeId를 앞면으로 뒤집고 그 종류를 돌려준다(T87). 무엇이 나올지는 섞을 때 정해졌다.
        /// 뒤집을 수 없으면(앞면 3장, 앞면 카드, 없는 카드) 예외.
        /// </summary>
        public NodeKind FlipNode(int nodeId)
        {
            RequirePhase(RunPhase.NodeSelect);
            if (!nodes.TryFlip(nodeId, out var kind))
                throw new ArgumentException("That node card cannot be turned face up now.", nameof(nodeId));
            return kind;
        }

        /// <summary>앞면 노드 카드로 진입한다(뒷면 직접 진입 없음). 뒤집을 장수가 남아 있으면 예외(T87).</summary>
        public NodeKind SelectNode(int nodeId)
        {
            RequirePhase(RunPhase.NodeSelect);
            if (nodes.PendingFlips > 0)
                throw new InvalidOperationException("Turn face-down node cards up to three face-up cards first.");
            if (!nodes.TrySelect(nodeId, out var kind))
                throw new ArgumentException("The node is not available.", nameof(nodeId));

            switch (kind)
            {
                case NodeKind.GeneralBattle:
                    pendingEnemy = combat.Enemies.GetForGeneralBattle(Chapter, ChapterOrder, nodes.CompletedGeneralBattles);
                    Phase = RunPhase.BattleReady;
                    break;
                case NodeKind.Elite:
                    pendingEnemy = combat.Enemies.GetElite(Chapter, ChapterOrder);
                    Phase = RunPhase.BattleReady;
                    break;
                case NodeKind.Event:
                    // 이벤트 데이터가 있으면 챕터의 이벤트 노드 수만큼 큐에 들어 있다(생성자 가드). 비면 불변식 위반이다.
                    // 이벤트 데이터가 없는 런(events == null)은 CurrentEvent가 null인 「미설정 이벤트」(CompleteUnconfiguredEvent)다.
                    if (events != null && pendingEvents.Count == 0)
                        throw new InvalidOperationException("The chapter has no event left for this event node (invariant violated).");
                    CurrentEvent = pendingEvents.Count == 0 ? null : pendingEvents.Dequeue();
                    LastEventGoalMet = null;
                    Phase = RunPhase.Event;
                    break;
            }

            return kind;
        }

        /// <summary>레버리지 고르기 간판(ART_BIBLE 6.12)의 최솟값(10 = 1.0). <c>combat.Rules</c> 그대로.</summary>
        public int LeverageMinimumTenths => combat.Rules.MinimumLeverageTenths;

        /// <summary>레버리지 고르기 간판의 최댓값(30 = 3.0). <c>combat.Rules</c> 그대로.</summary>
        public int LeverageMaximumTenths => combat.Rules.MaximumLeverageTenths;

        /// <summary>레버리지 고르기 간판의 한 칸(1 = 0.1). <c>combat.Rules</c> 그대로.</summary>
        public int LeverageStepTenths => combat.Rules.LeverageStepTenths;

        /// <summary>
        /// 레버리지 간판의 「승리 보상 {0} · 오버킬이면 {1}」 미리보기(battle.leverage.reward, UI_TEXT_1 9절). 코어 승리 보상 식
        /// <see cref="CombatRules.VictoryReward"/>를 그대로 쓰며, 대기 적의 시작 인력 M을 한 번에 쓰러뜨리는 때로 계산한다:
        /// 오버킬 아님 = 마무리 타격이 남은 인력과 같은 경우 = ceil(M × R)({0}), 오버킬 = 마무리 타격이 남은 인력보다 1 큰 경우
        /// = ceil((M + 오버킬 보상) × R)({1}), R = <see cref="CombatRules.RewardFactorThousandths"/>. 실제 승리 보상은 마무리 타격 직전 남은 인력과 무관하게 이 두 값 중 하나다.
        /// 전투 시작 전(BattleReady)이고 L이 범위·간격 안일 때만 값이 있고, 그 밖(이벤트 전투는 이미 Battle 단계)이면 null.
        /// </summary>
        public BigInteger? PreviewVictoryReward(int leverageTenths, bool overkill)
        {
            if (Phase != RunPhase.BattleReady || pendingEnemy == null || !combat.Rules.IsValidLeverage(leverageTenths))
                return null;

            BigInteger manpower = pendingEnemy.Manpower;
            return combat.Rules.VictoryReward(manpower, manpower, overkill ? manpower + 1 : manpower, leverageTenths);
        }

        /// <summary>레버리지 간판에 보이는 보상 배율(1000 = 1.0). L이 범위·간격 밖이면 null.</summary>
        public int? PreviewRewardFactorThousandths(int leverageTenths) =>
            combat.Rules.IsValidLeverage(leverageTenths) ? combat.Rules.RewardFactorThousandths(leverageTenths) : (int?)null;

        public void StartBattle(int leverageTenths)
        {
            RequirePhase(RunPhase.BattleReady);
            StartPendingBattle(leverageTenths);
        }

        /// <param name="eventBattle">이벤트 전투면 일반 승리 보상이 없다(T83).</param>
        private void StartPendingBattle(int leverageTenths, bool eventBattle = false)
        {
            run.StartBattle(pendingEnemy, battleRandom, leverageTenths, BaseCardFaceBonus, rerollStacks + extraBattleRerolls,
                grantsVictoryReward: !eventBattle, enemyCards: FindCatalogCard);
            Phase = RunPhase.Battle;
        }

        public BattleActionResult PlayCard(int handIndex)
        {
            RequirePhase(RunPhase.Battle);
            return run.Battle.PlayCard(handIndex);
        }

        public BattleActionResult Pass()
        {
            RequirePhase(RunPhase.Battle);
            return run.Battle.Pass();
        }

        public void CompleteBattle()
        {
            RequirePhase(RunPhase.Battle);
            var battle = run.Battle;
            if (battle.Status == BattleStatus.Ongoing)
                throw new InvalidOperationException("The battle is still ongoing.");

            rerollStacks = battle.RemainingRerollStacks;
            if (battle.Status == BattleStatus.Dead)
            {
                Phase = RunPhase.Dead;
                return;
            }

            if (eventOption != null)
            {
                CompleteEventBattle(battle);
                return;
            }

            if (battle.Enemy.Tier == EnemyTier.Boss)
            {
                OpenBossReward(battle);
                return;
            }

            if (!shopAfterElite && battle.Enemy.Tier == EnemyTier.Elite)
            {
                run.FinishBattleWithoutShop(battle.PlayerHealth);
                CompleteNodeCard();
                pendingEnemy = null;
                AdvanceNodes();
                return;
            }
            run.OpenShop(shopSettings, ShopVisits + 1, shopRandom, shopCardRandom);
            ShopVisits++;
            CompleteNodeCard();
            shopAfterElitePreview = nodes.Phase == ChapterNodePhase.ElitePreview;
            Phase = shopAfterElitePreview ? RunPhase.ElitePreview : RunPhase.Shop;
            pendingEnemy = null;
        }

        public IReadOnlyList<ShopPurchaseOption> GetModificationOptions()
        {
            RequirePhase(RunPhase.Shop);
            return run.GetModificationOptions();
        }

        public HealthPaymentPreview? PreviewCardPurchase(ShopCardOffer offer) =>
            Phase == RunPhase.Shop ? run.PreviewCardPurchase(offer) : null;

        public HealthPaymentPreview? PreviewModificationPurchase(ShopPurchaseOption option) =>
            Phase == RunPhase.Shop ? run.PreviewModificationPurchase(option) : null;

        public HealthPaymentPreview? PreviewReroll() =>
            Phase == RunPhase.Shop ? run.PreviewReroll() : null;

        /// <summary>이번 판에 완료한 카드 제거 횟수.</summary>
        public int CardRemovals => run.CardRemovals;

        /// <summary>상점 카드 제거 칸의 가격·사용 가능 여부(T76). 상점 단계가 아니면 null.</summary>
        public CardRemovalQuote? CardRemovalQuote => Phase == RunPhase.Shop ? run.CardRemovalQuote : null;

        public HealthPaymentPreview? PreviewCardRemoval() =>
            Phase == RunPhase.Shop ? run.PreviewCardRemoval() : null;

        /// <summary>Deck의 deckIndex 위치 카드를 제거한다. 결제로 사망하면 런은 Dead가 된다.</summary>
        public bool TryRemoveCard(int deckIndex, out CardRemovalResult result)
        {
            RequirePhase(RunPhase.Shop);
            bool removed = run.TryRemoveCard(deckIndex, out result);
            CheckDeath();
            return removed;
        }

        public bool TryPurchaseCard(ShopCardOffer offer, out ShopCardPurchaseResult result)
        {
            RequirePhase(RunPhase.Shop);
            bool purchased = run.TryPurchaseCard(offer, out result);
            CheckDeath();
            return purchased;
        }

        public bool TryPurchaseModification(ShopPurchaseOption option, out ShopPurchaseResult result)
        {
            RequirePhase(RunPhase.Shop);
            bool purchased = run.TryPurchaseModification(option, out result);
            CheckDeath();
            return purchased;
        }

        public bool TryReroll(out BigInteger remainingHealth)
        {
            RequirePhase(RunPhase.Shop);
            bool rerolled = run.TryReroll(out remainingHealth);
            CheckDeath();
            return rerolled;
        }

        public void LeaveShop()
        {
            RequirePhase(RunPhase.Shop);
            run.LeaveShop();
            if (shopExitHealing > 0) run.AddEventHealth(shopExitHealing);
            AdvanceNodes();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// DEBUG(임시, 사용자 지시 2026-12-16): 지금 전투(Phase Battle, 진행 중)를 즉시 승리로 끝낸다. 정상 승리 계산을 그대로 타며
        /// (<see cref="BattleState.DebugWin"/>), 이 뒤 <see cref="CompleteBattle"/>을 부르면 상점·엘리트 공개·보스 보상·이벤트 복원이
        /// 코어 규칙대로 진행된다. 승리시켰으면 true.
        /// 이벤트 목표는 위조하지 않는다: 카드 제출 수(<see cref="BattleState.CardsSubmitted"/>)와 받은 피해(IncomingDamage)는 실제 값 그대로,
        /// 오버킬은 없다. 그래서 「카드 N장 이내」·「피해 N 이내」 목표는 실제로 쓴 만큼 달성되고 오버킬 목표는 달성되지 않는다.
        /// </summary>
        public bool DebugWinBattle() => Phase == RunPhase.Battle && run.Battle != null && run.Battle.DebugWin();

        /// <summary>
        /// DEBUG(임시, 사용자 지시 2026-12-16): 체력을 value(양수)로 바꾼다. 전투가 있으면 전투 안 체력(<see cref="BattleState.PlayerHealth"/>),
        /// 아니면 런 체력. 실제 값을 바꾸므로 화면 숫자와 계산이 어긋나지 않는다. 죽은 런은 그대로 둔다.
        /// </summary>
        public void DebugSetHealth(BigInteger value)
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (Phase == RunPhase.Dead || Phase == RunPhase.Cleared)
                return;

            if (run.Battle != null)
            {
                run.Battle.DebugSetHealth(value);
                return;
            }

            // RunState의 체력 필드를 바꾸는 공개 통로가 없어, 같은 어셈블리의 이벤트 체력 가감(int)을 차이만큼 나눠 쓴다.
            BigInteger delta = value - run.Health;
            while (delta != 0)
            {
                int step = (int)BigInteger.Min(int.MaxValue, BigInteger.Max(int.MinValue, delta));
                run.AddEventHealth(step);
                delta -= step;
            }
        }
#endif

        private void CompleteNodeCard()
        {
            if (!nodes.TryComplete())
                throw new InvalidOperationException("There is no active node to complete.");
        }

        private void AdvanceNodes()
        {
            switch (nodes.Phase)
            {
                case ChapterNodePhase.Choosing:
                    Phase = RunPhase.NodeSelect;
                    break;
                case ChapterNodePhase.ElitePreview:
                    Phase = RunPhase.ElitePreview;
                    break;
                case ChapterNodePhase.BossReady:
                    pendingEnemy = combat.Enemies.GetBoss(Chapter, ChapterOrder);
                    Phase = RunPhase.BattleReady;
                    break;
                default:
                    throw new InvalidOperationException("Node progression has an unfinished step.");
            }
        }

        private void CheckDeath()
        {
            if (run.Health <= 0)
                Phase = RunPhase.Dead;
        }

        private void RequirePhase(RunPhase required)
        {
            if (Phase != required)
                throw new InvalidOperationException($"Expected phase {required}, current phase is {Phase}.");
        }
    }
}
