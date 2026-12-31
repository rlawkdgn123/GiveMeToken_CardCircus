using System;
using System.Linq;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 새 드로우 규칙(T105-D, 근거 DESIGN_DECISIONS N44·T120·T122, 기획 D-002로 전부 확정): 카드를 내면 비용 지불 → 낸 카드를 따로 두고 남은 손패를 전부 버림 →
    /// 손패 장수(4)만큼 뽑기 → 평가 → 낸 카드를 버린 더미로. 낸 카드는 뽑기가 끝날 때까지 버린 더미에 없어 다음 손패에 나올 수 없다.
    /// 패스는 손패를 바꾸지 않고, 비용으로 죽으면 버리기·뽑기 없이 끝나며, 두 더미를 다 써도 4장이 안 되면 있는 만큼만 뽑는다(오류 아님).
    /// 전투 시작 때 덱을 한 번 섞는다(T122). 그 밖의 테스트는 고정 순서가 필요해 BattleKit.Start(shuffleDeck = false)를 쓴다.
    /// 시작 덱 데이터(10000 ×3 + 10100 ×3)는 BattleKit과 CombatBalance.json이 같다. 아트 A-005 합의 6가지도 여기서 고정한다.
    /// </summary>
    public sealed class DrawRuleTests
    {
        private static int[] Ids(System.Collections.Generic.IEnumerable<BattleCard> cards) => cards.Select(card => card.InstanceId).ToArray();

        // 공격 카드 10000만 deckSize장 든 덱(손패 4장). 인력 100000·카운트 1000이라 적이 죽거나 행동하지 않는다.
        private static BattleState Start(int deckSize, Random random, int? health = null)
        {
            var combat = BattleKit.Combat();
            return BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), random, 10,
                startingHealth: health, deck: Enumerable.Repeat(combat.GetCard("10000"), deckSize));
        }

        [Test]
        public void PlayingACardReplacesTheWholeHandAndDiscardsTheRestBeforeTheCardItself()
        {
            var battle = Start(10, new ConstantRandom());
            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 0, 1, 2, 3 }));

            battle.PlayCard(1);

            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 6, 7 }), "four new cards from the draw pile, none of the old hand kept");
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0, 2, 3, 1 }), "the unused hand first, the played card last");
            Assert.That(battle.DrawCount, Is.EqualTo(2));
        }

        [Test]
        public void ThePlayedCardCanNeverBeInTheNextHandEvenWhenTheDrawPileRunsOut()
        {
            // 덱 5장: 손패 0~3, 드로우 더미 4. 0번을 내면 4번을 뽑고 버린 더미(1, 2, 3)를 섞어 3장을 더 뽑는다. 낸 0번은 섞기에 끼지 않는다.
            for (int seed = 0; seed < 60; seed++)
            {
                var battle = Start(5, new Random(seed));
                battle.PlayCard(0);

                Assert.That(battle.Hand.Count, Is.EqualTo(4), $"seed {seed}");
                Assert.That(Ids(battle.Hand), Has.No.Member(0), $"seed {seed}");
                Assert.That(Ids(battle.Hand).OrderBy(id => id), Is.EqualTo(new[] { 1, 2, 3, 4 }), $"seed {seed}");
                Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0 }), $"seed {seed}");
            }
        }

        [Test]
        public void AnUnusedDiscardedCardComesBackRightAwayWhenTheDrawPileIsShort()
        {
            // 버린 손패(1, 2, 3)가 바로 다음 손패에 다시 나온다(드로우 더미가 모자라 섞이므로).
            var battle = Start(5, new ConstantRandom());
            var unused = Ids(battle.Hand.Skip(1));

            battle.PlayCard(0);

            Assert.That(unused.All(id => Ids(battle.Hand).Contains(id)), Is.True);
        }

        [Test]
        public void ADrawPileOfTwoDrawsTheTwoFirstThenReshufflesTheDiscardForTheOtherTwo()
        {
            // 덱 6장: 손패 0~3, 드로우 더미 4, 5. 0번을 내면 4, 5를 먼저 뽑고 버린 더미(1, 2, 3)를 섞어(난수 0, 0 → 2, 3, 1) 2장을 더 뽑는다.
            var random = new ScriptedRandom(0, 0, 0);
            var battle = Start(6, random);

            battle.PlayCard(0);

            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 2, 3 }));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(new[] { 1 }), "what is left of the reshuffled pile waits for the next draw");
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0 }));
            Assert.That(random.Bounds, Is.EqualTo(new[] { 3, 2, 6 }), "the shuffle comes before the die roll; no shuffle until the pile is empty");
        }

        [Test]
        public void ADrawPileThatCoversTheHandDoesNotShuffleAtAll()
        {
            var random = new ScriptedRandom(0); // 주사위 굴림 하나뿐
            var battle = Start(10, random);

            battle.PlayCard(0);

            Assert.That(random.Bounds, Is.EqualTo(new[] { 6 }));
        }

        // ───────────── A-005 화면 합의 6가지 ─────────────

        [Test]
        public void A005_1_HandOrderIsTheDrawOrderWithNoOldSlotKeptAndNoSorting()
        {
            // 덱 6장, 2번째 칸(1번)을 냄: 드로우 더미 4, 5를 먼저, 이어 버린 더미(0, 2, 3)를 난수 1, 0으로 섞어 → [3, 0, 2]에서 2장. 정렬되지 않은 뽑은 순서 그대로다.
            var battle = Start(6, new ScriptedRandom(1, 0, 0));

            battle.PlayCard(1);

            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 3, 0 }));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void A005_2_TheDiscardedHandIsInTheDiscardBeforeTheDrawSoItIsShuffledOnceWithTheRest()
        {
            // 덱 6장: 섞는 시점의 버린 더미 = 안 낸 손패 3장뿐(낸 카드는 아직 따로). 섞기는 한 번(상한 3, 2)이고 그 3장에서만 나온다.
            for (int seed = 0; seed < 40; seed++)
            {
                var random = new CountingRandom(seed);
                var battle = Start(6, random);
                battle.PlayCard(0);

                Assert.That(random.Bounds.Take(2), Is.EqualTo(new[] { 3, 2 }), $"seed {seed}: one shuffle of the three discarded cards");
                var fromShuffle = Ids(battle.Hand.Skip(2)).Concat(Ids(battle.DrawPileCards)).OrderBy(id => id);
                Assert.That(fromShuffle, Is.EqualTo(new[] { 1, 2, 3 }), $"seed {seed}");
            }
        }

        [Test]
        public void A005_3_ThePlayedCardIsInTheDiscardAfterTheCallEvenWhenItKillsTheEnemyAndTheHandIsAlreadyNew()
        {
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(1, 1), BattleKit.FlatDice(5), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 10));

            var result = battle.PlayCard(2);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 6, 7 }), "the hand was replaced before the card was processed");
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0, 1, 3, 2 }));
        }

        [Test]
        public void A005_5_TheEnemyTurnNeverTouchesThePlayersHandOrPiles()
        {
            var guard = TestCards.Normal("20000", TestCards.G(1));
            var combat = BattleKit.Combat(guard);
            var spec = BattleKit.DeckSpec(2, new[] { "20000" }, refill: 1);
            var deck = Enumerable.Repeat(combat.GetCard("10000"), 10).ToArray();
            var quiet = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10, deck: deck);
            var acting = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1, face: 3), BattleKit.FlatDice(1), new ConstantRandom(), 10, deck: deck);
            var actingDeck = BattleKit.Start(combat, BattleKit.DeckEnemy(100000, spec), BattleKit.FlatDice(1), new ConstantRandom(), 10, deck: deck);

            quiet.PlayCard(0);
            var diceTurn = acting.PlayCard(0);
            var deckTurn = actingDeck.PlayCard(0);

            Assert.That(diceTurn.EnemyAttacked, Is.True);
            Assert.That(deckTurn.EnemyAttacked, Is.True);
            foreach (var battle in new[] { acting, actingDeck })
            {
                Assert.That(Ids(battle.Hand), Is.EqualTo(Ids(quiet.Hand)));
                Assert.That(Ids(battle.DiscardPile), Is.EqualTo(Ids(quiet.DiscardPile)));
                Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(Ids(quiet.DrawPileCards)));
            }
        }

        // ───────────── C-005 고정 덱 테스트(시작 덱 6장 = 10000 ×3 + 10100 ×3, 원문으로 확정된 부분) ─────────────

        // 시작 덱 데이터 그대로(BattleKit = CombatBalance.json): 인력·체력은 넉넉하고 적은 행동하지 않는다.
        private static BattleState StartingDeckBattle(Random random)
        {
            var combat = BattleKit.Combat();
            return BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), random, 10, startingHealth: 1000);
        }

        [Test]
        public void FixedDeck_TwoDrawPileCardsAreDrawnThenTheDiscardIsReshuffledForTheOtherTwo()
        {
            // 손패 0~3(10000, 10000, 10000, 10100), 드로우 더미 4, 5(10100, 10100). 0번을 내면 4, 5를 다 뽑은 뒤에야 재섞기(1, 2, 3 → 난수 0, 0 → 2, 3, 1)한다.
            var random = new ScriptedRandom(0, 0, 0);
            var battle = StartingDeckBattle(random);
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(new[] { 4, 5 }));

            battle.PlayCard(0);

            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 2, 3 }), "the pile first, the reshuffle only after it ran out");
            Assert.That(random.Bounds.Take(2), Is.EqualTo(new[] { 3, 2 }), "one reshuffle of the three discarded hand cards, before the roll");
        }

        [Test]
        public void FixedDeck_TheSubmittedInstanceIsNeverInTheNextHandButAnotherCopyOfTheSameIdCan()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var battle = StartingDeckBattle(new Random(seed));
                for (int step = 0; step < 12; step++)
                {
                    int index = step % battle.Hand.Count;
                    var submitted = battle.Hand[index];
                    var sameIdCopiesLeft = battle.Hand.Concat(battle.DrawPileCards).Concat(battle.DiscardPile)
                        .Count(card => card.Definition.Id == submitted.Definition.Id && card.InstanceId != submitted.InstanceId);

                    battle.PlayCard(index);

                    Assert.That(Ids(battle.Hand), Has.No.Member(submitted.InstanceId), $"seed {seed} step {step}");
                    Assert.That(Ids(battle.DiscardPile), Has.Member(submitted.InstanceId), $"seed {seed} step {step}");
                    // 같은 ID의 다른 복사본은 허용: 시작 덱에서 낸 카드 말고 5장 중 4장이 손패에 오므로 같은 ID 복사본이 적어도 하나 있다.
                    Assert.That(sameIdCopiesLeft, Is.EqualTo(2), "3 copies of each basic card, the played one excluded");
                    Assert.That(battle.Hand.Count(card => card.Definition.Id == submitted.Definition.Id), Is.GreaterThanOrEqualTo(1),
                        $"seed {seed} step {step}: another copy of {submitted.Definition.Id} is in the new hand");
                }
            }
        }

        [Test]
        public void FixedDeck_TheCardCountIsConservedAfterEveryAction()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var battle = StartingDeckBattle(new Random(seed));
                for (int step = 0; step < 30 && battle.Status == BattleStatus.Ongoing; step++)
                {
                    if (step % 5 == 4)
                        battle.Pass();
                    else
                        battle.PlayCard(step % battle.Hand.Count);

                    int total = battle.Hand.Count + battle.DrawCount + battle.DiscardPile.Count;
                    Assert.That(total, Is.EqualTo(6), $"seed {seed} step {step}");
                    var all = battle.Hand.Concat(battle.DrawPileCards).Concat(battle.DiscardPile).Select(card => card.InstanceId);
                    Assert.That(all.OrderBy(id => id), Is.EqualTo(Enumerable.Range(0, 6)), $"seed {seed} step {step}: no card lost or duplicated");
                }
            }
        }

        // ───────────── T120 확정(D-002): 패스·비용 사망·두 더미 소진 ─────────────

        [Test]
        public void PassKeepsTheHandAndThePiles()
        {
            var battle = Start(10, new ConstantRandom());
            battle.PlayCard(0);
            var hand = Ids(battle.Hand);
            var discard = Ids(battle.DiscardPile);
            var draw = Ids(battle.DrawPileCards);

            var result = battle.Pass();

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(Ids(battle.Hand), Is.EqualTo(hand));
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(discard));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(draw));
        }

        [Test]
        public void AFatalCostDiscardsNothingAndDrawsNothing()
        {
            var random = new ScriptedRandom();
            var battle = Start(6, random, health: 3);
            var hand = Ids(battle.Hand);
            var draw = Ids(battle.DrawPileCards);

            var result = battle.PlayCard(2);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(Ids(battle.Hand), Is.EqualTo(hand));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(draw));
            Assert.That(battle.DiscardPile, Is.Empty);
            Assert.That(random.CallCount, Is.Zero);
        }

        [Test]
        public void ASmallDeckStopsDrawingWhenBothPilesAreEmptyAndLeavesAShortHand()
        {
            // 덱 4장이면 낸 카드를 빼고 3장뿐이라 손패는 3장이다(예외 없음). 낸 카드는 다음 번에 버린 더미로 돌아와 다시 섞인다.
            var battle = Start(4, new ConstantRandom());

            battle.PlayCard(0);
            Assert.That(battle.Hand.Count, Is.EqualTo(3));
            Assert.That(Ids(battle.Hand), Has.No.Member(0));
            Assert.That(Ids(battle.Hand).OrderBy(id => id), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(battle.DrawCount, Is.Zero);
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0 }));

            int played = battle.Hand[0].InstanceId;
            battle.PlayCard(0);
            Assert.That(battle.Hand.Count, Is.EqualTo(3));
            Assert.That(Ids(battle.Hand), Has.No.Member(played));
            Assert.That(Ids(battle.Hand).OrderBy(id => id), Is.EqualTo(Enumerable.Range(0, 4).Where(id => id != played)));
        }

        [Test]
        public void A005_4_AFatalCostLeavesHandDrawCountAndDiscardAsTheyWereAfterEarlierPlays()
        {
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                startingHealth: 6, deck: Enumerable.Repeat(combat.GetCard("10000"), 10));
            battle.PlayCard(0); // 체력 3: 다음 카드(비용 3)가 치명적이다
            var hand = Ids(battle.Hand);
            int drawCount = battle.DrawCount;
            var discard = Ids(battle.DiscardPile);

            var result = battle.PlayCard(1);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(Ids(battle.Hand), Is.EqualTo(hand));
            Assert.That(battle.DrawCount, Is.EqualTo(drawCount));
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(discard));
        }

        [Test]
        public void A005_6_PassingAfterSeveralPlaysNeverChangesTheHand()
        {
            var battle = Start(8, new ConstantRandom());
            battle.PlayCard(0);
            battle.PlayCard(3);
            var hand = Ids(battle.Hand);
            var discard = Ids(battle.DiscardPile);

            battle.Pass();
            battle.Pass();

            Assert.That(Ids(battle.Hand), Is.EqualTo(hand));
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(discard));
        }

        [Test]
        public void AnEmptyHandCannotPlayACardButCanPass()
        {
            // 덱 1장, 시작 손패 1장: 그 카드를 내면 두 더미가 모두 비어 손패가 0장이 된다.
            var catalog = new[] { TestCards.C10000(), TestCards.C10100() };
            var combat = new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), BattleKit.Combat().Enemies, catalog,
                new BattleSetup(new[] { "10000", "10000" }, 1));
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: new[] { combat.GetCard("10000") }); // 시작 덱 데이터는 손패 + 1장 이상이지만 BattleState는 작은 덱도 받는다(D-002)

            battle.PlayCard(0);

            Assert.That(battle.Hand, Is.Empty);
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => battle.PreviewCard(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => battle.PlayCard(0));
            Assert.That(battle.Pass().EnemyAttacked, Is.True);
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Ongoing));
        }

        // ───────────── T122·C-010 전투 시작 섞기(기본 섞음, 테스트용 shuffleDeck = false) ─────────────

        [Test]
        public void BattleStartShufflesAFreshCopyOfTheDeckOnceWithTheBattleRandomBeforeTheOpeningHand()
        {
            // 덱 6장(인스턴스 0~5): 난수 0이 다섯 번(상한 6, 5, 4, 3, 2)이면 Fisher-Yates 결과는 [1, 2, 3, 4, 5, 0]. 위에서 4장이 시작 손패다.
            // 인스턴스 번호는 덱에서의 원래 자리라 섞어도 그대로다.
            var combat = BattleKit.Combat();
            var random = new ScriptedRandom(0, 0, 0, 0, 0);

            var battle = BattleState.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), random, 10);

            Assert.That(random.Bounds, Is.EqualTo(new[] { 6, 5, 4, 3, 2 }));
            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(new[] { 5, 0 }));
        }

        [Test]
        public void TheShuffleComesBeforeTheEnemyDeckIsBuiltAndTheCallersDeckListIsNeverChanged()
        {
            var guard = TestCards.Normal("20000", TestCards.G(1));
            var combat = BattleKit.Combat(guard);
            var spec = BattleKit.DeckSpec(2, new[] { "20000" }, refill: 1);
            var deck = new[] { "10000", "10100", "10000", "10100", "10000", "10100" }.Select(id => combat.GetCard(id)).ToList();
            var before = deck.ToList();
            var random = new CountingRandom(3);

            var battle = BattleState.Start(combat, BattleKit.DeckEnemy(100000, spec), BattleKit.FlatDice(1), random, 10, deck: deck);

            Assert.That(deck, Is.EqualTo(before), "the run deck list passed in is untouched");
            Assert.That(random.Bounds.Take(5), Is.EqualTo(new[] { 6, 5, 4, 3, 2 }), "the deck shuffle is the first use of the battle random");
            var all = battle.Hand.Concat(battle.DrawPileCards).ToList();
            Assert.That(all.Select(card => card.InstanceId).OrderBy(id => id), Is.EqualTo(Enumerable.Range(0, 6)));
            Assert.That(all.All(card => ReferenceEquals(card.Definition, before[card.InstanceId])), Is.True, "instance id = original deck position");
        }

        [Test]
        public void TheDefaultShufflesButShuffleDeckFalseKeepsTheDeckOrderAndUsesNoRandom()
        {
            var combat = BattleKit.Combat();
            bool anyShuffled = false;
            for (int seed = 0; seed < 20; seed++)
            {
                var shuffled = BattleState.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new Random(seed), 10);
                anyShuffled |= !Ids(shuffled.Hand).SequenceEqual(new[] { 0, 1, 2, 3 });
            }
            Assert.That(anyShuffled, Is.True, "the default shuffles");

            var random = new ScriptedRandom();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), random, 10);
            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(Ids(battle.DrawPileCards), Is.EqualTo(new[] { 4, 5 }));
            Assert.That(random.CallCount, Is.Zero);
        }

        // ───────────── D-002·토론 15-4 데이터 하한 = 시작 손패 + 1 (순수 함수·BattleSetup, 헤드리스) ─────────────

        [Test]
        public void TheMinimumDeckSizeIsTheOpeningHandPlusOneAndOneFunctionIsShared()
        {
            Assert.That(BattleSetup.MinimumDeckSize(4), Is.EqualTo(5));
            Assert.That(BattleSetup.MinimumDeckSize(1), Is.EqualTo(2));
            // 카드 제거 최소 덱(SimulationDataLoader가 같은 함수로 검사): 손패 4에서 4는 하한 미달(거부), 5는 허용.
            Assert.That(BattleSetup.IsDeckTooSmall(4, 4), Is.True, "a removal minimum of 4 is rejected");
            Assert.That(BattleSetup.IsDeckTooSmall(5, 4), Is.False, "a removal minimum of 5 is allowed");
        }

        // C-014 1항: 하한 비교는 더하기 없이(deckSize ≤ 시작 손패) 하므로 openingHandCount = int.MaxValue에서도 넘쳐 통과하지 않는다.
        [Test]
        public void TheFloorCheckDoesNotOverflowAtTheLargestOpeningHand()
        {
            // 옛 비교(deck < hand + 1)는 int.MaxValue + 1이 넘쳐 음수가 되어 어떤 덱이든 통과했다. 이제는 덱 장수와 상관없이 거부한다.
            foreach (int deckSize in new[] { 1, 2, 6, 100 })
            {
                var ids = Enumerable.Repeat("10000", deckSize).ToArray();
                Assert.Throws<ArgumentOutOfRangeException>(() => new BattleSetup(ids, int.MaxValue), $"deck of {deckSize}, hand int.MaxValue");
            }

            // 제거 최소 덱 쪽(SimulationDataLoader가 쓰는 같은 순수 함수): 극단값도 거부, 손패 바로 위는 허용.
            Assert.That(BattleSetup.IsDeckTooSmall(int.MaxValue, int.MaxValue), Is.True);
            Assert.That(BattleSetup.IsDeckTooSmall(int.MaxValue - 1, int.MaxValue), Is.True);
            Assert.That(BattleSetup.IsDeckTooSmall(0, int.MaxValue), Is.True);
            Assert.That(BattleSetup.IsDeckTooSmall(int.MaxValue, int.MaxValue - 1), Is.False);
            Assert.That(BattleSetup.IsDeckTooSmall(4, 4), Is.True);
            Assert.That(BattleSetup.IsDeckTooSmall(5, 4), Is.False);

            // 표시용 하한 숫자는 long이라 넘치지 않는다(오류 메시지도 같은 값을 찍는다).
            Assert.That(BattleSetup.MinimumDeckSize(int.MaxValue), Is.EqualTo((long)int.MaxValue + 1));
            var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new BattleSetup(new[] { "10000", "10000" }, int.MaxValue));
            Assert.That(thrown.Message, Does.Contain("2147483648"));
        }

        [Test]
        public void AStartingDeckBelowTheOpeningHandPlusOneIsRejectedAndTheMinimumIsAccepted()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleSetup(new[] { "10000", "10000", "10000", "10100" }, 4), "4 cards, hand 4");
            Assert.DoesNotThrow(() => new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100" }, 4), "5 cards, hand 4");
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleSetup(new[] { "10000" }, 1), "1 card, hand 1");
            Assert.DoesNotThrow(() => new BattleSetup(new[] { "10000", "10000" }, 1));
        }

        [Test]
        public void TheStartingDeckFloorHoldsWithoutAnyCardRemovalSettingsBecauseItLivesInTheBattleSetupConstructor()
        {
            // 3단계 총괄 보탬: 시작 덱 하한은 상점 제거 설정(cardRemoval)과 무관하다. 상점 설정이 전혀 없는 데이터(전투 데이터 CombatData만)로도 시작 덱 4장(손패 4)은 거부된다.
            var catalog = new[] { TestCards.C10000(), TestCards.C10100() };
            var rows = BattleKit.Combat().Enemies;
            var rules = new CombatRules(30, 10, 50, 1, 5, 2);

            Assert.Throws<ArgumentOutOfRangeException>(() => new CombatData(rules, rows, catalog,
                new BattleSetup(new[] { "10000", "10000", "10000", "10100" }, 4)));
            Assert.DoesNotThrow(() => new CombatData(rules, rows, catalog,
                new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100" }, 4)));
        }

        [Test]
        public void TheBattleStateConstructorKeepsAcceptingSmallCustomDecksAndOnlyRejectsOnesBelowTheHand()
        {
            // BattleState의 커스텀·테스트 덱 검사는 그대로다(D-002: 작은 덱은 있는 만큼만 뽑는다): 덱 4장·손패 4장 허용, 3장 거부.
            var combat = BattleKit.Combat();
            Assert.DoesNotThrow(() => BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 4)));
            Assert.Throws<ArgumentException>(() => BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 3)));
        }

        [Test]
        public void ADeckSmallerThanTheOpeningHandIsRejectedBeforeAnyRandomIsUsed()
        {
            // 덱이 시작 손패(4)보다 적으면 생성자가 거절한다(최소 덱 장수 5는 상점 제거 설정 쪽).
            var combat = BattleKit.Combat();
            var random = new ScriptedRandom();
            Assert.Throws<ArgumentException>(() => BattleState.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1),
                random, 10, deck: Enumerable.Repeat(combat.GetCard("10000"), 3)));
            Assert.That(random.CallCount, Is.Zero);
        }

        [Test]
        public void ADeathFromTheEnemyCounterattackAfterTheCardLeavesTheHandReplacedAndThePlayedCardDiscarded()
        {
            // 카운트 1: 카드를 내면 처리 뒤 적이 반격한다. 면 50 × 1개가 체력 30을 넘어 플레이어가 죽는다. 손패 교체는 카드 처리보다 먼저라 이미 끝나 있다.
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1, face: 50), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 10));

            var result = battle.PlayCard(1);

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(Ids(battle.Hand), Is.EqualTo(new[] { 4, 5, 6, 7 }), "the new hand is already drawn");
            Assert.That(Ids(battle.DiscardPile), Is.EqualTo(new[] { 0, 2, 3, 1 }), "the unused hand, then the played card");
            Assert.That(battle.DrawCount, Is.EqualTo(2));
        }

        private sealed class CountingRandom : Random
        {
            private readonly Random inner;
            public System.Collections.Generic.List<int> Bounds { get; } = new System.Collections.Generic.List<int>();

            public CountingRandom(int seed) => inner = new Random(seed);

            public override int Next(int maxValue)
            {
                Bounds.Add(maxValue);
                return inner.Next(maxValue);
            }
        }

    }
}
