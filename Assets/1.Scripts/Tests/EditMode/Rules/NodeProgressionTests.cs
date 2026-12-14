using System;
using System.Linq;
using Game.Core.Progression;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class NodeProgressionTests
    {
        [Test]
        public void InitialPreviewShowsKindsAndThenConcealsTheFiveFaceDownCards()
        {
            var chapter = new ChapterNodes(new Random(1));
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.InitialPreview));
            Assert.That(chapter.Preview.Count(kind => kind == NodeKind.GeneralBattle), Is.EqualTo(5));
            Assert.That(chapter.Preview.Count(kind => kind == NodeKind.Event), Is.EqualTo(3));
            Assert.That(chapter.Available, Is.Empty);
            Assert.That(chapter.TrySelect(1, out _), Is.False);

            Assert.That(chapter.ConfirmPreview(), Is.True);
            Assert.That(chapter.Preview, Is.Empty);
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Choosing));
            Assert.That(chapter.Available.Count, Is.EqualTo(8));
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(3));
            Assert.That(chapter.Available.Select(card => card.Id).Distinct().Count(), Is.EqualTo(8));
            Assert.That(chapter.ConfirmPreview(), Is.False);
        }

        [Test]
        public void ChosenCardsRevealImmediatelyAndFaceUpSlotsRefillOnlyOnCompletion()
        {
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            int front = chapter.Available.First(card => card.IsFaceUp).Id;
            int back = chapter.Available.Last(card => !card.IsFaceUp).Id;

            Assert.That(chapter.TrySelect(front, out var firstKind), Is.True);
            Assert.That(firstKind, Is.EqualTo(NodeKind.GeneralBattle));
            Assert.That(chapter.Used.Single().Id, Is.EqualTo(front));
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Resolving));
            Assert.That(chapter.CompletedGeneralBattles, Is.Zero);
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(2));
            Assert.That(chapter.TrySelect(back, out _), Is.False);
            Assert.That(chapter.TryComplete(), Is.True);
            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(1));
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(3));
            Assert.That(chapter.TrySelect(front, out _), Is.False);

            Assert.That(chapter.TrySelect(back, out var hiddenKind), Is.True);
            Assert.That(hiddenKind, Is.EqualTo(NodeKind.Event));
            Assert.That(chapter.Active.Value.Kind, Is.EqualTo(NodeKind.Event));
            Assert.That(chapter.Used.Last().Kind, Is.EqualTo(NodeKind.Event));
            Assert.That(chapter.TryComplete(), Is.True);
            Assert.That(chapter.TryComplete(), Is.False);
            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(1));
        }

        [Test]
        public void ElitePreviewReshufflesOnlyFaceDownCards()
        {
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            for (int index = 0; index < 3; index++)
            {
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

            Assert.That(chapter.ConfirmPreview(), Is.True);
            Assert.That(chapter.Available.Where(card => card.IsFaceUp).Select(card => card.Id),
                Is.SupersetOf(priorVisible));
            Assert.That(chapter.Available.Any(card => priorHidden.Contains(card.Id)), Is.False);
            Assert.That(chapter.Available.Count(card => card.IsFaceUp), Is.EqualTo(3));
            Assert.That(chapter.Available.Count, Is.EqualTo(6));
        }

        [Test]
        public void EliteCanRefillAnEmptyHiddenPileAndLastCompletionUnlocksBoss()
        {
            var chapter = new ChapterNodes(new IdentityShuffleRandom());
            chapter.ConfirmPreview();
            for (int index = 0; index < 5; index++)
            {
                int next = chapter.Available.Last(card => !card.IsFaceUp).Id;
                chapter.TrySelect(next, out _);
                chapter.TryComplete();
            }

            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(2));
            Assert.That(chapter.Available.All(card => card.IsFaceUp), Is.True);
            chapter.TrySelect(chapter.Available[0].Id, out _);
            chapter.TryComplete();
            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.ElitePreview));
            Assert.That(chapter.ConfirmPreview(), Is.True);
            Assert.That(chapter.Available.Count(card => card.Kind == NodeKind.Elite), Is.EqualTo(1));

            for (int remaining = 3; remaining > 0; remaining--)
            {
                Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Choosing));
                chapter.TrySelect(chapter.Available[0].Id, out _);
                Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.Resolving));
                chapter.TryComplete();
            }

            Assert.That(chapter.Phase, Is.EqualTo(ChapterNodePhase.BossReady));
            Assert.That(chapter.Used.Count, Is.EqualTo(9));
            Assert.That(chapter.Used.Count(card => card.Kind == NodeKind.Event), Is.EqualTo(3));
            Assert.That(chapter.Used.Count(card => card.Kind == NodeKind.Elite), Is.EqualTo(1));
            Assert.That(chapter.CompletedGeneralBattles, Is.EqualTo(5));
            Assert.That(chapter.Available, Is.Empty);
        }

        [Test]
        public void InitialRevealMatchesAllFourHypergeometricOutcomes()
        {
            int[] counts = new int[4];
            for (int shuffle = 0; shuffle < 40320; shuffle++)
            {
                var chapter = new ChapterNodes(new EnumeratedShuffleRandom(shuffle));
                chapter.ConfirmPreview();
                counts[chapter.Available.Count(card => card.Kind == NodeKind.Event)]++;
            }

            Assert.That(counts, Is.EqualTo(new[] { 7200, 21600, 10800, 720 }));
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
