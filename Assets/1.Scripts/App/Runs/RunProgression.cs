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

        public RunPhase Phase { get; private set; } = RunPhase.ChapterSelect;
        public int Chapter { get; private set; }
        public int? AvailableChapter => Phase == RunPhase.ChapterSelect ? Chapter + 1 : (int?)null;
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

        public IReadOnlyList<SixSidedDie> Dice => run.Dice;
        public IReadOnlyList<ShopOffer> ModificationOffers => Phase == RunPhase.Shop ? run.ModificationOffers : Array.Empty<ShopOffer>();
        public IReadOnlyList<ShopCardOffer> CardOffers => Phase == RunPhase.Shop ? run.CardOffers : Array.Empty<ShopCardOffer>();
        public BigInteger? NextRerollCost => Phase == RunPhase.Shop ? run.NextRerollCost : null;

        public RunProgression(CombatData combat, ShopSettings shopSettings, IReadOnlyList<SixSidedDie> startingDice,
            int seed, EventCatalog events = null, IEnumerable<InnovationDefinition> innovations = null)
        {
            this.combat = combat ?? throw new ArgumentNullException(nameof(combat));
            this.shopSettings = shopSettings ?? throw new ArgumentNullException(nameof(shopSettings));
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
            if (chapter != AvailableChapter || chapter > LastChapter)
                throw new InvalidOperationException("Only the next chapter card can be selected.");

            var chapterEvents = events?.PickChapterEvents(rewardRandom) ?? Array.Empty<EventDefinition>();
            Chapter = chapter;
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

        public NodeKind SelectNode(int nodeId)
        {
            RequirePhase(RunPhase.NodeSelect);
            if (!nodes.TrySelect(nodeId, out var kind))
                throw new ArgumentException("The node is not available.", nameof(nodeId));

            switch (kind)
            {
                case NodeKind.GeneralBattle:
                    pendingEnemy = combat.Enemies.GetForGeneralBattle(Chapter, nodes.CompletedGeneralBattles);
                    Phase = RunPhase.BattleReady;
                    break;
                case NodeKind.Elite:
                    pendingEnemy = combat.Enemies.Get(Chapter, EnemyTier.Elite);
                    Phase = RunPhase.BattleReady;
                    break;
                case NodeKind.Event:
                    CurrentEvent = pendingEvents.Count == 0 ? null : pendingEvents.Dequeue();
                    LastEventGoalMet = null;
                    Phase = RunPhase.Event;
                    break;
            }

            return kind;
        }

        public void StartBattle(int leverageTenths)
        {
            RequirePhase(RunPhase.BattleReady);
            StartPendingBattle(leverageTenths);
        }

        /// <param name="eventBattle">이벤트 전투면 일반 승리 보상이 없다(T83).</param>
        private void StartPendingBattle(int leverageTenths, bool eventBattle = false)
        {
            run.StartBattle(pendingEnemy, battleRandom, leverageTenths, BaseCardFaceBonus, rerollStacks,
                grantsVictoryReward: !eventBattle);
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
            AdvanceNodes();
        }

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
                    pendingEnemy = combat.Enemies.Get(Chapter, EnemyTier.Boss);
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
