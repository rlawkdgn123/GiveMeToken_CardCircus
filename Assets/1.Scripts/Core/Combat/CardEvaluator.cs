using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>
    /// 플레이어·적 공용 카드 평가기(CARD_SET_1 6-1, t105-boundary). <see cref="Resolve"/> 하나가 6-1 순서
    /// (굴림 → 예약 보정 → before → 결과 → after → 재사용)를 1번부터 k번 주사위까지 처리한다. 편(<see cref="ICardSide"/>)마다
    /// 다른 것(굴림·면·난수·방어도·피해·보스 강화)은 경계로만 들어오고, 효과 해석은 여기에만 있다.
    ///
    /// 처리 요약:
    /// <list type="bullet">
    /// <item>눈은 매 변경 뒤 0 미만이면 0이다. 0 결과도 피해 1회(<c>Damage(0)</c>)·방어도 +0이다.</item>
    /// <item>대상이 뒤 주사위면 예약 보정(쌓인 순서대로 적용), k 밖이면 무시한다.</item>
    /// <item>재굴림은 새로 굴려 원래 눈을 바꾸고 2단계부터 다시(예약 보정 다시 적용). 횟수는 주사위마다 이 카드 사용 안에서 센다.
    /// 이미 한 부수 효과(뒤 주사위 예약, 방어도 변경)는 되돌리지 않는다(재굴림과 부수 효과를 함께 쓰는 카드는 없다).</item>
    /// <item>재사용은 결과·after 뒤에 예약 횟수만큼 1단계부터 다시(새로 굴림). <c>firstUseOnly</c>는 재사용 중 판정하지 않는다.
    /// 다른 주사위(마지막) 재사용 예약은 그 주사위의 첫 사용이 끝난 뒤에 실행된다.</item>
    /// <item><see cref="CardDamageOutcome.Continue"/>가 false면(상대 인력 0 이하) 남은 주사위·after·재사용 없이 끝낸다.</item>
    /// </list>
    /// </summary>
    public static class CardEvaluator
    {
        public const int DiceCount = 4;

        public static CardEvaluation Resolve(CardDefinition card, ICardSide side)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if (side == null)
                throw new ArgumentNullException(nameof(side));

            return new Run(card, side).Execute();
        }

        private enum Signal
        {
            None,
            Reroll,
            Stop
        }

        private readonly struct Reservation
        {
            public CardOpKind Kind { get; }
            public BigInteger Value { get; }
            public CardRound Round { get; }

            public Reservation(CardOpKind kind, BigInteger value, CardRound round)
            {
                Kind = kind;
                Value = value;
                Round = round;
            }
        }

        private static BigInteger ApplyEye(BigInteger eye, CardOpKind kind, BigInteger value, CardRound round)
        {
            BigInteger result;
            switch (kind)
            {
                case CardOpKind.Add: result = eye + value; break;
                case CardOpKind.Sub: result = eye - value; break;
                case CardOpKind.Mul: result = eye * value; break;
                case CardOpKind.Set: result = value; break;
                case CardOpKind.Half: result = round == CardRound.Ceil ? (eye + 1) / 2 : eye / 2; break;
                default: throw new InvalidOperationException($"'{kind}' does not change an eye.");
            }

            return result.Sign < 0 ? BigInteger.Zero : result;
        }

        private static BigInteger NonNegative(BigInteger value) => value.Sign < 0 ? BigInteger.Zero : value;

        private sealed class Run
        {
            private readonly CardDefinition card;
            private readonly ICardSide side;
            private BigInteger resultAdjustment;
            private readonly int k;

            private readonly BigInteger[] orig;
            private readonly BigInteger[] cur;
            private readonly BigInteger[] lost;
            private readonly bool[] rolled;
            private readonly List<Reservation>[] pending;
            private readonly int[] usedReuse;
            private readonly int[] pendingReuse;
            private readonly int[] rerollsUsed;

            private readonly List<CardRecord> entries = new List<CardRecord>();

            private BigInteger damageDealt;
            private BigInteger blockedTotal;
            private BigInteger unblockedTotal;
            private BigInteger blockGained;
            private BigInteger blockLost;
            private BigInteger blockedThisCard;
            private BigInteger unblockedThisDie;
            private bool outcomeUnknown;
            private bool resultOutcomeUnknown;
            private bool stopped;
            private bool stoppedEarly;

            private int d;          // 지금 처리 중인 주사위(0부터)
            private int useIndex;   // 그 주사위의 몇 번째 사용(0 = 첫 사용)

            public Run(CardDefinition card, ICardSide side)
            {
                this.card = card;
                this.side = side;
                k = card.DiceCount;
                orig = new BigInteger[k];
                cur = new BigInteger[k];
                lost = new BigInteger[k];
                rolled = new bool[k];
                pending = new List<Reservation>[k];
                for (int index = 0; index < k; index++)
                    pending[index] = new List<Reservation>();
                usedReuse = new int[k];
                pendingReuse = new int[k];
                rerollsUsed = new int[k];
            }

            public CardEvaluation Execute()
            {
                for (d = 0; d < k && !stopped; d++)
                    RunDie();

                return new CardEvaluation(card, entries, damageDealt, blockedTotal, unblockedTotal, !outcomeUnknown,
                    blockGained, blockLost, side.OwnBlock, side.OpponentBlock, stoppedEarly);
            }

            private void RunDie()
            {
                if (side is EnemySide foe && (foe.Defeated || foe.Sealed(d))) return;
                useIndex = 0;
                while (true)
                {
                    RunUse();
                    if (stopped)
                        return;
                    if (pendingReuse[d] <= 0 || (side is EnemySide opponent && opponent.Defeated))
                        return;

                    pendingReuse[d]--;
                    usedReuse[d]++;
                    useIndex++;
                }
            }

            // ---- 사용 1회 ----

            private void RunUse()
            {
                var die = card.Dice[d];
                var rolls = new List<BigInteger>();
                var rerolls = new List<CardReroll>();
                BigInteger original = RollDie(die, rolls);
                rolled[d] = true;

                while (true)
                {
                    orig[d] = original;
                    resultAdjustment = BigInteger.Zero;
                    cur[d] = original;
                    lost[d] = BigInteger.Zero;
                    foreach (var reservation in pending[d])
                        cur[d] = ApplyEye(cur[d], reservation.Kind, reservation.Value, reservation.Round);

                    var signal = RunEffects(die, CardPhase.Before);
                    if (signal == Signal.Reroll)
                    {
                        (side as EnemySide)?.FinishRoll(false);
                        var rerollRolls = new List<BigInteger>();
                        BigInteger next = RollDie(die, rerollRolls);
                        rerolls.Add(new CardReroll(original, next, rerollRolls));
                        original = next;
                        continue;
                    }

                    if (signal == Signal.Stop)
                    {
                        Record(new CardDieUse(d + 1, useIndex, die.Kind, rolls, rerolls, original, cur[d], false,
                            BigInteger.Zero, BigInteger.Zero, BigInteger.Zero, true));
                        return;
                    }

                    break;
                }

                BigInteger eye = cur[d];
                // 보존·예열은 눈을 바꾸지 않고 실제 피해·방어도 결과에만 더한다.
                var cycle = side as ICardCycleSide;
                BigInteger amount = eye + (cycle?.ResultBonus(d + 1) ?? BigInteger.Zero);
                if (card.IsBasic)
                    amount += side.BasicBonus(die.Kind);
                amount = NonNegative(amount + resultAdjustment - ((side as EnemySide)?.Weak ?? 0));

                unblockedThisDie = BigInteger.Zero;
                resultOutcomeUnknown = false;
                if (die.Kind == CardDieKind.Attack)
                {
                    var outcome = Hit(amount);
                    resultOutcomeUnknown = !outcome.BlockKnown;
                    if (outcome.BlockKnown)
                        unblockedThisDie = outcome.Unblocked;
                    Record(new CardDieUse(d + 1, useIndex, die.Kind, rolls, rerolls, original, eye, true, amount,
                        outcome.Blocked, outcome.Unblocked, outcome.BlockKnown));
                    if (!outcome.Continue)
                    {
                        Stop(AnyLater(die, CardPhase.After, -1));
                        return;
                    }
                }
                else
                {
                    side.OwnBlock = side.OwnBlock + amount;
                    blockGained += amount;
                    Record(new CardDieUse(d + 1, useIndex, die.Kind, rolls, rerolls, original, eye, true, amount,
                        BigInteger.Zero, BigInteger.Zero, true));
                }

                cycle?.AfterResult(d + 1);
                RunEffects(die, CardPhase.After);
                (side as EnemySide)?.FinishRoll(die.Kind == CardDieKind.Attack);
            }

            private BigInteger RollDie(CardDie die, List<BigInteger> record)
            {
                int count = die.Roll.RollCount;
                BigInteger chosen = default;
                for (int index = 0; index < count; index++)
                {
                    if (index > 0) (side as EnemySide)?.FinishRoll(false);
                    BigInteger value = side.Roll(d + 1);
                    if (value.Sign < 0)
                        throw new InvalidOperationException("A die roll cannot be negative.");
                    record?.Add(value);
                    if (index == 0 ||
                        (die.Roll.Mode == CardRollMode.MaxOf && value > chosen) ||
                        (die.Roll.Mode == CardRollMode.MinOf && value < chosen))
                        chosen = value;
                }

                return chosen;
            }

            private CardDamageOutcome Hit(BigInteger amount)
            {
                var outcome = side.Damage(amount);
                damageDealt += amount;
                if (outcome.BlockKnown)
                {
                    blockedTotal += outcome.Blocked;
                    unblockedTotal += outcome.Unblocked;
                    blockedThisCard += outcome.Blocked;
                }
                else
                {
                    outcomeUnknown = true;
                }

                return outcome;
            }

            // ---- 효과 ----

            private bool Applies(CardEffect effect, CardPhase phase) =>
                effect.Phase == phase && !(effect.FirstUseOnly && useIndex > 0);

            /// <summary>fromIndex 뒤에 이 단계에서 실행될 수 있는 효과가 더 있는가.</summary>
            private bool AnyLater(CardDie die, CardPhase phase, int fromIndex)
            {
                for (int index = fromIndex + 1; index < die.Effects.Count; index++)
                    if (Applies(die.Effects[index], phase))
                        return true;
                return false;
            }

            private void Stop(bool moreWork)
            {
                stopped = true;
                stoppedEarly = moreWork || d < k - 1 || pendingReuse[d] > 0;
            }

            private Signal RunEffects(CardDie die, CardPhase phase)
            {
                for (int e = 0; e < die.Effects.Count; e++)
                {
                    var effect = die.Effects[e];
                    if (!Applies(effect, phase))
                        continue;

                    var ops = effect.Condition == null || Test(effect.Condition) ? effect.Do : effect.Else;
                    for (int o = 0; o < ops.Count; o++)
                    {
                        var signal = Execute(ops[o]);
                        if (signal == Signal.Reroll)
                            return signal;
                        if (signal == Signal.Stop)
                        {
                            Stop(phase == CardPhase.Before || o < ops.Count - 1 || AnyLater(die, phase, e));
                            return signal;
                        }
                    }
                }

                return Signal.None;
            }

            private Signal Execute(CardOp op)
            {
                switch (op.Kind)
                {
                    case CardOpKind.ResultAdd:
                        resultAdjustment += Eval(op.Value);
                        return Signal.None;
                    case CardOpKind.Add:
                    case CardOpKind.Sub:
                    case CardOpKind.Mul:
                    case CardOpKind.Set:
                        ChangeEye(op.Target, op.Kind, Eval(op.Value), CardRound.Floor);
                        return Signal.None;
                    case CardOpKind.Half:
                        ChangeEye(op.Target, op.Kind, BigInteger.Zero, op.Round);
                        return Signal.None;
                    case CardOpKind.ExtraDamage:
                        return Damage(CardEventKind.ExtraDamage, NonNegative(Eval(op.Value)));
                    case CardOpKind.RandomDamage:
                        return Damage(CardEventKind.RandomDamage, side.RandomInclusive(op.Min, op.Max));
                    case CardOpKind.ExtraBlock:
                    {
                        BigInteger amount = NonNegative(Eval(op.Value));
                        BigInteger before = side.OwnBlock;
                        side.OwnBlock = before + amount;
                        blockGained += amount;
                        Record(new CardEvent(CardEventKind.ExtraBlock, d + 1, useIndex, amount, 0, 0, before, before + amount));
                        return Signal.None;
                    }
                    case CardOpKind.HalveBlock:
                    {
                        BigInteger before = side.OwnBlock;
                        BigInteger after = op.Round == CardRound.Ceil ? (before + 1) / 2 : before / 2;
                        side.OwnBlock = after;
                        blockLost += before - after;
                        Record(new CardEvent(CardEventKind.HalveBlock, d + 1, useIndex, before - after, 0, 0, before, after));
                        return Signal.None;
                    }
                    case CardOpKind.SpendBlock:
                    {
                        BigInteger before = side.OwnBlock;
                        BigInteger take = BigInteger.Min(op.Max, before);
                        side.OwnBlock = before - take;
                        blockLost += take;
                        Record(new CardEvent(CardEventKind.SpendBlock, d + 1, useIndex, take, 0, 0, before, before - take));
                        ChangeEye(op.Target, CardOpKind.Add, take, CardRound.Floor);
                        return Signal.None;
                    }
                    case CardOpKind.Reroll:
                        if (rerollsUsed[d] >= op.Max)
                            return Signal.None;
                        rerollsUsed[d]++;
                        return Signal.Reroll;
                    case CardOpKind.Reuse:
                        Reuse(op);
                        return Signal.None;
                    default:
                        throw new InvalidOperationException($"Unknown card result '{op.Kind}'.");
                }
            }

            /// <summary>모든 기록 항목은 여기서만 목록에 넣는다: 그 항목을 처리한 직후의 자기·상대 방어도를 함께 적는다(아트 A-002 R1).</summary>
            private void Record(CardRecord record)
            {
                record.OwnBlockAfter = side.OwnBlock;
                record.OpponentBlockAfter = side.OpponentBlock;
                entries.Add(record);
            }

            private Signal Damage(CardEventKind kind, BigInteger amount)
            {
                var outcome = Hit(amount);
                Record(new CardEvent(kind, d + 1, useIndex, amount, outcome.Blocked, outcome.Unblocked, 0, 0));
                return outcome.Continue ? Signal.None : Signal.Stop;
            }

            private void ChangeEye(CardTarget target, CardOpKind kind, BigInteger value, CardRound round)
            {
                foreach (int index in target.Resolve(d, k))
                {
                    if (index == d)
                    {
                        BigInteger before = cur[d];
                        cur[d] = ApplyEye(before, kind, value, round);
                        if (kind == CardOpKind.Set && before > cur[d])
                            lost[d] += before - cur[d];
                    }
                    else
                    {
                        pending[index].Add(new Reservation(kind, value, round));
                    }
                }
            }

            private void Reuse(CardOp op)
            {
                BigInteger times = Eval(op.Times);
                if (times.Sign <= 0)
                    return;

                foreach (int index in op.Target.Resolve(d, k))
                {
                    long room = op.Max - usedReuse[index];
                    long wanted = (long)BigInteger.Min(times, int.MaxValue) + pendingReuse[index];
                    pendingReuse[index] = (int)Math.Max(pendingReuse[index], Math.Min(wanted, room));
                }
            }

            // ---- 값 ----

            // 봉인된 주사위는 굴리지 않으므로 다른 주사위가 참조하면 눈 0으로 읽는다.
            private bool IsSealed(int index) => (side as EnemySide)?.Sealed(index) == true;

            private int Index(CardDieRef die)
            {
                int index = die.ResolveNumber(d + 1) - 1;
                if (index < 0 || index >= k || !(rolled[index] || IsSealed(index)))
                    throw new InvalidOperationException($"Card '{card.Id}' die {d + 1} refers to die {index + 1}, which is not rolled.");
                return index;
            }

            private BigInteger Eval(CardValue value)
            {
                switch (value.Kind)
                {
                    case CardValueKind.Const:
                        return value.Number;
                    case CardValueKind.Cur:
                        return cur[Index(value.Die)];
                    case CardValueKind.Orig:
                        return orig[Index(value.Die)];
                    case CardValueKind.FaceMax:
                        return Faces(value.Die).Max();
                    case CardValueKind.FaceMin:
                        return Faces(value.Die).Min();
                    case CardValueKind.FaceSpread:
                    {
                        var faces = Faces(value.Die);
                        return faces.Max() - faces.Min();
                    }
                    case CardValueKind.MinCur:
                        return value.Dice.Select(die => cur[Listed(die)]).Min();
                    case CardValueKind.SumOrig:
                        return value.Dice.Aggregate(BigInteger.Zero, (sum, die) => sum + orig[Listed(die)]);
                    case CardValueKind.CountCur:
                        return value.Dice.Count(die => cur[Listed(die)] == value.Number);
                    case CardValueKind.CountBelowSelf:
                    {
                        int count = 0;
                        for (int index = 0; index < d; index++)
                            if (rolled[index] && cur[index] < cur[d])
                                count++;
                        return count;
                    }
                    case CardValueKind.AbsDiff:
                        return BigInteger.Abs(Eval(value.Left) - Eval(value.Right));
                    case CardValueKind.Block:
                        return value.Side == CardBlockSide.Own ? side.OwnBlock : side.OpponentBlock;
                    case CardValueKind.LostSum:
                        return value.Dice.Aggregate(BigInteger.Zero, (sum, die) => sum + lost[Listed(die)]);
                    case CardValueKind.BlockedThisCard:
                        if (outcomeUnknown)
                            throw new InvalidOperationException($"Card '{card.Id}' reads blocked damage, which an enemy side cannot know.");
                        return blockedThisCard;
                    case CardValueKind.UnblockedThisDie:
                        if (resultOutcomeUnknown)
                            throw new InvalidOperationException($"Card '{card.Id}' reads unblocked damage, which an enemy side cannot know.");
                        return unblockedThisDie;
                    case CardValueKind.Half:
                    {
                        BigInteger half = Eval(value.Left);
                        BigInteger quotient = BigInteger.DivRem(half, 2, out BigInteger remainder);
                        if (remainder.Sign != 0 && ((half.Sign < 0) == (value.Round == CardRound.Floor)))
                            quotient += half.Sign < 0 ? -1 : 1;
                        return quotient;
                    }
                    case CardValueKind.Add:
                        return value.Operands.Aggregate(BigInteger.Zero, (sum, operand) => sum + Eval(operand));
                    case CardValueKind.Sub:
                        return Eval(value.Left) - Eval(value.Right);
                    case CardValueKind.Mul:
                        return value.Operands.Aggregate(BigInteger.One, (product, operand) => product * Eval(operand));
                    default:
                        throw new InvalidOperationException($"Unknown card value '{value.Kind}'.");
                }
            }

            private int Listed(int dieNumber)
            {
                int index = dieNumber - 1;
                if (index < 0 || index >= k || !(rolled[index] || IsSealed(index)))
                    throw new InvalidOperationException($"Card '{card.Id}' die {d + 1} lists die {dieNumber}, which is not rolled.");
                return index;
            }

            private IReadOnlyList<BigInteger> Faces(CardDieRef die)
            {
                int number = die.ResolveNumber(d + 1);
                if (number < 1 || number > k)
                    throw new InvalidOperationException($"Card '{card.Id}' die {d + 1} refers to die {number}, which is outside the card.");
                var faces = side.Faces(number);
                if (faces == null || faces.Count == 0)
                    throw new InvalidOperationException($"The side returned no faces for die {number}.");
                return faces;
            }

            // ---- 조건 ----

            private bool Test(CardCondition condition)
            {
                switch (condition.Kind)
                {
                    case CardConditionKind.Eq: return Eval(condition.Left) == Eval(condition.Right);
                    case CardConditionKind.Ne: return Eval(condition.Left) != Eval(condition.Right);
                    case CardConditionKind.Ge: return Eval(condition.Left) >= Eval(condition.Right);
                    case CardConditionKind.Le: return Eval(condition.Left) <= Eval(condition.Right);
                    case CardConditionKind.Gt: return Eval(condition.Left) > Eval(condition.Right);
                    case CardConditionKind.Lt: return Eval(condition.Left) < Eval(condition.Right);
                    case CardConditionKind.Odd: return !Eval(condition.Left).IsEven;
                    case CardConditionKind.Even: return Eval(condition.Left).IsEven;
                    case CardConditionKind.MulOf: return (Eval(condition.Left) % condition.Multiple).IsZero;
                    case CardConditionKind.Faces:
                        if (!condition.AllDice)
                            return FacesTest(Faces(condition.FaceDie), condition);
                        for (int number = 1; number <= k; number++)
                            if (!FacesTest(side.Faces(number), condition))
                                return false;
                        return true;
                    case CardConditionKind.All: return condition.Children.All(Test);
                    case CardConditionKind.Any: return condition.Children.Any(Test);
                    case CardConditionKind.Not: return !Test(condition.Children[0]);
                    case CardConditionKind.DistinctValues:
                    {
                        var values = condition.Values.Select(Eval).ToList();
                        return values.Distinct().Count() == values.Count;
                    }
                    default:
                        throw new InvalidOperationException($"Unknown card condition '{condition.Kind}'.");
                }
            }

            private static bool FacesTest(IReadOnlyList<BigInteger> faces, CardCondition condition)
            {
                switch (condition.FaceTest)
                {
                    case CardFaceTest.Distinct: return faces.Distinct().Count() == faces.Count;
                    case CardFaceTest.Same: return faces.Distinct().Count() == 1;
                    default:
                        return faces.OrderBy(face => face).SequenceEqual(condition.FaceSet.Select(face => (BigInteger)face).OrderBy(face => face));
                }
            }
        }
    }
}
