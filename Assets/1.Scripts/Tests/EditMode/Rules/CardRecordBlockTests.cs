using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>항목마다 처리 직후의 자기·상대 방어도(OwnBlockAfter·OpponentBlockAfter, 아트 A-002 R1).</summary>
    public sealed class CardRecordBlockTests
    {
        private static BigInteger[] Big(params int[] values) => values.Select(value => (BigInteger)value).ToArray();

        [Test]
        public void Card20206OwnBlockAfterFollowsEveryEntryInOrder()
        {
            var side = new TestSide(2, 4);
            var result = CardEvaluator.Resolve(TestCards.C20206(), side);

            Assert.That(result.Entries.Count, Is.EqualTo(4));
            Assert.That(result.Entries[0], Is.TypeOf<CardDieUse>(), "die 1 guard result");
            Assert.That(result.Entries[1], Is.TypeOf<CardDieUse>(), "die 2 attack result");
            Assert.That(((CardEvent)result.Entries[2]).Kind, Is.EqualTo(CardEventKind.ExtraDamage));
            Assert.That(((CardEvent)result.Entries[3]).Kind, Is.EqualTo(CardEventKind.HalveBlock));
            Assert.That(result.Entries.Select(entry => entry.OwnBlockAfter), Is.EqualTo(Big(8, 8, 8, 4)));
            Assert.That(result.Entries.Last().OwnBlockAfter, Is.EqualTo(result.OwnBlockAfter));
        }

        [Test]
        public void ThePlayerSideOpponentBlockAfterIsTheReducedEnemyBlockAfterEachHit()
        {
            var side = new TestSide(2, 4) { OpponentBlock = 5 };
            var result = CardEvaluator.Resolve(TestCards.C20206(), side);

            // 공 결과 4 → 적 방어도 5 → 1, 추가 피해 8 → 1 → 0.
            Assert.That(result.Entries.Select(entry => entry.OpponentBlockAfter), Is.EqualTo(Big(5, 1, 0, 0)));
        }

        [Test]
        public void TheEnemySideOpponentBlockIsThePlayerBlockItReadsUnchanged()
        {
            var side = new TestSide(2, 4) { Enemy = true, OpponentBlock = 7 };
            var result = CardEvaluator.Resolve(TestCards.C20206(), side);

            Assert.That(result.Entries.Select(entry => entry.OpponentBlockAfter), Is.EqualTo(Big(7, 7, 7, 7)));
            Assert.That(result.Entries.Select(entry => entry.OwnBlockAfter), Is.EqualTo(Big(8, 8, 8, 4)));
            Assert.That(result.Entries.OfType<CardDieUse>().Where(use => use.Kind == CardDieKind.Attack).All(use => !use.BlockKnown), Is.True,
                "enemy-side Blocked/Unblocked stay unknown (A-002 R3)");
        }

        [Test]
        public void ReusedUsesAndSpendBlockEntriesAlsoCarryTheBlockAfter()
        {
            // 30602: 수·수·공(3번 before: 방어도를 최대 12까지 눈에 더함). 방어도 4 + 5 = 9를 전부 쓰면 0.
            var side = new TestSide(4, 5, 1);
            var result = CardEvaluator.Resolve(TestCards.C30602(), side);

            var spend = result.Events.Single(entry => entry.Kind == CardEventKind.SpendBlock);
            Assert.That(spend.OwnBlockAfter, Is.EqualTo(new BigInteger(0)));
            Assert.That(result.Entries.Select(entry => entry.OwnBlockAfter).First(), Is.EqualTo(new BigInteger(4)));
            Assert.That(result.Entries.Last().OwnBlockAfter, Is.EqualTo(new BigInteger(0)));
        }
    }
}
