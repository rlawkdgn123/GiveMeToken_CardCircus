using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Dice
{
    public static partial class DiceModification
    {
        public static bool RequiresFaceSelection(int productId)
        {
            var effect = GetRule(productId).Effect;
            return effect == Effect.Selected || effect == Effect.SelectedGamble;
        }

        // An omitted face checks whether the offer is eligible on the die as a whole.
        public static bool IsEligible(int productId, SixSidedDie die, int? faceIndex = null)
        {
            return Resolve(productId, die, faceIndex, null) != null;
        }

        // All current stochastic rules have an integral mean change in the total across six faces.
        public static BigInteger ExpectedTotalChange(int productId, SixSidedDie die, int? faceIndex = null)
        {
            var preview = Resolve(productId, die, faceIndex, null);
            if (preview == null)
                throw new InvalidOperationException("An ineligible modification has no expected growth.");

            return preview.Total - die.Total;
        }

        /// <summary>
        /// 상점 미리보기용 개조 후 주사위(ART_BIBLE 6.6, 현재 면 → 개조 후 면). 결과가 정해진 개조면 구매 결과와 같은
        /// 주사위를, 결과가 난수에 달린 개조이거나 자격이 없거나 면 선택 상품에 면이 없으면 null을 준다.
        /// 계산은 TryApply와 같은 규칙(Resolve)이다. 화면은 이 값을 그대로 표시하고 규칙을 다시 계산하지 않는다.
        /// </summary>
        public static SixSidedDie PreviewFaces(int productId, SixSidedDie die, int? faceIndex = null)
        {
            if (die == null)
                throw new ArgumentNullException(nameof(die));
            if (!HasFixedOutcome(productId) || (RequiresFaceSelection(productId) && !faceIndex.HasValue))
                return null;

            return Resolve(productId, die, faceIndex, null);
        }

        /// <summary>개조 결과가 난수 없이 정해지는지(같은 주사위·면이면 늘 같은 결과).</summary>
        public static bool HasFixedOutcome(int productId)
        {
            Rule rule = GetRule(productId);
            switch (rule.Effect)
            {
                case Effect.Random:
                    return rule.Count >= SixSidedDie.FaceCount; // 모든 면을 고르면 고르는 순서와 상관없다
                case Effect.RandomGamble:
                case Effect.RandomSacrifice:
                case Effect.Redistribute:
                    return false;
                case Effect.LowestGamble:
                case Effect.HighestGamble:
                case Effect.SelectedGamble:
                    return rule.Amount == rule.Bonus; // 폭이 0이면 결과가 하나다
                default:
                    return true;
            }
        }

        public static bool TryApply(int productId, SixSidedDie die, int? faceIndex, Random random,
            out SixSidedDie result)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (die == null)
                throw new ArgumentNullException(nameof(die));
            if (RequiresFaceSelection(productId) && !faceIndex.HasValue)
            {
                result = die;
                return false;
            }

            var resolved = Resolve(productId, die, faceIndex, random);
            result = resolved ?? die;
            return resolved != null;
        }

        private static SixSidedDie Resolve(int productId, SixSidedDie die, int? faceIndex, Random random)
        {
            if (die == null)
                throw new ArgumentNullException(nameof(die));

            Rule rule = GetRule(productId);
            bool selectsFace = RequiresFaceSelection(productId);
            if (faceIndex.HasValue && (!selectsFace || faceIndex.Value < 0 || faceIndex.Value >= SixSidedDie.FaceCount))
                return null;

            var faces = die.Faces;
            var values = faces.ToArray();
            switch (rule.Effect)
            {
                case Effect.Random:
                    Add(values, Sample(Indices, rule.Count, random), rule.Amount);
                    break;
                case Effect.Lowest:
                    Add(values, OrderedIndices(faces, false).Take(rule.Count), rule.Amount);
                    break;
                case Effect.Highest:
                    Add(values, OrderedIndices(faces, true).Take(rule.Count), rule.Amount);
                    break;
                case Effect.BothExtremes:
                    int high = Extreme(faces, true);
                    values[high] += rule.Amount;
                    values[Extreme(faces, false, high)] += rule.Amount;
                    break;
                case Effect.RandomGamble:
                    values[Pick(Indices, random)] += Gamble(rule, random);
                    break;
                case Effect.LowestGamble:
                    values[Extreme(faces, false)] += Gamble(rule, random);
                    break;
                case Effect.HighestGamble:
                    values[Extreme(faces, true)] += Gamble(rule, random);
                    break;
                case Effect.BoostMatching:
                    Add(values, Indices.Where(index => Matches(faces, index, rule.Condition)), rule.Amount);
                    break;
                case Effect.SacrificeToHighest:
                case Effect.SacrificeToLowest:
                    if (!Sacrifice(faces, values, rule))
                        return null;
                    break;
                case Effect.RandomSacrifice:
                    var eligibleDonors = Indices.Where(index => faces[index] >= rule.Amount).ToArray();
                    if (eligibleDonors.Length == 0)
                        return null;

                    int donor = Pick(eligibleDonors, random);
                    int recipient = Pick(Indices.Where(index => index != donor).ToArray(), random);
                    values[donor] -= rule.Amount;
                    values[recipient] += rule.Bonus;
                    break;
                case Effect.Transfer:
                    if (!Transfer(faces, values, rule))
                        return null;
                    break;
                case Effect.ConcentrateOnHighest:
                case Effect.ConcentrateOnLowest:
                    Concentrate(faces, values, rule);
                    break;
                case Effect.ConvertMatching:
                    foreach (int index in Indices)
                    {
                        if (Matches(faces, index, rule.Condition))
                            values[index] += rule.Bonus;
                        else if (faces[index] > 0)
                            values[index] -= rule.Amount;
                    }
                    break;
                case Effect.ConvertLowGroup:
                case Effect.ConvertHighGroup:
                    ConvertGroup(faces, values, rule);
                    break;
                case Effect.Selected:
                    values[faceIndex.GetValueOrDefault()] += rule.Amount;
                    break;
                case Effect.SelectedGamble:
                    values[faceIndex.GetValueOrDefault()] += Gamble(rule, random);
                    break;
                case Effect.BoostDistinct:
                    if (faces.Distinct().Count() != faces.Count)
                        return null;

                    Add(values, Indices, rule.Amount);
                    break;
                case Effect.Replace:
                    foreach (int index in Indices.Where(index => faces[index] == rule.Amount))
                        values[index] = rule.Bonus;
                    break;
                case Effect.Consecutive:
                    if (die.Total < rule.Threshold)
                        return null;

                    BigInteger first = CeilingDivide(die.Total - rule.Threshold, faces.Count);
                    foreach (int index in Indices)
                        values[index] = first + index;
                    break;
                case Effect.Polarize:
                    if (die.Total < rule.Threshold)
                        return null;

                    Array.Fill(values, new BigInteger(rule.Amount));
                    values[values.Length - 1] = die.Total - rule.Threshold;
                    break;
                case Effect.AverageAll:
                    AverageGroup(faces, values, 0, faces.Count);
                    break;
                case Effect.AverageGroups:
                    AverageGroup(faces, values, 0, rule.Count);
                    AverageGroup(faces, values, rule.Count, faces.Count - rule.Count);
                    break;
                case Effect.Redistribute:
                    if (random == null)
                        values[0] += rule.Amount;
                    else
                        values = DistributeUniformly(die.Total + rule.Amount, random);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(productId));
            }

            Array.Sort(values);
            return values.SequenceEqual(faces) ? null : new SixSidedDie(values);
        }

        private static readonly int[] Indices = Enumerable.Range(0, SixSidedDie.FaceCount).ToArray();

        private static IEnumerable<int> OrderedIndices(IReadOnlyList<BigInteger> faces, bool highestFirst)
        {
            // The original index is the tie-breaker even when looking for high faces.
            return highestFirst ? Indices.OrderByDescending(index => faces[index]) : Indices;
        }

        private static int Extreme(IReadOnlyList<BigInteger> faces, bool high, int excluded = -1)
        {
            return OrderedIndices(faces, high).First(index => index != excluded);
        }

        private static bool Matches(IReadOnlyList<BigInteger> faces, int index, Condition condition)
        {
            BigInteger value = faces[index];
            switch (condition)
            {
                case Condition.All: return true;
                case Condition.Odd: return !value.IsEven;
                case Condition.Even: return value.IsEven;
                case Condition.Low: return value == faces[0];
                case Condition.High: return value == faces[faces.Count - 1];
                case Condition.MultipleOfThree: return value % 3 == 0;
                case Condition.Repeated: return faces.Count(face => face == value) > 1;
                case Condition.Unique: return faces.Count(face => face == value) == 1;
                default: throw new ArgumentOutOfRangeException(nameof(condition));
            }
        }

        private static bool Sacrifice(IReadOnlyList<BigInteger> faces, BigInteger[] values, Rule rule)
        {
            bool recipientIsHigh = rule.Effect == Effect.SacrificeToHighest;
            int recipient = Extreme(faces, recipientIsHigh);
            var donors = OrderedIndices(faces, !recipientIsHigh)
                .Where(index => index != recipient && faces[index] >= rule.Amount)
                .Take(rule.Count).ToArray();
            if (donors.Length != rule.Count)
                return false;

            Add(values, donors, -rule.Amount);
            values[recipient] += rule.Bonus;
            return true;
        }

        private static bool Transfer(IReadOnlyList<BigInteger> faces, BigInteger[] values, Rule rule)
        {
            int recipient = Extreme(faces, true);
            var donors = Indices.Where(index => index != recipient && faces[index] > rule.Threshold)
                .Take(rule.Count).ToArray();
            if (donors.Length != rule.Count)
                return false;

            foreach (int donor in donors)
            {
                values[recipient] += faces[donor] - rule.Threshold;
                values[donor] = rule.Threshold;
            }

            values[recipient] += rule.Bonus;
            return true;
        }

        private static void Concentrate(IReadOnlyList<BigInteger> faces, BigInteger[] values, Rule rule)
        {
            int recipient = Extreme(faces, rule.Effect == Effect.ConcentrateOnHighest);
            foreach (int donor in Indices)
            {
                if (donor != recipient && faces[donor] >= rule.Amount && Matches(faces, donor, rule.Condition))
                {
                    values[donor] -= rule.Amount;
                    values[recipient] += rule.Bonus;
                }
            }
        }

        private static void ConvertGroup(IReadOnlyList<BigInteger> faces, BigInteger[] values, Rule rule)
        {
            foreach (int index in Indices)
            {
                bool lowerGroup = index < rule.Count;
                bool subtract = lowerGroup == (rule.Effect == Effect.ConvertLowGroup);
                if (!subtract)
                    values[index] += rule.Bonus;
                else if (faces[index] > 0)
                    values[index] -= rule.Amount;
            }
        }

        private static void AverageGroup(IReadOnlyList<BigInteger> faces, BigInteger[] values, int start, int count)
        {
            var group = Enumerable.Range(start, count);
            BigInteger sum = group.Aggregate(BigInteger.Zero, (total, index) => total + faces[index]);
            BigInteger average = CeilingDivide(sum, count);
            foreach (int index in group)
                values[index] = average;
        }

        private static BigInteger CeilingDivide(BigInteger nonnegative, int denominator)
        {
            return (nonnegative + denominator - 1) / denominator;
        }

        private static void Add(BigInteger[] values, IEnumerable<int> indices, int amount)
        {
            foreach (int index in indices)
                values[index] += amount;
        }

        private static int Pick(IReadOnlyList<int> candidates, Random random)
        {
            return candidates[random == null ? 0 : random.Next(candidates.Count)];
        }

        private static int[] Sample(int[] candidates, int count, Random random)
        {
            if (random == null)
                return candidates.Take(count).ToArray();

            var pool = (int[])candidates.Clone();
            for (int index = 0; index < count; index++)
            {
                int other = random.Next(index, pool.Length);
                (pool[index], pool[other]) = (pool[other], pool[index]);
            }

            return pool.Take(count).ToArray();
        }

        private static int Gamble(Rule rule, Random random)
        {
            return random == null ? (rule.Amount + rule.Bonus) / 2 : random.Next(rule.Amount, rule.Bonus + 1);
        }

        private static BigInteger[] DistributeUniformly(BigInteger total, Random random)
        {
            // Choosing five uniformly placed bars among the stars gives each ordered composition one ticket.
            int barCount = SixSidedDie.FaceCount - 1;
            BigInteger length = total + barCount;
            var chosen = new HashSet<BigInteger>();
            for (BigInteger position = length - barCount; position < length; position++)
            {
                BigInteger candidate = NextBelow(random, position + 1);
                if (!chosen.Add(candidate))
                    chosen.Add(position);
            }

            var bars = chosen.OrderBy(value => value).ToArray();
            var values = new BigInteger[SixSidedDie.FaceCount];
            BigInteger previous = -1;
            for (int index = 0; index < bars.Length; index++)
            {
                values[index] = bars[index] - previous - 1;
                previous = bars[index];
            }

            values[values.Length - 1] = length - previous - 1;
            return values;
        }

        private static BigInteger NextBelow(Random random, BigInteger exclusive)
        {
            if (exclusive <= int.MaxValue)
                return random.Next((int)exclusive);

            byte[] bound = (exclusive - BigInteger.One).ToByteArray();
            int highestByte = bound.Length - 1;
            if (bound[highestByte] == 0)
                highestByte--;

            int mask = bound[highestByte];
            mask |= mask >> 1;
            mask |= mask >> 2;
            mask |= mask >> 4;
            var bytes = new byte[highestByte + 2];
            BigInteger value;
            do
            {
                random.NextBytes(bytes);
                bytes[highestByte] &= (byte)mask;
                bytes[highestByte + 1] = 0;
                value = new BigInteger(bytes);
            }
            while (value >= exclusive);

            return value;
        }
    }
}
