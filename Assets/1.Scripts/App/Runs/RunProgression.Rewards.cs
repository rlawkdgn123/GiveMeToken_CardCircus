using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Shop;

namespace Game.App.Runs
{
    public sealed partial class RunProgression
    {
        private readonly InnovationDefinition[] innovationPool;
        private readonly List<InnovationDefinition> ownedInnovations = new List<InnovationDefinition>();
        private Queue<EventDefinition> pendingEvents = new Queue<EventDefinition>();
        private EventOption eventOption;
        private BigInteger healthBeforeEventBattle;
        private int rerollStacks;

        public BigInteger BaseCardFaceBonus { get; private set; }
        public int RerollStacks => Battle?.RemainingRerollStacks ?? rerollStacks;
        public BigInteger LastBossHealthReward { get; private set; }
        public BigInteger BossFaceReward => combat.Rules.BossFaceBonus;
        public int BossRerollReward => combat.BossRewards?.RerollStacks ?? 0;
        private int extraBattleRerolls;
        private int shopExitHealing;
        public IReadOnlyList<InnovationDefinition> OwnedInnovations { get; }
        public IReadOnlyList<InnovationDefinition> InnovationChoices { get; private set; } = Array.Empty<InnovationDefinition>();
        public EventDefinition CurrentEvent { get; private set; }
        public bool? LastEventGoalMet { get; private set; }

        /// <summary>
        /// 이벤트 전투 중 고른 선택지의 목표 줄(ART_BIBLE 6.8 목표 간판): 종류, 한도(챕터 상수), 현재 값, 상태(미정·달성·실패).
        /// 상태는 코어 EventRules.EvaluateGoals가 정한다. 이벤트 전투가 아니면 null. 부를 때마다 새로 계산한다.
        /// </summary>
        public IReadOnlyList<EventGoalProgress> CurrentEventBattleGoals
        {
            get
            {
                var battle = Battle;
                if (eventOption == null || battle == null || Phase != RunPhase.Battle || events == null)
                    return null;

                return EventRules.EvaluateGoals(eventOption, events.GetChapter(ChapterOrder), battle.CardsSubmitted,
                    battle.IncomingDamage, battle.DidOverkill, battle.Status == BattleStatus.Won,
                    battle.Status == BattleStatus.Dead);
            }
        }
        /// <summary>
        /// 이벤트 전투가 끝나면 복원될 체력(전투 시작 전 체력, BOSS_EVENT_1 §5·T83). CompleteBattle이 이 값으로 되돌린다.
        /// 이벤트 전투 중(Phase Battle)에만 값이 있고, 이벤트 전투가 아니거나 패배(복원 없음)면 null.
        /// </summary>
        public BigInteger? EventBattleRestoreHealth =>
            eventOption != null && Phase == RunPhase.Battle && Battle != null && Battle.Status != BattleStatus.Dead
                ? healthBeforeEventBattle
                : (BigInteger?)null;

        /// <summary>
        /// 이벤트 전투에 이겨 목표를 모두 달성했을 때 복원 체력 위에 더해질 선택지 체력 보상(T83, 작은·큰 체력 보상 챕터 상수).
        /// 승리 직후 CompleteBattle 전에만 값이 있다. 아직 진행 중, 목표 실패, 체력이 아닌 보상(카드·개조)이면 null.
        /// 최종 체력 = EventBattleRestoreHealth + 이 값. CompleteBattle이 같은 코어 판정(EventRules.MeetsGoals)으로 더한다.
        /// </summary>
        public BigInteger? EventBattleHealthReward
        {
            get
            {
                var battle = Battle;
                if (eventOption == null || Phase != RunPhase.Battle || battle == null || battle.Status != BattleStatus.Won ||
                    events == null)
                    return null;
                var tally = events.GetChapter(ChapterOrder);
                if (!EventRules.MeetsGoals(eventOption, tally, battle.CardsSubmitted, battle.IncomingDamage, battle.DidOverkill))
                    return null;
                int? reward = EventRules.HealthReward(eventOption.Reward, tally);
                return reward.HasValue ? reward.Value : (BigInteger?)null;
            }
        }

        /// <summary>
        /// 이벤트 화면(ART_BIBLE 6.8)이 보여 줄 이번 챕터 진입 순서의 이벤트 상수 행(카드 한도·피해 한도·체력 보상·교환 값 등).
        /// 행은 <see cref="ChapterOrder"/>(T85 진입 순서)로 고르며 <see cref="Chapter"/>(팩 번호)가 아니다.
        /// Phase가 Event·EventReward이거나 이벤트 전투 중일 때만 값이 있고, 그 밖이거나 이벤트 데이터가 없으면 null.
        /// </summary>
        public EventChapterBalance CurrentEventBalance
        {
            get
            {
                bool inEvent = Phase == RunPhase.Event || Phase == RunPhase.EventReward ||
                    (eventOption != null && Phase == RunPhase.Battle);
                return inEvent && events != null ? events.GetChapter(ChapterOrder) : null;
            }
        }

        /// <summary>이벤트 보상 선택 화면이 보여 줄 후보 수(카드·개조 각각). 이벤트 데이터가 없으면 0.</summary>
        public int EventRewardChoiceCount => events?.RewardChoiceCount ?? 0;

        public IReadOnlyList<CardDefinition> EventCardChoices { get; private set; } = Array.Empty<CardDefinition>();
        public IReadOnlyList<ShopProduct> EventModificationChoices { get; private set; } = Array.Empty<ShopProduct>();

        public void CompleteUnconfiguredEvent()
        {
            RequirePhase(RunPhase.Event);
            if (events != null)
                throw new InvalidOperationException("Select a configured event option.");
            FinishEvent();
        }

        public HealthPaymentPreview? PreviewEventPayment(int index)
        {
            if (Phase != RunPhase.Event || CurrentEvent == null || index < 0 ||
                index >= CurrentEvent.Options.Count || CurrentEvent.Options[index].Kind != EventOptionKind.Trade)
                return null;

            return run.PreviewEventCost(events.GetChapter(ChapterOrder).TradeCost);
        }

        public bool TryChooseEventOption(int index)
        {
            RequirePhase(RunPhase.Event);
            if (CurrentEvent == null)
                throw new InvalidOperationException("This run has no configured event content.");
            if (index < 0 || index >= CurrentEvent.Options.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            var option = CurrentEvent.Options[index];
            if (option.Kind == EventOptionKind.Battle)
            {
                healthBeforeEventBattle = Health;
                pendingEnemy = combat.Enemies.GetEventBattle(Chapter, ChapterOrder); // 이벤트 전투 적 = 그 팩·진입 순서의 중간 행(T42·T85)
                StartPendingBattle(events.LeverageTenths, eventBattle: true);
                eventOption = option;
                return true;
            }

            if (!run.TryPayEventCost(events.GetChapter(ChapterOrder).TradeCost))
                return false;
            CheckDeath();
            if (Phase != RunPhase.Dead)
                OpenEventReward(option.Reward);
            return true;
        }

        public void ChooseEventCard(int index)
        {
            RequirePhase(RunPhase.EventReward);
            if (index < 0 || index >= EventCardChoices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            run.AddEventCard(EventCardChoices[index]);
            FinishEvent();
        }

        public IReadOnlyList<EventModificationTarget> GetEventModificationTargets(int index)
        {
            RequirePhase(RunPhase.EventReward);
            if (index < 0 || index >= EventModificationChoices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return EventRewards.GetModificationTargets(EventModificationChoices[index], Dice);
        }

        public bool TryChooseEventModification(int index, int dieIndex, int? faceIndex)
        {
            RequirePhase(RunPhase.EventReward);
            if (index < 0 || index >= EventModificationChoices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (!EventRewards.TryApplyModification(EventModificationChoices[index], Dice, dieIndex, faceIndex,
                    rewardRandom, out var upgraded))
                return false;

            run.ReplaceEventDice(upgraded);
            FinishEvent();
            return true;
        }

        public void ContinueBossReward()
        {
            RequirePhase(RunPhase.BossReward);
            if (InnovationChoices.Count > 0)
                throw new InvalidOperationException("Choose one of the offered innovations.");
            FinishBossReward();
        }

        public void ChooseInnovation(string id)
        {
            RequirePhase(RunPhase.BossReward);
            var innovation = InnovationChoices.FirstOrDefault(choice => choice.Id == id);
            if (innovation == null)
                throw new ArgumentException("The innovation was not offered.", nameof(id));
            ApplyInnovation(innovation);
            ownedInnovations.Add(innovation);
            FinishBossReward();
        }

        // A-10 이전 시험 풀. 교체할 때는 GameFlow.CreateRun에 정식 목록을 주입한다.
        public static InnovationDefinition[] TrialInnovations() => new[]
        {
            new InnovationDefinition("encore", "앙코르", "전투를 시작할 때마다\n재굴림 1회 추가", "battleRerolls", "1", 1),
            new InnovationDefinition("rest", "막간 휴식", "상점을 떠날 때마다\n체력 2 회복", "shopHeal", "2", 1),
            new InnovationDefinition("training", "기본기", "기본 공격과 수비의\n주사위 눈금 +1", "baseBonus", "1", 1),
            new InnovationDefinition("net", "안전망", "각 주사위의 가장 낮은\n면 하나에 +2", "lowestFace", "2", 1),
            new InnovationDefinition("trapeze", "공중곡예", "각 주사위의 가장 높은\n면 하나에 +1", "highestFace", "1", 1)
        };

        private void ApplyInnovation(InnovationDefinition innovation)
        {
            int amount = int.Parse(innovation.Parameters, System.Globalization.CultureInfo.InvariantCulture);
            switch (innovation.Kind)
            {
                case "battleRerolls": extraBattleRerolls += amount; break;
                case "shopHeal": shopExitHealing += amount; break;
                case "baseBonus": BaseCardFaceBonus += amount; break;
                case "lowestFace":
                case "highestFace":
                    int face = innovation.Kind == "lowestFace" ? 0 : SixSidedDie.FaceCount - 1;
                    var upgraded = run.Dice.Select(die =>
                    {
                        var faces = die.Faces.ToArray();
                        faces[face] += amount;
                        return new SixSidedDie(faces);
                    }).ToArray();
                    run.ReplaceEventDice(Array.AsReadOnly(upgraded));
                    break;
                default: throw new InvalidOperationException($"Unknown innovation kind: {innovation.Kind}");
            }
        }

        private void CompleteEventBattle(BattleState battle)
        {
            var option = eventOption;
            var tally = events.GetChapter(ChapterOrder);
            LastEventGoalMet = EventRules.MeetsGoals(option, tally, battle.CardsSubmitted, battle.IncomingDamage, battle.DidOverkill);
            run.FinishBattleWithoutShop(healthBeforeEventBattle);
            if (LastEventGoalMet.Value)
                OpenEventReward(option.Reward);
            else
                FinishEvent();
        }

        private void OpenEventReward(string reward)
        {
            int? healthReward = EventRules.HealthReward(reward, events.GetChapter(ChapterOrder));
            if (healthReward.HasValue)
            {
                run.AddEventHealth(healthReward.Value);
                FinishEvent();
                return;
            }

            switch (reward)
            {
                case EventRewardKind.Card:
                case EventRewardKind.StrongCard:
                    EventCardChoices = EventRewards.DrawCards(shopSettings.Cards, events.RewardChoiceCount,
                        reward == EventRewardKind.StrongCard, rewardRandom);
                    break;
                case EventRewardKind.Modification:
                    EventModificationChoices = EventRewards.DrawModifications(shopSettings, Dice, events.RewardChoiceCount, rewardRandom);
                    break;
                default:
                    throw new InvalidOperationException($"Event reward '{reward}' cannot be executed.");
            }

            if (EventCardChoices.Count != 0 || EventModificationChoices.Count != 0)
                Phase = RunPhase.EventReward;
            else
                FinishEvent();
        }

        private void FinishEvent()
        {
            CurrentEvent = null;
            eventOption = null;
            pendingEnemy = null;
            EventCardChoices = Array.Empty<CardDefinition>();
            EventModificationChoices = Array.Empty<ShopProduct>();
            CompleteNodeCard();
            AdvanceNodes();
        }

        private void OpenBossReward(BattleState battle)
        {
            int offerCount = combat.BossRewards?.InnovationChoices ?? 0;
            var candidates = innovationPool.Where(innovation => innovation.MinBossIndex <= ChapterOrder && // 몇 번째 보스를 이겼는지 기준
                !ownedInnovations.Any(owned => owned.Id == innovation.Id)).ToList();
            var choices = new List<InnovationDefinition>();
            while (choices.Count < offerCount && candidates.Count > 0)
            {
                int index = rewardRandom.Next(candidates.Count);
                choices.Add(candidates[index]);
                candidates.RemoveAt(index);
            }

            LastBossHealthReward = battle.VictoryReward;
            run.FinishBattleWithoutShop(battle.PlayerHealth);
            BaseCardFaceBonus += combat.Rules.BossFaceBonus;
            rerollStacks += combat.BossRewards?.RerollStacks ?? 0;
            InnovationChoices = choices.AsReadOnly();
            pendingEnemy = null;
            Phase = RunPhase.BossReward;
        }

        private void FinishBossReward()
        {
            InnovationChoices = Array.Empty<InnovationDefinition>();
            clearedChapters.Add(Chapter);
            Phase = clearedChapters.Count == LastChapter ? RunPhase.Cleared : RunPhase.ChapterSelect;
        }
    }

    public sealed class InnovationDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string Kind { get; }
        public string Parameters { get; }
        public int MinBossIndex { get; }

        public InnovationDefinition(string id, string name, string description, string kind, string parameters,
            int minBossIndex)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An innovation ID is required.", nameof(id));
            if (minBossIndex <= 0)
                throw new ArgumentOutOfRangeException(nameof(minBossIndex));
            Id = id;
            Name = name;
            Description = description;
            Kind = kind;
            Parameters = parameters;
            MinBossIndex = minBossIndex;
        }
    }
}
