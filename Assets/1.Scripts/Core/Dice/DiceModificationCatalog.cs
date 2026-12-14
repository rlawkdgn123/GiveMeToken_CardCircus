using System;

namespace Game.Core.Dice
{
    public static partial class DiceModification
    {
        private enum Effect
        {
            Random,
            Lowest,
            Highest,
            BothExtremes,
            RandomGamble,
            LowestGamble,
            HighestGamble,
            BoostMatching,
            SacrificeToHighest,
            SacrificeToLowest,
            RandomSacrifice,
            Transfer,
            ConcentrateOnHighest,
            ConcentrateOnLowest,
            ConvertMatching,
            ConvertLowGroup,
            ConvertHighGroup,
            Selected,
            SelectedGamble,
            BoostDistinct,
            Replace,
            Consecutive,
            Polarize,
            AverageAll,
            AverageGroups,
            Redistribute
        }

        private enum Condition
        {
            All,
            Odd,
            Even,
            Low,
            High,
            MultipleOfThree,
            Repeated,
            Unique
        }

        private readonly struct Rule
        {
            public readonly Effect Effect;
            public readonly int Amount;
            public readonly int Count;
            public readonly int Bonus;
            public readonly int Threshold;
            public readonly Condition Condition;

            public Rule(Effect effect, int amount = 0, int count = 1, int bonus = 0, int threshold = 0,
                Condition condition = Condition.All)
            {
                Effect = effect;
                Amount = amount;
                Count = count;
                Bonus = bonus;
                Threshold = threshold;
                Condition = condition;
            }
        }

        // DiceDB IDs 01–64. The operands define the effects; shops supply prices and weights separately.
        private static readonly Rule[] Rules =
        {
            new Rule(Effect.Random, amount: 1),                                      // 01
            new Rule(Effect.Random, amount: 2),                                      // 02
            new Rule(Effect.Random, amount: 1, count: 2),                            // 03
            new Rule(Effect.Lowest, amount: 2),                                      // 04
            new Rule(Effect.Highest, amount: 2),                                     // 05
            new Rule(Effect.BothExtremes, amount: 1),                                // 06
            new Rule(Effect.Random, amount: 3),                                      // 07
            new Rule(Effect.Random, amount: 1, count: 3),                            // 08
            new Rule(Effect.Lowest, amount: 1, count: 3),                            // 09
            new Rule(Effect.Highest, amount: 1, count: 3),                           // 10
            new Rule(Effect.Lowest, amount: 3),                                      // 11
            new Rule(Effect.Highest, amount: 3),                                     // 12
            new Rule(Effect.Random, amount: 1, count: 4),                            // 13
            new Rule(Effect.Random, amount: 2, count: 2),                            // 14
            new Rule(Effect.BothExtremes, amount: 2),                                // 15
            new Rule(Effect.Lowest, amount: 2, count: 2),                            // 16
            new Rule(Effect.Highest, amount: 2, count: 2),                           // 17
            new Rule(Effect.RandomGamble, amount: 1, bonus: 5),                      // 18
            new Rule(Effect.LowestGamble, amount: 1, bonus: 5),                      // 19
            new Rule(Effect.HighestGamble, amount: 1, bonus: 5),                     // 20
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.Odd),      // 21
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.Even),     // 22
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.Low),      // 23
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.High),     // 24
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.MultipleOfThree), // 25
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.Repeated), // 26
            new Rule(Effect.BoostMatching, amount: 1, condition: Condition.Unique),   // 27
            new Rule(Effect.SacrificeToHighest, amount: 1, bonus: 2),                // 28
            new Rule(Effect.SacrificeToLowest, amount: 1, bonus: 2),                 // 29
            new Rule(Effect.SacrificeToLowest, amount: 2, bonus: 4),                 // 30
            new Rule(Effect.SacrificeToHighest, amount: 1, count: 2, bonus: 5),       // 31
            new Rule(Effect.SacrificeToLowest, amount: 1, count: 2, bonus: 5),        // 32
            new Rule(Effect.SacrificeToHighest, amount: 1, count: 3, bonus: 6),       // 33
            new Rule(Effect.SacrificeToLowest, amount: 1, count: 3, bonus: 6),        // 34
            new Rule(Effect.RandomSacrifice, amount: 2, bonus: 5),                    // 35
            new Rule(Effect.Transfer, threshold: 0, bonus: 2),                       // 36
            new Rule(Effect.Transfer, threshold: 1, bonus: 1),                       // 37
            new Rule(Effect.Transfer, threshold: 0, bonus: 4),                       // 38
            new Rule(Effect.Transfer, threshold: 1, bonus: 3),                       // 39
            new Rule(Effect.Transfer, threshold: 0, count: 2, bonus: 4),             // 40
            new Rule(Effect.Transfer, threshold: 1, count: 2, bonus: 3),             // 41
            new Rule(Effect.ConcentrateOnHighest, amount: 1, bonus: 2, condition: Condition.Odd), // 42
            new Rule(Effect.ConcentrateOnHighest, amount: 1, bonus: 2, condition: Condition.Even), // 43
            new Rule(Effect.ConcentrateOnHighest, amount: 2, bonus: 3),             // 44
            new Rule(Effect.ConcentrateOnLowest, amount: 2, bonus: 3),              // 45
            new Rule(Effect.ConvertMatching, amount: 1, bonus: 1, condition: Condition.Odd), // 46
            new Rule(Effect.ConvertMatching, amount: 1, bonus: 1, condition: Condition.Even), // 47
            new Rule(Effect.ConvertLowGroup, amount: 1, count: 3, bonus: 2),         // 48
            new Rule(Effect.ConvertHighGroup, amount: 1, count: 3, bonus: 2),        // 49
            new Rule(Effect.Selected, amount: 1),                                   // 50
            new Rule(Effect.Selected, amount: 2),                                   // 51
            new Rule(Effect.Selected, amount: 3),                                   // 52
            new Rule(Effect.Selected, amount: 4),                                   // 53
            new Rule(Effect.SelectedGamble, amount: 1, bonus: 5),                   // 54
            new Rule(Effect.BoostMatching, amount: 1),                              // 55
            new Rule(Effect.Selected, amount: 6),                                   // 56
            new Rule(Effect.BoostDistinct, amount: 2),                              // 57
            new Rule(Effect.Replace, amount: 6, bonus: 9),                           // 58
            new Rule(Effect.Consecutive, threshold: 15),                            // 59
            new Rule(Effect.Polarize, amount: 1, threshold: 2),                       // 60
            new Rule(Effect.AverageAll),                                            // 61
            new Rule(Effect.AverageGroups, count: 3),                               // 62
            new Rule(Effect.Redistribute, amount: 3),                                // 63
            new Rule(Effect.Redistribute, amount: 6)                                 // 64
        };

        private static Rule GetRule(int productId)
        {
            if (productId < 1 || productId > Rules.Length)
                throw new ArgumentOutOfRangeException(nameof(productId));

            return Rules[productId - 1];
        }
    }
}
