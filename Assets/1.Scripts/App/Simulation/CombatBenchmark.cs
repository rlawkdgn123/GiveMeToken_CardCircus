using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;

namespace Game.App.Simulation
{
    public sealed class CombatBenchmark
    {
        private readonly Dictionary<(CombatData Balance, CombatBuildSnapshot Build, BigInteger BaseBonus), CombatBenchmarkPolicy> policies =
            new Dictionary<(CombatData, CombatBuildSnapshot, BigInteger), CombatBenchmarkPolicy>();

        public CombatBenchmarkResult Measure(CombatData balance, EnemyDefinition enemy, int leverageTenths,
            IReadOnlyList<CombatBuildSnapshot> snapshots, int trials, int seed, BigInteger? startingHealth = null,
            BigInteger? baseCardFaceBonus = null, int maxCardsPerTrial = 2000, Func<BattleState, bool> victoryObjective = null,
            Func<string, CardDefinition> enemyCards = null)
        {
            if (balance == null)
                throw new ArgumentNullException(nameof(balance));
            if (enemy == null)
                throw new ArgumentNullException(nameof(enemy));
            if (!balance.Rules.IsValidLeverage(leverageTenths))
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));
            if (snapshots == null)
                throw new ArgumentNullException(nameof(snapshots));
            if (snapshots.Count == 0 || snapshots.Any(snapshot => snapshot == null))
                throw new ArgumentException("Supply at least one complete benchmark snapshot.", nameof(snapshots));
            if (trials <= 0)
                throw new ArgumentOutOfRangeException(nameof(trials));
            if (maxCardsPerTrial <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxCardsPerTrial));

            BigInteger health = startingHealth ?? balance.Rules.StartingHealth;
            BigInteger bonus = baseCardFaceBonus ?? ((BigInteger)enemy.Chapter - 1) * balance.Rules.BossFaceBonus;
            if (health <= 0)
                throw new ArgumentOutOfRangeException(nameof(startingHealth));
            if (bonus < 0)
                throw new ArgumentOutOfRangeException(nameof(baseCardFaceBonus));

            var results = new CombatBenchmarkTrial[trials];
            var seeds = new Random(seed);
            for (int trial = 0; trial < trials; trial++)
            {
                var snapshot = snapshots[trial % snapshots.Count];
                var policy = PolicyFor(balance, snapshot, bonus);
                int deckSeed = seeds.Next();
                int battleSeed = seeds.Next();
                if (!policy.CanDamage)
                {
                    results[trial].Stalled = true;
                    continue;
                }

                var deck = snapshot.Deck.ToArray();
                Shuffle(deck, new Random(deckSeed));
                var battle = BattleState.Start(balance, enemy, snapshot.Dice, new Random(battleSeed), leverageTenths,
                    health, bonus, deck, enemyCards: enemyCards);
                results[trial] = PlayBattle(battle, policy, health, maxCardsPerTrial, victoryObjective);
            }

            return new CombatBenchmarkResult(results);
        }

        private CombatBenchmarkPolicy PolicyFor(CombatData balance, CombatBuildSnapshot snapshot, BigInteger bonus)
        {
            var key = (balance, snapshot, bonus);
            if (!policies.TryGetValue(key, out var policy))
            {
                policy = new CombatBenchmarkPolicy(balance, snapshot, bonus);
                policies.Add(key, policy);
            }

            return policy;
        }

        private static CombatBenchmarkTrial PlayBattle(BattleState battle, CombatBenchmarkPolicy policy,
            BigInteger startingHealth, int maxCardsPerTrial, Func<BattleState, bool> victoryObjective)
        {
            var trial = new CombatBenchmarkTrial();
            HashSet<string> enemyCardIds = null;
            while (battle.Status == BattleStatus.Ongoing && trial.CardsSubmitted < maxCardsPerTrial)
            {
                var action = battle.PlayCard(policy.ChooseCard(battle));
                if (action.EnemyTurn != null)
                    RecordEnemyTurn(ref trial, action.EnemyTurn, enemyCardIds ??= new HashSet<string>(StringComparer.Ordinal));
                trial.CardsSubmitted++;
                if (action.PlayerRolls.Count != 0)
                    trial.CardsResolved++;
                trial.IncomingDamage += action.EnemyDamage;
                trial.CardDamage += action.CardDamage;
                trial.CardCost += action.PaidCost;
                trial.Rewards += action.VictoryReward;
            }

            trial.DistinctEnemyCards = enemyCardIds?.Count ?? 0;
            trial.DistinctTurnSizes = (trial.TurnsOf1 > 0 ? 1 : 0) + (trial.TurnsOf2 > 0 ? 1 : 0) +
                (trial.TurnsOf3 > 0 ? 1 : 0) + (trial.TurnsOf4 > 0 ? 1 : 0);
            trial.Status = battle.Status;
            trial.NetHealthDelta = battle.PlayerHealth - startingHealth;
            trial.PhaseChanged = battle.IsBossPhaseActive;
            trial.ObjectiveMet = trial.Status == BattleStatus.Won && victoryObjective?.Invoke(battle) == true;
            return trial;
        }

        private static void RecordEnemyTurn(ref CombatBenchmarkTrial trial, EnemyTurnResult turn, HashSet<string> cardIds)
        {
            trial.EnemyTurns++;
            switch (turn.Plays.Count)
            {
                case 1: trial.TurnsOf1++; break;
                case 2: trial.TurnsOf2++; break;
                case 3: trial.TurnsOf3++; break;
                default: trial.TurnsOf4++; break;
            }

            foreach (var play in turn.Plays)
                cardIds.Add(play.Card.Id);
            double hit = (double)turn.HitTotal;
            trial.TurnHitSum += hit;
            trial.TurnHitSumSquares += hit * hit;
            trial.TurnHitMax = Math.Max(trial.TurnHitMax, hit);
        }

        private static void Shuffle(CardDefinition[] deck, Random random)
        {
            for (int index = deck.Length - 1; index > 0; index--)
            {
                int swap = random.Next(index + 1);
                (deck[index], deck[swap]) = (deck[swap], deck[index]);
            }
        }
    }
}
