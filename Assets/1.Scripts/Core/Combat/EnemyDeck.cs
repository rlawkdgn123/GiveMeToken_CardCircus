using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>3a 카운트 리필 모양(ENEMY_DECK_1 1·2절, T91·T92).</summary>
    public enum EnemyRefillShape
    {
        /// <summary>늘 같은 K.</summary>
        Fixed,
        /// <summary>[a,b,c]를 차례대로 되풀이.</summary>
        Cycle,
        /// <summary>s부터 턴마다 1씩 줄어 m에서 멈춤.</summary>
        Decrease
    }

    /// <summary>
    /// 적이 한 턴 행동하기까지 플레이어가 내는 카드 수 K를 어떻게 채우는가(축 3a·4). 전투 시작 카운트는
    /// <see cref="ValueAt"/>(0), 적 턴 t(0부터)가 끝나면 ValueAt(t + 1)로 채운다. 값은 행 상수(배율 없음).
    /// </summary>
    public sealed class EnemyRefillPattern
    {
        public EnemyRefillShape Shape { get; }

        /// <summary>Fixed = [K], Cycle = 순환 목록, Decrease = [시작 s, 최소 m].</summary>
        public IReadOnlyList<int> Values { get; }

        private EnemyRefillPattern(EnemyRefillShape shape, int[] values)
        {
            if (values.Length == 0 || values.Any(value => value <= 0))
                throw new ArgumentException("Refill values must be positive.", nameof(values));
            if (shape == EnemyRefillShape.Fixed && values.Length != 1)
                throw new ArgumentException("A fixed refill has one value.", nameof(values));
            if (shape == EnemyRefillShape.Decrease && (values.Length != 2 || values[1] > values[0]))
                throw new ArgumentException("A decreasing refill is [start, minimum] with minimum <= start.", nameof(values));
            Shape = shape;
            Values = Array.AsReadOnly(values);
        }

        public static EnemyRefillPattern Fixed(int count) => new EnemyRefillPattern(EnemyRefillShape.Fixed, new[] { count });

        public static EnemyRefillPattern Cycle(params int[] counts) =>
            new EnemyRefillPattern(EnemyRefillShape.Cycle, (int[])(counts ?? throw new ArgumentNullException(nameof(counts))).Clone());

        public static EnemyRefillPattern Decrease(int start, int minimum) =>
            new EnemyRefillPattern(EnemyRefillShape.Decrease, new[] { start, minimum });

        /// <summary>모양(축 3a)과 값(축 4)을 따로 적은 데이터 행에서 만든다.</summary>
        public static EnemyRefillPattern Create(EnemyRefillShape shape, IEnumerable<int> values)
        {
            var list = (values ?? throw new ArgumentNullException(nameof(values))).ToArray();
            if (!Enum.IsDefined(typeof(EnemyRefillShape), shape))
                throw new ArgumentOutOfRangeException(nameof(shape));
            return new EnemyRefillPattern(shape, list);
        }

        /// <summary>index번째 채우기 값(0 = 전투 시작).</summary>
        public int ValueAt(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            switch (Shape)
            {
                case EnemyRefillShape.Fixed:
                    return Values[0];
                case EnemyRefillShape.Cycle:
                    return Values[index % Values.Count];
                default:
                    return Math.Max(Values[1], Values[0] - index);
            }
        }
    }

    /// <summary>
    /// 적 한 턴에 연속으로 내는 장수(축 3c·5). 고정이면 한 값, 순환이면 턴마다 목록 순서대로. 각 값 1~3.
    /// </summary>
    public sealed class EnemyPlayPattern
    {
        public const int MaxCardsPerTurn = 3;

        public IReadOnlyList<int> Values { get; }

        public EnemyPlayPattern(params int[] cardsPerTurn)
        {
            var values = (int[])(cardsPerTurn ?? throw new ArgumentNullException(nameof(cardsPerTurn))).Clone();
            if (values.Length == 0 || values.Any(value => value < 1 || value > MaxCardsPerTurn))
                throw new ArgumentException("Each turn plays one to three cards.", nameof(cardsPerTurn));
            Values = Array.AsReadOnly(values);
        }

        /// <summary>turn번째 적 턴(0부터)의 장수.</summary>
        public int ValueAt(int turn) => Values[turn % Values.Count];
    }

    /// <summary>3b 카드 순서: 섞음(전투 난수) 또는 표에 적힌 덱 순서.</summary>
    public enum EnemyCardOrder
    {
        Shuffle,
        DeckOrder
    }

    /// <summary>연쇄 X → Y: X를 낸 바로 다음 카드는 Y(뽑을 더미에서 첫 Y, 없으면 버린 더미에서 첫 Y).</summary>
    public readonly struct EnemyChain
    {
        public string From { get; }
        public string To { get; }

        public EnemyChain(string from, string to)
        {
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to))
                throw new ArgumentException("A chain names two card IDs.");
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// 적 행 하나의 덱·패턴 상수(N40, ENEMY_DECK_1 1·2절). 적 주사위는 4개, 주사위마다 면 6개(행 상수).
    /// 보스 단계 전환이 바꾸는 축(연속 제출 +n, 리필 교체)도 여기 둔다. 배율·숨은 보정 없음.
    /// </summary>
    public sealed class EnemyDeckDefinition
    {
        public const int DiceCount = CardEvaluator.DiceCount;
        public const int FacesPerDie = 6;

        public IReadOnlyList<CardDefinition> Cards { get; }
        public EnemyCardOrder Order { get; }
        public IReadOnlyList<EnemyChain> Chains { get; }
        public EnemyRefillPattern Refill { get; }
        public EnemyPlayPattern Plays { get; }

        /// <summary>적 주사위 1~4번의 면(각 6개).</summary>
        public IReadOnlyList<IReadOnlyList<int>> DiceFaces { get; }

        /// <summary>보스 전환 뒤 연속 제출에 더하는 장수(팩 2 보스 +1). 전환 뒤 정하는 예고부터. 0이면 없음.</summary>
        public int PhasePlayBonus { get; }

        /// <summary>보스 전환 뒤 쓰는 리필(팩 3 보스 고정 1). 전환 때 남은 카운트를 그 첫 값 이하로 줄인다. null이면 그대로.</summary>
        public EnemyRefillPattern PhaseRefill { get; }

        public EnemyDeckDefinition(IEnumerable<CardDefinition> cards, EnemyCardOrder order, EnemyRefillPattern refill,
            EnemyPlayPattern plays, IEnumerable<IEnumerable<int>> diceFaces, IEnumerable<EnemyChain> chains = null,
            int phasePlayBonus = 0, EnemyRefillPattern phaseRefill = null)
        {
            var list = (cards ?? throw new ArgumentNullException(nameof(cards))).ToArray();
            if (list.Length == 0 || list.Any(card => card == null))
                throw new ArgumentException("An enemy deck needs at least one card.", nameof(cards));
            // 6-2: 막힌·막히지 않은 피해를 읽는 카드(30005·30105)는 적 행동에서 피해가 나중에 정해지므로 적 덱에 넣을 수 없다.
            var unsupported = list.FirstOrDefault(card => card.ReadsDamageOutcome);
            if (unsupported != null)
                throw new ArgumentException(
                    $"Card '{unsupported.Id}' reads the blocked or unblocked damage and cannot be in an enemy deck.", nameof(cards));
            if (list.Any(card => card.DiceCount > DiceCount))
                throw new ArgumentException("Enemy cards use at most four dice.", nameof(cards));
            var faces = (diceFaces ?? throw new ArgumentNullException(nameof(diceFaces)))
                .Select(die => (IReadOnlyList<int>)Array.AsReadOnly((die ?? throw new ArgumentNullException(nameof(diceFaces))).ToArray()))
                .ToArray();
            if (faces.Length != DiceCount || faces.Any(die => die.Count != FacesPerDie || die.Any(face => face < 0)))
                throw new ArgumentException("Enemies roll four dice with six nonnegative faces each.", nameof(diceFaces));
            var chainList = (chains ?? Array.Empty<EnemyChain>()).ToArray();
            if (chainList.Any(chain => list.All(card => card.Id != chain.From) || list.All(card => card.Id != chain.To)))
                throw new ArgumentException("A chain must link two cards in the deck.", nameof(chains));
            if (chainList.Select(chain => chain.From).Distinct(StringComparer.Ordinal).Count() != chainList.Length)
                throw new ArgumentException("A card can start at most one chain.", nameof(chains));
            if (phasePlayBonus < 0)
                throw new ArgumentOutOfRangeException(nameof(phasePlayBonus));
            if (plays != null && list.Length < plays.Values.Max() + phasePlayBonus)
                throw new ArgumentException("The deck must hold at least one full turn of cards.", nameof(cards));

            Cards = Array.AsReadOnly(list);
            Order = order;
            Chains = Array.AsReadOnly(chainList);
            Refill = refill ?? throw new ArgumentNullException(nameof(refill));
            Plays = plays ?? throw new ArgumentNullException(nameof(plays));
            DiceFaces = Array.AsReadOnly(faces);
            PhasePlayBonus = phasePlayBonus;
            PhaseRefill = phaseRefill;
        }
    }

    /// <summary>
    /// 데이터 표의 적 덱 행(N40 다섯 축이 각각 독립 상수). 카드는 id로만 적고, 전투를 만들 때 카드 카탈로그로
    /// <see cref="Build"/>해 <see cref="EnemyDeckDefinition"/>이 된다. 배율·숨은 보정 없음.
    /// 축 1 주사위 수치 = <see cref="DiceFaces"/>, 축 2 카드 풀 = <see cref="CardIds"/>,
    /// 축 3 행동 패턴 = <see cref="RefillShape"/>(3a)·<see cref="Order"/>·<see cref="Chains"/>(3b)·<see cref="PlaysPerTurn"/>의 모양(3c),
    /// 축 4 행동 갯수 = <see cref="RefillValues"/>(리필에 들어가는 K), 축 5 연속 제출 = <see cref="PlaysPerTurn"/>의 값.
    /// </summary>
    public sealed class EnemyDeckSpec
    {
        public IReadOnlyList<IReadOnlyList<int>> DiceFaces { get; }
        public IReadOnlyList<string> CardIds { get; }
        public EnemyRefillShape RefillShape { get; }
        public EnemyCardOrder Order { get; }
        public IReadOnlyList<EnemyChain> Chains { get; }
        public IReadOnlyList<int> RefillValues { get; }
        public IReadOnlyList<int> PlaysPerTurn { get; }
        public int PhasePlayBonus { get; }
        public EnemyRefillPattern PhaseRefill { get; }

        public EnemyRefillPattern Refill { get; }
        public EnemyPlayPattern Plays { get; }

        public EnemyDeckSpec(IEnumerable<IEnumerable<int>> diceFaces, IEnumerable<string> cardIds, EnemyCardOrder order,
            EnemyRefillShape refillShape, IEnumerable<int> refillValues, IEnumerable<int> playsPerTurn,
            IEnumerable<EnemyChain> chains = null, int phasePlayBonus = 0, EnemyRefillPattern phaseRefill = null)
        {
            var faces = (diceFaces ?? throw new ArgumentNullException(nameof(diceFaces)))
                .Select(die => (IReadOnlyList<int>)Array.AsReadOnly((die ?? throw new ArgumentNullException(nameof(diceFaces))).ToArray()))
                .ToArray();
            if (faces.Length != EnemyDeckDefinition.DiceCount ||
                faces.Any(die => die.Count != EnemyDeckDefinition.FacesPerDie || die.Any(face => face < 0)))
                throw new ArgumentException("Enemies roll four dice with six nonnegative faces each.", nameof(diceFaces));
            var ids = (cardIds ?? throw new ArgumentNullException(nameof(cardIds))).ToArray();
            if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("An enemy deck lists at least one card ID.", nameof(cardIds));
            if (!Enum.IsDefined(typeof(EnemyCardOrder), order))
                throw new ArgumentOutOfRangeException(nameof(order));
            Refill = EnemyRefillPattern.Create(refillShape, refillValues);
            Plays = new EnemyPlayPattern((playsPerTurn ?? throw new ArgumentNullException(nameof(playsPerTurn))).ToArray());
            var chainList = (chains ?? Array.Empty<EnemyChain>()).ToArray();
            if (chainList.Any(chain => !ids.Contains(chain.From) || !ids.Contains(chain.To)))
                throw new ArgumentException("A chain must link two cards in the deck.", nameof(chains));
            if (phasePlayBonus < 0)
                throw new ArgumentOutOfRangeException(nameof(phasePlayBonus));
            if (ids.Length < Plays.Values.Max() + phasePlayBonus)
                throw new ArgumentException("The deck must hold at least one full turn of cards.", nameof(cardIds));

            DiceFaces = Array.AsReadOnly(faces);
            CardIds = Array.AsReadOnly(ids);
            Order = order;
            RefillShape = refillShape;
            RefillValues = Refill.Values;
            PlaysPerTurn = Plays.Values;
            Chains = Array.AsReadOnly(chainList);
            PhasePlayBonus = phasePlayBonus;
            PhaseRefill = phaseRefill;
        }

        /// <summary>카드 id를 카드로 바꿔 전투용 정의를 만든다. 없는 id면 예외.</summary>
        public EnemyDeckDefinition Build(Func<string, CardDefinition> cardById)
        {
            if (cardById == null) throw new ArgumentNullException(nameof(cardById));
            var cards = CardIds.Select(id => cardById(id) ??
                throw new ArgumentException($"Enemy deck card '{id}' is not in the card catalog.", nameof(cardById)));
            return new EnemyDeckDefinition(cards, Order, Refill, Plays, DiceFaces, Chains, PhasePlayBonus, PhaseRefill);
        }
    }

    /// <summary>적이 낸 카드 한 장의 처리 결과(N33 누적 방식 + T105 카드 평가 기록, 코어 값 그대로 화면에 보인다).</summary>
    public sealed class EnemyCardPlay
    {
        public CardDefinition Card { get; }

        /// <summary>카드 평가 기록(주사위 결과·after 사건이 일어난 순서대로. 적 편이라 막힌·막히지 않은 양은 정해지지 않는다).</summary>
        public CardEvaluation Evaluation { get; }

        /// <summary>이 카드의 타격 합(공 결과 + 추가 피해 + 무작위 피해, 레버리지 전).</summary>
        public BigInteger HitTotal { get; }

        /// <summary>이 카드가 얻은 적 방어도(수 결과 + 추가 방어도, 줄어든 양은 빼지 않음).</summary>
        public BigInteger BlockGained { get; }

        /// <summary>호환용: 사용 기록마다 처음 굴린 적 주사위 눈(재굴림 반영).</summary>
        public IReadOnlyList<BigInteger> Rolls => Evaluation.RawRolls;

        /// <summary>호환용: 사용 기록마다 예약 보정·효과를 거친 눈.</summary>
        public IReadOnlyList<BigInteger> AdjustedRolls => Evaluation.AdjustedRolls;

        internal EnemyCardPlay(CardDefinition card, CardEvaluation evaluation)
        {
            Card = card;
            Evaluation = evaluation;
            HitTotal = evaluation.DamageDealt;
            BlockGained = evaluation.BlockGained;
        }
    }

    /// <summary>
    /// 적 한 턴의 결과(CARD_SET_1 6-2). 타격 합 S → 피해 = ceil(S × 레버리지) → PlayerBlock이 먼저 막고 나머지가 체력을 깎는다.
    /// 적 방어도는 이 턴 시작 때 0에서 쌓은 값이며 다음 적 턴 시작까지 플레이어의 피해를 먼저 막는다.
    /// </summary>
    public sealed class EnemyTurnResult
    {
        public int TurnIndex { get; }
        public IReadOnlyList<EnemyCardPlay> Plays { get; }

        /// <summary>한 턴에 낸 모든 카드의 타격 합 S(레버리지 전).</summary>
        public BigInteger HitTotal { get; }

        /// <summary>최종 피해 = ceil(HitTotal × 레버리지). PlayerBlock이 막기 전 값.</summary>
        public BigInteger Damage { get; }

        /// <summary>PlayerBlock이 막은 양(적 턴 시작 때 PlayerBlock과 Damage 중 작은 값).</summary>
        public BigInteger BlockedByPlayer { get; }

        /// <summary>실제로 줄어든 체력(Damage − BlockedByPlayer).</summary>
        public BigInteger HealthLost { get; }

        /// <summary>적이 이번 턴에 얻은 방어도의 합(카드별 BlockGained 합, 방어도 절반·차감으로 줄어든 양은 빼지 않음).</summary>
        public BigInteger BlockGained { get; }

        /// <summary>턴이 끝난 뒤 적 방어도(시작 0 + 얻은 양 − 줄어든 양). BattleState.EnemyBlock이 이 값이 된다.</summary>
        public BigInteger EnemyBlockAfter { get; }

        /// <summary>턴이 끝난 뒤 채운 남은 카운트.</summary>
        public int RefilledCount { get; }

        /// <summary>다음 턴에 낼 카드(예고 = 실제).</summary>
        public IReadOnlyList<CardDefinition> NextForecast { get; }

        internal EnemyTurnResult(int turnIndex, IReadOnlyList<EnemyCardPlay> plays, BigInteger damage,
            BigInteger blockedByPlayer, BigInteger enemyBlockAfter, int refilledCount, IReadOnlyList<CardDefinition> nextForecast)
        {
            TurnIndex = turnIndex;
            Plays = plays;
            HitTotal = plays.Aggregate(BigInteger.Zero, (sum, play) => sum + play.HitTotal);
            BlockGained = plays.Aggregate(BigInteger.Zero, (sum, play) => sum + play.BlockGained);
            Damage = damage;
            BlockedByPlayer = blockedByPlayer;
            HealthLost = damage - blockedByPlayer;
            EnemyBlockAfter = enemyBlockAfter;
            RefilledCount = refilledCount;
            NextForecast = nextForecast;
        }
    }

    /// <summary>
    /// 전투 하나의 적 덱 상태(ENEMY_DECK_1 1절). 시작 때 덱을 섞고(덱 순서면 그대로) 첫 턴 카드를 예고한다.
    /// 위에서부터 내고, 다 쓰면 낸 카드를 다시 섞어(덱 순서면 표 순서로) 이어 간다. 연쇄가 있으면 X 다음 한 장은 Y.
    /// 다음 턴 카드는 턴이 끝날 때 미리 정하므로 예고가 늘 실제와 같다. 같은 난수면 결과가 같다.
    /// 카드 한 장 처리는 플레이어와 같은 누적 방식(1~k번 주사위만 굴림)이고 비용·재굴림·보스 강화는 없다.
    /// </summary>
    public sealed class EnemyDeckState
    {
        private readonly EnemyDeckDefinition definition;
        private readonly Random random;
        private readonly List<int> draw = new List<int>();     // 카드 위치(definition.Cards 인덱스), 0번이 맨 위
        private readonly List<int> discard = new List<int>();  // 낸 순서
        private readonly List<int> forecast = new List<int>();
        private string lastDrawnId;
        private int lastDrawnPosition = -1; // T131: 마지막으로 뽑은 카드의 표 위치(Cards 인덱스). 같은 카드가 표에 두 번이어도 위치로 구분한다.
        private bool phaseApplied;

        public int TurnsTaken { get; private set; }

        /// <summary>적이 행동하기까지 남은 카운트(플레이어 카드 한 장마다 1 줄고, 패스면 0).</summary>
        public int RemainingCount { get; private set; }

        public IReadOnlyList<CardDefinition> Forecast => forecast.Select(index => definition.Cards[index]).ToArray();
        public int DrawCount => draw.Count;
        public int DiscardCount => discard.Count;
        public bool IsPhaseApplied => phaseApplied;

        /// <summary>
        /// 다음 적 턴이 끝나면 채울 카운트 = 지금 쓰는 리필 패턴(보스 전환 뒤면 PhaseRefill)의 다음 값.
        /// 화면 「행동까지 {0}장 · 다음 {1}」의 {1}. 다음 <see cref="TakeTurn"/>의 RefilledCount와 같다.
        /// </summary>
        public int NextRefillCount => CurrentRefill.ValueAt(TurnsTaken + 1 - refillOffset);

        /// <summary>
        /// 적 주사위 1~4번의 면 목록(각 6개). 행 정의 값 그대로이며, 보스 단계 전환도 면을 바꾸지 않는다.
        /// 적 카드 표시(ART_BIBLE 6.4.2)용.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<int>> DiceFaces => definition.DiceFaces;

        /// <summary>지금 쓰는 리필이 고정(Fixed)인가. 참이면 화면은 「다음」을 생략한다.</summary>
        public bool IsRefillFixed => CurrentRefill.Shape == EnemyRefillShape.Fixed;

        public EnemyDeckState(EnemyDeckDefinition definition, Random random)
        {
            this.definition = definition ?? throw new ArgumentNullException(nameof(definition));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            draw.AddRange(Enumerable.Range(0, definition.Cards.Count));
            if (definition.Order == EnemyCardOrder.Shuffle)
                Shuffle(draw);
            RemainingCount = definition.Refill.ValueAt(0);
            PlanForecast();
        }

        /// <summary>플레이어가 카드를 한 장 냈다. 0이 되면 적 턴이 온다(true).</summary>
        public bool CountDown()
        {
            if (RemainingCount > 0) RemainingCount--;
            return RemainingCount == 0;
        }

        /// <summary>패스: 남은 카운트와 상관없이 즉시 적 턴.</summary>
        public void Pass() => RemainingCount = 0;

        internal void Delay(int amount) => RemainingCount += amount;

        /// <summary>
        /// 예고된 카드를 차례로 내 한 턴을 처리하고, 남은 카운트를 리필 패턴의 다음 값으로 채운 뒤 다음 턴 카드를 예고한다.
        /// </summary>
        /// <param name="playerBlock">적 턴 시작 때의 PlayerBlock(적 카드의 「상대 방어도」, 먼저 피해를 막는다).</param>
        /// <param name="damageFromHits">타격 합 S에서 최종 피해(ceil(S × 레버리지))를 만드는 함수. null이면 S 그대로.</param>
        public EnemyTurnResult TakeTurn(BigInteger playerBlock = default, Func<BigInteger, BigInteger> damageFromHits = null, BattleState battle = null)
        {
            if (playerBlock.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(playerBlock));

            // 6-2: 적 방어도는 행동 시작 때 0이고, 적 카드의 「상대 방어도」는 아직 깎이지 않은 PlayerBlock이다.
            var side = new EnemySide(definition.DiceFaces, random, playerBlock) { Battle = battle };
            var plays = new List<EnemyCardPlay>(forecast.Count);
            foreach (int index in forecast)
            {
                var card = definition.Cards[index];
                if (!side.Defeated) plays.Add(new EnemyCardPlay(card, CardEvaluator.Resolve(card, side)));
                discard.Add(index);
            }

            BigInteger hitTotal = plays.Aggregate(BigInteger.Zero, (sum, play) => sum + play.HitTotal);
            BigInteger damage = damageFromHits == null ? hitTotal : damageFromHits(hitTotal);
            BigInteger blocked = BigInteger.Min(playerBlock, damage);

            forecast.Clear();
            int turn = TurnsTaken++;
            RemainingCount = CurrentRefill.ValueAt(TurnsTaken - refillOffset);
            PlanForecast();
            return new EnemyTurnResult(turn, plays.AsReadOnly(), damage, blocked, side.OwnBlock, RemainingCount, Forecast);
        }

        /// <summary>
        /// 보스 단계 전환(인력 50 % 이하, 한 번). 연속 제출 보너스는 다음에 정하는 예고부터(이미 정한 예고는 그대로),
        /// 리필 교체는 즉시: 남은 카운트를 새 패턴 첫 값 이하로 줄이고 이후 채우기에 쓴다.
        /// </summary>
        public bool ApplyPhase()
        {
            if (phaseApplied) return false;
            phaseApplied = true;
            if (definition.PhaseRefill != null)
            {
                refillOffset = TurnsTaken;
                RemainingCount = Math.Min(RemainingCount, definition.PhaseRefill.ValueAt(0));
            }
            return true;
        }

        private int refillOffset;

        private EnemyRefillPattern CurrentRefill =>
            phaseApplied && definition.PhaseRefill != null ? definition.PhaseRefill : definition.Refill;

        private void PlanForecast()
        {
            int count = definition.Plays.ValueAt(TurnsTaken) + (phaseApplied ? definition.PhasePlayBonus : 0);
            count = Math.Min(count, EnemyPlayPattern.MaxCardsPerTurn + definition.PhasePlayBonus);
            for (int index = 0; index < count; index++)
                forecast.Add(DrawNext());
        }

        private int DrawNext()
        {
            int picked = -1;
            if (lastDrawnId != null)
            {
                foreach (var chain in definition.Chains)
                {
                    if (chain.From != lastDrawnId) continue;
                    picked = Take(draw, chain.To);
                    if (picked < 0) picked = Take(discard, chain.To);
                    break;
                }
            }

            if (picked < 0)
            {
                if (draw.Count == 0)
                    Reshuffle();
                picked = draw[0];
                draw.RemoveAt(0);
            }

            lastDrawnId = definition.Cards[picked].Id;
            lastDrawnPosition = picked;
            return picked;
        }

        private int Take(List<int> pile, string cardId)
        {
            int position = pile.FindIndex(index => definition.Cards[index].Id == cardId);
            if (position < 0) return -1;
            int picked = pile[position];
            pile.RemoveAt(position);
            return picked;
        }

        private void Reshuffle()
        {
            if (discard.Count == 0)
                throw new InvalidOperationException("The enemy deck has no card left to draw.");
            draw.AddRange(discard);
            discard.Clear();
            if (definition.Order == EnemyCardOrder.Shuffle)
                Shuffle(draw);
            else
            {
                draw.Sort(); // 덱 순서: 표에 적힌 순서로 다시
                // T131: 연쇄 없는 덱 순서 행은 표 순서를 끝없이 이어 간다 — 마지막으로 뽑은 표 위치 다음부터 돌려 쌓는다(이미 예고에 뽑은
                // 카드는 버린 더미에 없으므로 그 위치 다음으로 가장 가까운 카드부터). 연쇄가 있는 행은 연쇄가 뽑는 순서를 깨므로 기존대로 표 앞부터다(④).
                if (definition.Chains.Count == 0)
                {
                    int start = draw.FindIndex(position => position > lastDrawnPosition);
                    if (start > 0)
                    {
                        var head = draw.GetRange(0, start);
                        draw.RemoveRange(0, start);
                        draw.AddRange(head);
                    }
                }
            }
        }

        private void Shuffle(List<int> pile)
        {
            for (int index = pile.Count - 1; index > 0; index--)
            {
                int other = random.Next(index + 1);
                (pile[index], pile[other]) = (pile[other], pile[index]);
            }
        }
    }

    /// <summary>
    /// 적 편(<see cref="ICardSide"/>): 굴림은 행의 면 + 전투 난수, 자기 방어도는 적 방어도(턴 시작 0), 상대 방어도는 PlayerBlock(읽기만),
    /// 피해는 턴 타격 합에 모으므로 막힘 미정(<see cref="CardDamageOutcome.Pending"/>)이고 카드는 도중에 끝나지 않는다. 보스 강화는 0.
    /// 한 적 턴의 카드들이 한 편 객체를 공유해 방어도가 카드 사이로 이어진다.
    /// </summary>
    internal sealed class EnemySide : ICardSide
    {
        private readonly IReadOnlyList<IReadOnlyList<int>> diceFaces;
        private readonly Random random;

        public BigInteger OwnBlock { get; set; }
        public BigInteger OpponentBlock { get; }

        internal BattleState Battle { get; set; }
        internal bool Defeated => Battle != null && Battle.EnemyManpower <= 0;
        internal bool Sealed(int index) => Battle != null && (Battle.Foe.Sealed & (1 << index)) != 0;
        internal int Weak => Battle?.Foe.Weak ?? 0;

        internal void FinishRoll(bool attack)
        {
            if (Battle != null) OwnBlock = Battle.FinishEnemyRoll(OwnBlock,attack);
        }

        public EnemySide(IReadOnlyList<IReadOnlyList<int>> diceFaces, Random random, BigInteger playerBlock)
        {
            this.diceFaces = diceFaces;
            this.random = random;
            OpponentBlock = playerBlock;
        }

        public BigInteger Roll(int die)
        {
            var faces = diceFaces[die - 1];
            int rolled = faces[random.Next(faces.Count)];
            if (Battle == null || (Battle.Foe.Luck == 0 && Battle.Foe.Unluck == 0)) return rolled;
            return Battle.Foe.Fix(rolled, faces.Min(), faces.Max());
        }

        public IReadOnlyList<BigInteger> Faces(int die) =>
            Array.AsReadOnly(diceFaces[die - 1].Select(face => (BigInteger)face).ToArray());

        public int RandomInclusive(int min, int max) => min + random.Next(max - min + 1);

        public CardDamageOutcome Damage(BigInteger amount) => CardDamageOutcome.Pending;

        public BigInteger BasicBonus(CardDieKind kind) => BigInteger.Zero;
    }
}
