namespace Game.Core.Combat
{
    /// <summary>카드 한 장을 낼 때 더미 사이에서 일어난 이동의 종류(아트 A-006).</summary>
    public enum PileMoveKind
    {
        /// <summary>안 낸 손패 한 장을 버린 더미로 보냈다(손패 순서대로, 낸 카드 제외).</summary>
        HandDiscarded,

        /// <summary>드로우 더미가 비어 버린 더미를 섞어 드로우 더미로 옮겼다(Count = 옮긴 장수, Card = null).</summary>
        Reshuffled,

        /// <summary>드로우 더미 위에서 한 장 뽑아 손패에 넣었다(뽑은 순서대로).</summary>
        Drawn,

        /// <summary>낸 카드를 카드 처리 뒤 버린 더미로 보냈다.</summary>
        PlayedDiscarded,
        PlayedExhausted,
        PlayedReturned
    }

    /// <summary>
    /// 더미 이동 한 번의 불변 기록(아트 A-006). PlayCard 안에서 그때그때 값으로 기록한 것이라 뒤 행동이 바꾸지 못한다.
    /// 굴림·효과는 마지막 Drawn과 PlayedDiscarded 사이에 일어나지만 목록에 굴림 항목은 없다.
    /// </summary>
    public readonly struct PileMove
    {
        public PileMoveKind Kind { get; }

        /// <summary>이동한 카드. <see cref="PileMoveKind.Reshuffled"/>면 null.</summary>
        public BattleCard Card { get; }

        /// <summary>Reshuffled면 섞어 드로우 더미로 옮긴 장수, 나머지는 1.</summary>
        public int Count { get; }

        /// <summary>이 이동 직후 드로우 더미 장수.</summary>
        public int DrawCountAfter { get; }

        /// <summary>이 이동 직후 버린 더미 장수.</summary>
        public int DiscardCountAfter { get; }

        internal PileMove(PileMoveKind kind, BattleCard card, int count, int drawCountAfter, int discardCountAfter)
        {
            Kind = kind;
            Card = card;
            Count = count;
            DrawCountAfter = drawCountAfter;
            DiscardCountAfter = discardCountAfter;
        }
    }
}
