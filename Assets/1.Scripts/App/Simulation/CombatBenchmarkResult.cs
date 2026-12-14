using System;
using System.Collections.Generic;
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

        internal CombatBenchmarkResult(IReadOnlyList<CombatBenchmarkTrial> trials)
        {
            Trials = trials.Count;
            var incoming = new BigInteger[Trials];
            var damageBands = new int[5];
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
    }
}
