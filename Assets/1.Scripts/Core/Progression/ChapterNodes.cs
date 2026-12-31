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

    /// <summary>
    /// 한 챕터의 노드 카드(BOSS_EVENT_1 1-2, N39·T87·T88). 보스·엘리트는 따로 빼 두고 일반 전투 5·이벤트 3을 섞어
    /// 모두 뒷면으로 펼친다. 플레이어가 뒷면 카드를 한 장씩 골라 뒤집어(<see cref="TryFlip"/>) 앞면을 3장까지 채우고,
    /// 진입은 앞면 카드로만 한다. 노드를 끝내고 돌아오면 다시 뒷면 카드를 골라 뒤집어 앞면 3장을 채운다.
    /// 채워야 할 장수(<see cref="PendingFlips"/>)가 남아 있으면 진입할 수 없다.
    /// </summary>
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

            Settle();
            return true;
        }

        /// <summary>
        /// 지금 더 뒤집어야 하는 장수: 앞면 3장(<see cref="VisibleCardLimit"/>)까지, 뒷면이 모자라면 있는 만큼.
        /// 0이어야 앞면 카드로 진입할 수 있다(T87).
        /// </summary>
        public int PendingFlips => Phase == ChapterNodePhase.Choosing
            ? Math.Min(hidden.Count, VisibleCardLimit - visible.Count)
            : 0;

        /// <summary>뒷면 카드를 한 장 뒤집을 수 있는가.</summary>
        public bool CanFlip => PendingFlips > 0;

        /// <summary>
        /// 뒷면 카드 nodeId를 앞면으로 뒤집는다. 무엇이 나올지는 섞을 때 정해졌고, 고르는 위치는 확률에 영향이 없다.
        /// 앞면이 이미 3장이거나 뒷면 카드가 아니면 false.
        /// </summary>
        public bool TryFlip(int nodeId, out NodeKind kind)
        {
            kind = default;
            if (!CanFlip)
                return false;

            int index = hidden.FindIndex(card => card.Id == nodeId);
            if (index < 0)
                return false;

            NodeCardView flipped = hidden[index];
            hidden.RemoveAt(index);
            visible.Add(flipped);
            kind = flipped.Kind.Value;
            return true;
        }

        /// <summary>앞면 카드 nodeId로 진입한다. 뒤집을 장수가 남았거나 뒷면 카드면 false(뒷면 직접 진입 없음, T87).</summary>
        public bool TrySelect(int nodeId, out NodeKind kind)
        {
            kind = default;
            if (Phase != ChapterNodePhase.Choosing || PendingFlips > 0)
                return false;

            int index = visible.FindIndex(card => card.Id == nodeId);
            if (index < 0)
                return false;

            NodeCardView selected = visible[index];
            visible.RemoveAt(index);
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

            Settle();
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

        // 자동으로 뒤집지 않는다. 남은 카드가 없으면 보스, 있으면 고르기(뒤집기 포함).
        private void Settle()
        {
            Phase = visible.Count == 0 && hidden.Count == 0 ? ChapterNodePhase.BossReady : ChapterNodePhase.Choosing;
        }
    }
}
