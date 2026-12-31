using System;
using System.Linq;
using Game.Core.Progression;
using NUnit.Framework;

namespace Game.Project.Tests
{
    // BOSS_EVENT_1 1-2 (N39, T87, T88): 8장 모두 뒷면 → 플레이어가 골라 뒤집기 → 앞면만 진입 → 복귀 때 뒤집어 3장 채움.
    public sealed class NodeProgressionTests
    {
        [Test]
        public void InitialPreviewShowsKindsAndThenLaysAllEightCardsFaceDown()
        {
            var chapter = new ChapterNodes(new Random(1));
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.InitialPreview));
            Assert.That(chapter.Preview.Count(kind => kind == NodeKind.GeneralBattle), Is.EqualTo(5));
            Assert.That(chapter.Preview.Count(kind => kind == NodeKind.Event), Is.EqualTo(3));
            Assert.That(chapter.Available, Is.Empty);
            Assert.That(chapter.TrySelect(1, out _), Is.False);
            Assert.That(chapter.TryFlip(1, out _), Is.False);

            Assert.That(chapter.ConfirmPreview(), Is.True);
            Assert.That(chapter.Preview, Is.Empty);
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Choosing));
            Assert.That(chapter.Available.Count, Is.EqualTo(8));
            Assert.That(chapter.Available.Any(card => card.IsFaceUp), Is.False, "nothing is revealed automatically");
            Assert.That(chapter.Available.Select(card => card.Id).Distinct().Count(), Is.EqualTo(8));
            Assert.That(chapter.PendingFlips, Is.EqualTo(3));
            Assert.That(chapter.ConfirmPreview(), Is.False);
        }

        [Test]
        public void PlayerFlipsThreeOneByOneAndEntersOnlyAFaceUpCard()
        {
            var chapter = new ChapterNodes(new Random(5));
            chapter.ConfirmPreview();
            var ids = chapter.Available.Select(card => card.Id).ToArray();

            Assert.That(chapter.TrySelect(ids[0], out _), Is.False, "no entry through a face-down card");
            Assert.That(chapter.TryFlip(ids[6], out var firstKind), Is.True);
            Assert.That(chapter.Available.Single(card => card.Id == ids[6]).Kind, Is.EqualTo(firstKind));
            Assert.That(chapter.PendingFlips, Is.EqualTo(2));
            Assert.That(chapter.TrySelect(ids[6], out _), Is.False, "the first three must be turned before entering");
            Assert.That(chapter.TryFlip(ids[6], out _), Is.False, "already face up");
            Assert.That(chapter.TryFlip(ids[1], out _), Is.True);
            Assert.That(chapter.TryFlip(ids[3], out _), Is.True);
            Assert.That(chapter.PendingFlips, Is.Zero);
            Assert.That(chapter.CanFlip, Is.False);
            Assert.That(chapter.TryFlip(ids[0], out _), Is.False, "three face-up cards at most");
            Assert.That(chapter.TrySelect(ids[0], out _), Is.False, "still face down");

            Assert.That(chapter.TrySelect(ids[1], out var kind), Is.True);
            Assert.That(chapter.Active.Value.Id, Is.EqualTo(ids[1]));
            Assert.That(chapter.Active.Value.Kind, Is.EqualTo(kind));
            Assert.That(chapter.Used.Single().Id, Is.EqualTo(ids[1]));
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Resolving));
            Assert.That(chapter.TryFlip(ids[0], out _), Is.False, "no flipping while a node is being played");
        }

        [Test]
        public void ReturningRequiresTheChosenRefillFlipBeforeTheNextEntry()
        {
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            FlipAllPending(chapter);
            var front = chapter.Available.Where(card => card.IsFaceUp).ToArray();
            var firstGeneral = front.First(card => card.Kind == NodeKind.GeneralBattle);

            Assert.That(chapter.TrySelect(firstGeneral.Id, out _), Is.True);
            Assert.That(chapter.TryComplete(), Is.True);
            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(1));
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Choosing));
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(2), "no automatic refill");
            Assert.That(chapter.PendingFlips, Is.EqualTo(1));
            var kept = front.Where(card => card.Id != firstGeneral.Id).Select(card => card.Id).ToArray();
            Assert.That(chapter.TrySelect(kept[0], out _), Is.False, "refill first (T87)");

            int back = chapter.Available.First(card => !card.IsFaceUp).Id;
            Assert.That(chapter.TryFlip(back, out _), Is.True);
            Assert.That(chapter.Available.Where(card => card.IsFaceUp).Select(card => card.Id), Is.SupersetOf(kept),
                "face-up cards are kept until the player uses them");
            Assert.That(chapter.TrySelect(kept[0], out _), Is.True);
            Assert.That(chapter.TryComplete(), Is.True);
            Assert.That(chapter.TryComplete(), Is.False);
        }

        [Test]
        public void ElitePreviewReshufflesOnlyFaceDownCardsAndTheEliteIsFlippedLikeAnyCard()
        {
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            for (int index = 0; index < 3; index++)
            {
                FlipAllPending(chapter); // 고정 순서: 뒷면 앞쪽이 일반 전투 5장, 뒤쪽이 이벤트 3장
                int nextGeneral = chapter.Available.First(card => card.Kind == NodeKind.GeneralBattle).Id;
                chapter.TrySelect(nextGeneral, out var kind);
                Assert.That(kind, Is.EqualTo(NodeKind.GeneralBattle));
                Assert.That(chapter.TryComplete(), Is.True);
                if (index < 2)
                    Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Choosing));
            }

            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.ElitePreview));
            Assert.That(chapter.Preview, Is.EqualTo(new[] { NodeKind.Elite }));
            var priorVisible = chapter.Available.Where(card => card.IsFaceUp).Select(card => card.Id).ToArray();
            var priorHidden = chapter.Available.Where(card => !card.IsFaceUp).Select(card => card.Id).ToArray();
            Assert.That(priorVisible.Length, Is.EqualTo(2));
            Assert.That(priorHidden.Length, Is.EqualTo(3));
            Assert.That(chapter.TrySelect(priorVisible[0], out _), Is.False);
            Assert.That(chapter.TryFlip(priorHidden[0], out _), Is.False);

            Assert.That(chapter.ConfirmPreview(), Is.True);
            Assert.That(chapter.Available.Where(card => card.IsFaceUp).Select(card => card.Id), Is.EquivalentTo(priorVisible));
            Assert.That(chapter.Available.Any(card => priorHidden.Contains(card.Id)), Is.False, "face-down pile was reshuffled");
            Assert.That(chapter.Available.Count(card => !card.IsFaceUp), Is.EqualTo(4), "3 face-down + elite");
            Assert.That(chapter.PendingFlips, Is.EqualTo(1));
        }

        [Test]
        public void EliteAloneFaceDownIsFlippedAtTheNextRefillAndLastCompletionUnlocksBoss()
        {
            // 고정 순서(일반 전투 5 → 이벤트 3). 뒤쪽부터 뒤집어 이벤트를 먼저 쓰면, 세 번째 일반 전투를 끝낼 때 뒷면이 비어 있다.
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            while (chapter.Phase != ChapterNodePhase.ElitePreview)
            {
                FlipAllPending(chapter, fromEnd: true);
                var faceUp = chapter.Available.Where(card => card.IsFaceUp).ToArray();
                var pick = faceUp.Any(card => card.Kind == NodeKind.Event)
                    ? faceUp.First(card => card.Kind == NodeKind.Event)
                    : faceUp.First(card => card.Kind == NodeKind.GeneralBattle);
                Assert.That(chapter.TrySelect(pick.Id, out _), Is.True);
                Assert.That(chapter.TryComplete(), Is.True);
            }

            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(3));
            Assert.That(chapter.Available.Count(card => !card.IsFaceUp), Is.Zero);
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(2));
            Assert.That(chapter.ConfirmPreview(), Is.True);
            var lone = chapter.Available.Single(card => !card.IsFaceUp);
            Assert.That(chapter.PendingFlips, Is.EqualTo(1));
            Assert.That(chapter.TryFlip(lone.Id, out var eliteKind), Is.True);
            Assert.That(eliteKind, Is.EqualTo(NodeKind.Elite));

            int guard = 0;
            while (chapter.Phase == ChapterNodePhase.Choosing && guard++ < 20)
            {
                FlipAllPending(chapter);
                Assert.That(chapter.TrySelect(chapter.Available.First(card => card.IsFaceUp).Id, out _), Is.True);
                Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Resolving));
                chapter.TryComplete();
            }

            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.BossReady));
            Assert.That(chapter.Used.Count, Is.EqualTo(9));
            Assert.That(chapter.Used.Count(card => card.Kind == NodeKind.Event), Is.EqualTo(3));
            Assert.That(chapter.Used.Count(card => card.Kind == NodeKind.Elite), Is.EqualTo(1));
            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(5));
            Assert.That(chapter.Available, Is.Empty);
            Assert.That(chapter.CanFlip, Is.False);
        }

        [TestCase(0, 1, 2)]
        [TestCase(5, 6, 7)]
        [TestCase(0, 4, 7)]
        public void FirstThreeFlipsMatchAllFourHypergeometricOutcomesWhicheverPositionsArePicked(int a, int b, int c)
        {
            int[] counts = new int[4];
            for (int shuffle = 0; shuffle < 40320; shuffle++)
            {
                var chapter = new ChapterNodes(new EnumeratedShuffleRandom(shuffle));
                chapter.ConfirmPreview();
                var ids = chapter.Available.Select(card => card.Id).ToArray();
                int events = 0;
                foreach (int position in new[] { a, b, c })
                {
                    chapter.TryFlip(ids[position], out var kind);
                    if (kind == NodeKind.Event) events++;
                }
                counts[events]++;
            }

            Assert.That(counts, Is.EqualTo(new[] { 7200, 21600, 10800, 720 }));
        }

        private static void FlipAllPending(ChapterNodes chapter, bool fromEnd = false)
        {
            while (chapter.CanFlip)
            {
                var hidden = chapter.Available.Where(card => !card.IsFaceUp).ToArray();
                Assert.That(chapter.TryFlip(hidden[fromEnd ? hidden.Length - 1 : 0].Id, out _), Is.True);
            }
        }

        private sealed class IdentityShuffleRandom : Random
        {
            public override int Next(int maxValue) => maxValue - 1;
        }

        private sealed class EnumeratedShuffleRandom : Random
        {
            private int path;

            public EnumeratedShuffleRandom(int path)
            {
                this.path = path;
            }

            public override int Next(int maxValue)
            {
                int choice = path % maxValue;
                path /= maxValue;
                return choice;
            }
        }
    }
}