using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;

namespace Game.App.Simulation
{
    public sealed class CombatBenchmarkResult
    {
        public int Trials { get; }
        public int Wins { get; }
        public int WinWithinTwoCards { get; }
        public int PhaseTransitions { get; }
        public int ObjectiveSuccesses { get; }
        public int Defeats { get; }
        public int Capped { get; }
        public int Stalled { get; }
        public long TotalCardsSubmitted { get; }
        public long TotalCardsResolved { get; }
        public BigInteger TotalIncomingDamage { get; }
        public BigInteger TotalCardDamage { get; }
        public BigInteger TotalCardCost { get; }
        public BigInteger TotalRewards { get; }
        public BigInteger TotalNetHealthDelta { get; }
        public BigInteger TotalWinningNetHealthDelta { get; }
        public BigInteger IncomingDamageP50 { get; }
        public BigInteger IncomingDamageP90 { get; }
        public BigInteger IncomingDamageP99 { get; }
        public BigInteger MaxIncomingDamage { get; }
        public IReadOnlyList<int> IncomingDamageBands { get; }
        public double MeanCardsSubmitted => (double)TotalCardsSubmitted / Trials;
        public double MeanIncomingDamage => (double)TotalIncomingDamage / Trials;
        public double MeanNetHealthDelta => (double)TotalNetHealthDelta / Trials;
        public double MeanCardDamage => TotalCardsResolved == 0 ? 0 : (double)TotalCardDamage / TotalCardsResolved;
        public double? MeanWinningNetHealthDelta => Wins == 0 ? null : (double)TotalWinningNetHealthDelta / Wins;

        /// <summary>적 덱 행(N40)의 적 턴 수 합. 0이면 다양성 지표가 없다(공격 주사위 적).</summary>
        public long EnemyTurns { get; }

        /// <summary>T95 턴당 장수 분포: 인덱스 n = 한 턴에 n장 낸 턴의 비율(1~4, 4는 보스 전환 +1).</summary>
        public IReadOnlyList<double> EnemyTurnCardShare { get; }

        /// <summary>T95 전투당 실제로 낸 서로 다른 카드 id 수의 평균(적 턴이 있었던 전투 기준).</summary>
        public double MeanDistinctEnemyCards { get; }

        /// <summary>T95 전투당 실제로 나온 턴당 장수 값 수(1·2·3·4장 중 한 번이라도 낸 값의 수)의 평균(적 턴이 있었던 전투 기준).</summary>
        public double MeanDistinctTurnSizes { get; }

        /// <summary>T95 적 한 턴의 타격 합 S의 변동계수(표준편차 ÷ 평균, 레버리지 전). 턴이 없거나 평균 0이면 0.</summary>
        public double TurnHitCv { get; }

        /// <summary>T95 최대 S ÷ 평균 S(레버리지 전).</summary>
        public double MaxOverMeanTurnHit { get; }

        internal CombatBenchmarkResult(IReadOnlyList<CombatBenchmarkTrial> trials)
        {
            Trials = trials.Count;
            var incoming = new BigInteger[Trials];
            var damageBands = new int[5];
            var turnsByCount = new long[5];
            int battlesWithTurns = 0;
            long distinctSum = 0;
            long turnSizeSum = 0;
            double hitSum = 0, hitSumSquares = 0, hitMax = 0;
            for (int index = 0; index < Trials; index++)
            {
                var trial = trials[index];
                if (trial.Status == BattleStatus.Won)
                {
                    Wins++;
                    if (trial.CardsSubmitted <= 2)
                        WinWithinTwoCards++;
                    TotalWinningNetHealthDelta += trial.NetHealthDelta;
                }
                else if (trial.Status == BattleStatus.Dead)
                    Defeats++;
                else if (trial.Stalled)
                    Stalled++;
                else
                    Capped++;

                if (trial.PhaseChanged)
                    PhaseTransitions++;
                if (trial.ObjectiveMet)
                    ObjectiveSuccesses++;
                TotalCardsSubmitted += trial.CardsSubmitted;
                TotalCardsResolved += trial.CardsResolved;
                TotalIncomingDamage += trial.IncomingDamage;
                TotalCardDamage += trial.CardDamage;
                TotalCardCost += trial.CardCost;
                TotalRewards += trial.Rewards;
                TotalNetHealthDelta += trial.NetHealthDelta;
                incoming[index] = trial.IncomingDamage;
                damageBands[DamageBand(trial.IncomingDamage)]++;
                if (trial.EnemyTurns > 0)
                {
                    EnemyTurns += trial.EnemyTurns;
                    turnsByCount[1] += trial.TurnsOf1;
                    turnsByCount[2] += trial.TurnsOf2;
                    turnsByCount[3] += trial.TurnsOf3;
                    turnsByCount[4] += trial.TurnsOf4;
                    battlesWithTurns++;
                    distinctSum += trial.DistinctEnemyCards;
                    turnSizeSum += trial.DistinctTurnSizes;
                    hitSum += trial.TurnHitSum;
                    hitSumSquares += trial.TurnHitSumSquares;
                    hitMax = Math.Max(hitMax, trial.TurnHitMax);
                }
            }

            EnemyTurnCardShare = Array.AsReadOnly(turnsByCount.Select(count => EnemyTurns == 0 ? 0 : (double)count / EnemyTurns).ToArray());
            MeanDistinctEnemyCards = battlesWithTurns == 0 ? 0 : (double)distinctSum / battlesWithTurns;
            MeanDistinctTurnSizes = battlesWithTurns == 0 ? 0 : (double)turnSizeSum / battlesWithTurns;
            double meanHit = EnemyTurns == 0 ? 0 : hitSum / EnemyTurns;
            if (meanHit > 0)
            {
                double variance = Math.Max(0, hitSumSquares / EnemyTurns - meanHit * meanHit);
                TurnHitCv = Math.Sqrt(variance) / meanHit;
                MaxOverMeanTurnHit = hitMax / meanHit;
            }

            Array.Sort(incoming);
            IncomingDamageP50 = NearestRank(incoming, 50);
            IncomingDamageP90 = NearestRank(incoming, 90);
            IncomingDamageP99 = NearestRank(incoming, 99);
            MaxIncomingDamage = incoming[Trials - 1];
            IncomingDamageBands = Array.AsReadOnly(damageBands);
        }

        private static BigInteger NearestRank(BigInteger[] sorted, int percentile)
        {
            int rank = (int)(((long)sorted.Length * percentile + 99) / 100);
            return sorted[rank - 1];
        }

        private static int DamageBand(BigInteger damage)
        {
            if (damage.IsZero)
                return 0;
            if (damage < 10)
                return 1;
            if (damage < 20)
                return 2;
            return damage < 30 ? 3 : 4;
        }
    }

    internal struct CombatBenchmarkTrial
    {
        public BattleStatus Status;
        public bool Stalled;
        public bool PhaseChanged;
        public bool ObjectiveMet;
        public int CardsSubmitted;
        public int CardsResolved;
        public BigInteger IncomingDamage;
        public BigInteger CardDamage;
        public BigInteger CardCost;
        public BigInteger Rewards;
        public BigInteger NetHealthDelta;

        // N40·T95 적 덱 다양성(적 덱 행만): 턴 수, 턴당 장수별 턴 수, 실제로 낸 서로 다른 카드 수, 턴 타격 합 S의 합·제곱합·최대.
        public int EnemyTurns;
        public int TurnsOf1;
        public int TurnsOf2;
        public int TurnsOf3;
        public int TurnsOf4;
        public int DistinctEnemyCards;
        public int DistinctTurnSizes; // 전투당 TurnsOf1~4 중 0이 아닌 개수(실제로 나온 턴당 장수 값 수)
        public double TurnHitSum;
        public double TurnHitSumSquares;
        public double TurnHitMax;
    }
}
