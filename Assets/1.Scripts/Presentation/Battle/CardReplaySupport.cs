using System;
using System.Collections.Generic;
using Game.Core.Combat;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 재굴림 특전(BOSS_EVENT_1 §4)의 기록(BattleActionResult.Rerolls)을 카드 재생 중 굴림 순서대로 꺼내 주는 대기열.
    /// 특전 재굴림은 주사위를 굴리는 순간(코어 RollPlayerDie) 일어나므로 기록 순서 = 굴림 순서다.
    /// 코어는 어느 굴림(사용 순번·n번 굴리기 몇 번째)의 재굴림인지 적어 주지 않으므로, 다음 기록이 지금 굴림의 주사위 번호와
    /// 최종 눈(FinalFace)이 같을 때만 그 굴림의 것으로 본다. 코어가 굴림별 표식을 주면 이 대기열은 필요 없다(계획서 위험 3).
    /// </summary>
    public sealed class PerkRerollQueue
    {
        private readonly IReadOnlyList<DieReroll> items;
        private int next;

        public PerkRerollQueue(IReadOnlyList<DieReroll> rerolls)
        {
            items = rerolls ?? Array.Empty<DieReroll>();
        }

        /// <summary>지금 굴림(주사위 번호 1~, 확정 눈)이 특전 재굴림을 거쳤으면 그 기록을 꺼낸다.</summary>
        public bool TryTake(int dieNumber, BigInteger finalValue, out DieReroll reroll)
        {
            if (next < items.Count && items[next].DieNumber == dieNumber && items[next].FinalFace == finalValue)
            {
                reroll = items[next++];
                return true;
            }

            reroll = default;
            return false;
        }
    }

    /// <summary>
    /// 카드 재생(내 카드·적 카드 공용)이 쓰는 편 정보: 주사위 줄, 자기 방패, 상대 방패, 카드 주사위 칸 줄, 플레이어 편인지.
    /// 적 편은 상대 방패·칸 줄이 없고 공 결과를 적 스탠디가 아니라 상대 주사위 위에 Blood 숫자로 띄운다.
    /// </summary>
    internal sealed class ReplaySide
    {
        public DiceRowView Dice { get; }
        public BlockBadgeView OwnBadge { get; }
        public BlockBadgeView OpponentBadge { get; }
        public CardDieStripView Strip { get; }
        public bool IsPlayer { get; }
        public Action<int, int> OnRerollStack { get; }

        /// <summary>이번 카드에서 띄운 타격 표시 수(숫자가 겹치지 않게 옆으로 띄우는 데만 쓴다).</summary>
        public int HitCount { get; set; }

        /// <summary>재생이 마지막으로 처리한 항목의 주사위 번호(중단 시 그 뒤 칸을 가라앉히는 데 쓴다).</summary>
        public int LastDieNumber { get; set; }

        public ReplaySide(DiceRowView dice, BlockBadgeView ownBadge, BlockBadgeView opponentBadge, CardDieStripView strip,
            bool isPlayer, Action<int, int> onRerollStack)
        {
            Dice = dice;
            OwnBadge = ownBadge;
            OpponentBadge = opponentBadge;
            Strip = strip;
            IsPlayer = isPlayer;
            OnRerollStack = onRerollStack;
        }
    }
}
