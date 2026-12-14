using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;

namespace Game.Core.Events
{
    public readonly struct EventModificationTarget
    {
        public int DieIndex { get; }
        public int? FaceIndex { get; }

        internal EventModificationTarget(int dieIndex, int? faceIndex)
        {
            DieIndex = dieIndex;
            FaceIndex = faceIndex;
        }
    }

    public static class EventRewards
    {
        public static IReadOnlyList<CardDefinition> DrawCards(ShopCardSettings cards, int count, bool guaranteeStrong,
            Random random)
        {
            ValidateDraw(count, random);
            if (cards == null || count == 0)
                return Array.Empty<CardDefinition>();

            var products = new List<ShopCardProduct>(count);
            for (int index = 0; index < count; index++)
            {
                var product = cards.Draw(random);
                if (product == null)
                    break;
                products.Add(product);
            }

            if (guaranteeStrong && products.All(product => product.Tier != ShopCardTier.Strong))
            {
                var strong = cards.Products.Where(product => product.Tier == ShopCardTier.Strong).ToArray();
                if (strong.Length > 0)
                {
                    var guaranteed = strong[random.Next(strong.Length)];
                    if (products.Count == 0)
                        products.Add(guaranteed);
                    else
                        products[random.Next(products.Count)] = guaranteed;
                }
            }

            return Array.AsReadOnly(products.Select(product => product.Card).ToArray());
        }

        public static IReadOnlyList<ShopProduct> DrawModifications(ShopSettings shop,
            IReadOnlyList<SixSidedDie> dice, int count, Random random)
        {
            if (shop == null)
                throw new ArgumentNullException(nameof(shop));
            ValidateDice(dice);
            ValidateDraw(count, random);

            var eligible = shop.Products.Where(product => IsRewardProduct(product)
                && dice.Any(die => DiceModification.IsEligible(product.Id, die))).ToArray();
            var result = new ShopProduct[Math.Min(count, eligible.Length)];
            for (int index = 0; index < result.Length; index++)
            {
                int selected = random.Next(index, eligible.Length);
                result[index] = eligible[selected];
                eligible[selected] = eligible[index];
            }
            return Array.AsReadOnly(result);
        }

        public static IReadOnlyList<EventModificationTarget> GetModificationTargets(ShopProduct product,
            IReadOnlyList<SixSidedDie> dice)
        {
            ValidateDice(dice);
            if (!IsRewardProduct(product))
                return Array.Empty<EventModificationTarget>();

            bool selectsFace = DiceModification.RequiresFaceSelection(product.Id);
            var targets = new List<EventModificationTarget>();
            for (int index = 0; index < dice.Count; index++)
            {
                var die = dice[index];
                if (!selectsFace)
                {
                    if (DiceModification.IsEligible(product.Id, die))
                        targets.Add(new EventModificationTarget(index, null));
                    continue;
                }

                for (int face = 0; face < die.Faces.Count; face++)
                {
                    if (DiceModification.IsEligible(product.Id, die, face))
                        targets.Add(new EventModificationTarget(index, face));
                }
            }
            return targets.AsReadOnly();
        }

        public static bool TryApplyModification(ShopProduct product, IReadOnlyList<SixSidedDie> dice,
            int dieIndex, int? faceIndex, Random random, out IReadOnlyList<SixSidedDie> updatedDice)
        {
            ValidateDice(dice);
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            updatedDice = dice;
            if (!IsRewardProduct(product) || dieIndex < 0 || dieIndex >= dice.Count ||
                DiceModification.RequiresFaceSelection(product.Id) != faceIndex.HasValue)
                return false;

            var target = dice[dieIndex];
            if (!DiceModification.IsEligible(product.Id, target, faceIndex) ||
                !DiceModification.TryApply(product.Id, target, faceIndex, random, out var result))
                return false;

            var copy = dice.ToArray();
            copy[dieIndex] = result;
            updatedDice = Array.AsReadOnly(copy);
            return true;
        }

        private static bool IsRewardProduct(ShopProduct product) => product != null &&
            (product.Tier == ShopTier.Medium || product.Tier == ShopTier.High || product.Tier == ShopTier.Rare);

        private static void ValidateDice(IReadOnlyList<SixSidedDie> dice)
        {
            if (dice == null || dice.Count != CardEvaluator.DiceCount || dice.Any(die => die == null))
                throw new ArgumentException("An event needs four dice in fixed order.", nameof(dice));
        }

        private static void ValidateDraw(int count, Random random)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (random == null)
                throw new ArgumentNullException(nameof(random));
        }
    }
}
