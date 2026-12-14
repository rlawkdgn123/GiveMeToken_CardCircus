using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Progression
{
    public enum NodeKind
    {
        GeneralBattle,
        Event,
        Elite
    }

    public enum ChapterNodePhase
    {
        InitialPreview,
        Choosing,
        Resolving,
        ElitePreview,
        BossReady
    }

    public readonly struct NodeCardView
    {
        public int Id { get; }
        public NodeKind? Kind { get; }
        public bool IsFaceUp => Kind.HasValue;

        internal NodeCardView(int id, NodeKind? kind)
        {
            Id = id;
            Kind = kind;
        }
    }

    public sealed class ChapterNodes
    {
        public const int GeneralBattleCount = 5;
        public const int EventCount = 3;
        public const int VisibleCardLimit = 3;
        public const int EliteAfterGeneralBattles = 3;

        private static readonly IReadOnlyList<NodeKind> InitialPreview = Array.AsReadOnly(
            Enumerable.Repeat(NodeKind.GeneralBattle, GeneralBattleCount)
                .Concat(Enumerable.Repeat(NodeKind.Event, EventCount)).ToArray());
        private static readonly IReadOnlyList<NodeKind> ElitePreview = Array.AsReadOnly(new[] { NodeKind.Elite });

        private readonly Random random;
        private readonly List<NodeCardView> visible = new List<NodeCardView>();
        private readonly List<NodeCardView> hidden = new List<NodeCardView>();
        private readonly List<NodeCardView> used = new List<NodeCardView>();
        private int nextId = 1;

        public ChapterNodePhase Phase { get; private set; } = ChapterNodePhase.InitialPreview;
        public int CompletedGeneralBattles { get; private set; }
        public NodeCardView? Active { get; private set; }
        public IReadOnlyList<NodeCardView> Used { get; }
        public IReadOnlyList<NodeCardView> Available => visible
            .Concat(hidden.Select(card => new NodeCardView(card.Id, null))).ToArray();

        public IReadOnlyList<NodeKind> Preview
        {
            get
            {
                if (Phase == ChapterNodePhase.InitialPreview)
                    return InitialPreview;
                if (Phase == ChapterNodePhase.ElitePreview)
                    return ElitePreview;
                return Array.Empty<NodeKind>();
            }
        }

        public ChapterNodes(Random random)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            Used = used.AsReadOnly();
        }

        public bool ConfirmPreview()
        {
            if (Phase == ChapterNodePhase.InitialPreview)
            {
                ShuffleHidden(InitialPreview);
            }
            else if (Phase == ChapterNodePhase.ElitePreview)
            {
                ShuffleHidden(hidden.Select(card => card.Kind.Value).Append(NodeKind.Elite));
            }
            else
            {
                return false;
            }

            Replenish();
            return true;
        }

        public bool TrySelect(int nodeId, out NodeKind kind)
        {
            kind = default;
            if (Phase != ChapterNodePhase.Choosing)
                return false;

            var source = visible;
            int index = visible.FindIndex(card => card.Id == nodeId);
            if (index < 0)
            {
                source = hidden;
                index = hidden.FindIndex(card => card.Id == nodeId);
            }
            if (index < 0)
                return false;

            NodeCardView selected = source[index];
            source.RemoveAt(index);
            used.Add(selected);
            Active = selected;
            kind = selected.Kind.Value;
            Phase = ChapterNodePhase.Resolving;
            return true;
        }

        public bool TryComplete()
        {
            if (Phase != ChapterNodePhase.Resolving)
                return false;

            bool completedGeneral = Active.Value.Kind == NodeKind.GeneralBattle;
            Active = null;
            if (completedGeneral)
            {
                CompletedGeneralBattles++;
                if (CompletedGeneralBattles == EliteAfterGeneralBattles)
                {
                    Phase = ChapterNodePhase.ElitePreview;
                    return true;
                }
            }

            Replenish();
            return true;
        }

        private void ShuffleHidden(IEnumerable<NodeKind> kinds)
        {
            var shuffled = kinds.ToArray();
            for (int index = shuffled.Length - 1; index > 0; index--)
            {
                int other = random.Next(index + 1);
                (shuffled[index], shuffled[other]) = (shuffled[other], shuffled[index]);
            }

            // Face-down IDs describe the new pile, so an old ID cannot track a card through a shuffle.
            hidden.Clear();
            foreach (NodeKind kind in shuffled)
                hidden.Add(new NodeCardView(nextId++, kind));
        }

        private void Replenish()
        {
            int count = Math.Min(hidden.Count, VisibleCardLimit - visible.Count);
            visible.AddRange(hidden.GetRange(0, count));
            hidden.RemoveRange(0, count);
            Phase = visible.Count == 0 ? ChapterNodePhase.BossReady : ChapterNodePhase.Choosing;
        }
    }
}
