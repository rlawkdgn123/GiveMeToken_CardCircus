using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>재굴림 한 번: 원래 눈이 Before에서 After로 바뀌었다.</summary>
    public readonly struct CardReroll
    {
        public BigInteger Before { get; }
        public BigInteger After { get; }

        /// <summary>이 재굴림에서 실제로 굴린 값들(단일이면 1개, 「n번 굴려 고르기」면 n개). After는 그중 고른 값.</summary>
        public IReadOnlyList<BigInteger> Rolls { get; }

        internal CardReroll(BigInteger before, BigInteger after, IReadOnlyList<BigInteger> rolls)
        {
            Before = before;
            After = after;
            Rolls = rolls;
        }
    }

    /// <summary>
    /// 카드 평가 기록의 한 항목. <see cref="CardEvaluation.Entries"/>는 주사위 결과 항목(<see cref="CardDieUse"/>)과
    /// after 사건 항목(<see cref="CardEvent"/>)이 일어난 순서대로 섞인 하나의 목록이다(아트 2차 합의).
    /// </summary>
    public abstract class CardRecord
    {
        /// <summary>이 항목을 만든 주사위 번호(1부터).</summary>
        public int DieNumber { get; }

        /// <summary>그 주사위의 몇 번째 사용인지: 0 = 첫 사용, 1~ = 재사용.</summary>
        public int Pass { get; }

        /// <summary>이 항목을 처리한 직후의 자기 방어도(플레이어 편이면 PlayerBlock, 적 편이면 적 방어도). 화면은 이 값을 그대로 보인다.</summary>
        public BigInteger OwnBlockAfter { get; internal set; }

        /// <summary>이 항목을 처리한 직후의 상대 방어도(플레이어 편이면 깎인 EnemyBlock, 적 편이면 읽은 PlayerBlock 그대로).</summary>
        public BigInteger OpponentBlockAfter { get; internal set; }

        internal CardRecord(int dieNumber, int pass)
        {
            DieNumber = dieNumber;
            Pass = pass;
        }
    }

    /// <summary>주사위 한 번 사용(6-1 「사용 1회」)의 결과 항목.</summary>
    public sealed class CardDieUse : CardRecord
    {
        public CardDieKind Kind { get; }

        /// <summary>처음 굴린 값들(단일이면 1개, 「n번 굴려 고르기」면 n개). 재굴림은 <see cref="Rerolls"/>.</summary>
        public IReadOnlyList<BigInteger> Rolls { get; }

        /// <summary>재굴림 기록(순서대로, 재굴림 전·후 값). 개수 = 이번 사용에서 재굴림한 횟수.</summary>
        public IReadOnlyList<CardReroll> Rerolls { get; }

        /// <summary>이번 사용에서 재굴림한 횟수. <see cref="RawValue"/>는 그 횟수만큼 재굴림한 뒤의 값이다(0이면 처음 굴림).</summary>
        public int RerollCount => Rerolls.Count;

        /// <summary>재굴림 전 값들(재굴림 순서대로). 첫 항목 = 처음 고른 원래 눈, 그다음은 앞 재굴림의 결과.</summary>
        public IReadOnlyList<BigInteger> RerollBeforeValues => Rerolls.Select(reroll => reroll.Before).ToList().AsReadOnly();

        /// <summary>원래 눈: 굴려서 고른 값(재굴림 뒤면 새 값), 예약 보정 전.</summary>
        public BigInteger RawValue { get; }

        /// <summary>지금 눈: 예약 보정과 before 효과를 거친, 결과를 낼 때의 눈(기본 카드 보스 강화 전).</summary>
        public BigInteger FinalValue { get; }

        /// <summary>결과가 실제로 처리됐는가. before 효과의 피해가 상대를 쓰러뜨려 카드가 끝났으면 false.</summary>
        public bool HasResult { get; }

        /// <summary>결과량: 공이면 준 피해(0도 피해 1회), 수면 얻은 방어도. 기본 카드는 보스 강화를 포함한다.</summary>
        public BigInteger Amount { get; }

        /// <summary>공 결과 피해 중 막힌 양. 적 편·수 주사위면 0.</summary>
        public BigInteger Blocked { get; }

        /// <summary>공 결과 피해 중 막히지 않은 양. 적 편·수 주사위면 0.</summary>
        public BigInteger Unblocked { get; }

        /// <summary>수 주사위 결과로 얻은 방어도(공이면 0).</summary>
        public BigInteger BlockGained { get; }

        /// <summary>막힘이 정해진 결과인가(적 편 공 결과는 false).</summary>
        public bool BlockKnown { get; }

        internal CardDieUse(int dieNumber, int pass, CardDieKind kind, IReadOnlyList<BigInteger> rolls,
            IReadOnlyList<CardReroll> rerolls, BigInteger rawValue, BigInteger finalValue, bool hasResult,
            BigInteger amount, BigInteger blocked, BigInteger unblocked, bool blockKnown)
            : base(dieNumber, pass)
        {
            Kind = kind;
            Rolls = rolls;
            Rerolls = rerolls;
            RawValue = rawValue;
            FinalValue = finalValue;
            HasResult = hasResult;
            Amount = amount;
            Blocked = blocked;
            Unblocked = unblocked;
            BlockGained = hasResult && kind == CardDieKind.Guard ? amount : BigInteger.Zero;
            BlockKnown = blockKnown;
        }
    }

    public enum CardEventKind
    {
        /// <summary>추가 피해(별도 피해 1회).</summary>
        ExtraDamage,
        /// <summary>추가 방어도.</summary>
        ExtraBlock,
        /// <summary>방어도 절반(Amount = 줄어든 양).</summary>
        HalveBlock,
        /// <summary>무작위 피해.</summary>
        RandomDamage,
        /// <summary>방어도 차감(Amount = 차감량, 눈에 더해진다).</summary>
        SpendBlock
    }

    /// <summary>효과가 만든 별도 사건 항목(추가 피해·추가 방어도·방어도 절반·무작위 피해·방어도 차감).</summary>
    public sealed class CardEvent : CardRecord
    {
        public CardEventKind Kind { get; }

        /// <summary>피해·획득 방어도·줄어든 방어도의 양.</summary>
        public BigInteger Amount { get; }

        /// <summary>피해 사건의 막힌 양·막히지 않은 양(적 편이면 0).</summary>
        public BigInteger Blocked { get; }

        public BigInteger Unblocked { get; }

        /// <summary>자기 방어도를 바꾸는 사건(ExtraBlock·HalveBlock·SpendBlock)의 전후 값. 그 밖은 0.</summary>
        public BigInteger BlockBefore { get; }

        public BigInteger BlockAfter { get; }

        internal CardEvent(CardEventKind kind, int dieNumber, int pass, BigInteger amount, BigInteger blocked,
            BigInteger unblocked, BigInteger blockBefore, BigInteger blockAfter)
            : base(dieNumber, pass)
        {
            Kind = kind;
            Amount = amount;
            Blocked = blocked;
            Unblocked = unblocked;
            BlockBefore = blockBefore;
            BlockAfter = blockAfter;
        }
    }

    /// <summary>카드 한 장 처리 결과(순서 있는 항목 목록 + 합계).</summary>
    public sealed class CardEvaluation
    {
        /// <summary>이 평가가 어느 카드의 것인가(적 턴은 카드마다 Resolve하므로 호출부가 카드별로 묶는다).</summary>
        public CardDefinition Card { get; }

        /// <summary>주사위 결과 항목과 사건 항목이 일어난 순서대로 섞인 목록.</summary>
        public IReadOnlyList<CardRecord> Entries { get; }

        /// <summary><see cref="Entries"/> 중 주사위 결과 항목만(처리한 순서: 1번 첫 사용, 재사용, 2번 …).</summary>
        public IReadOnlyList<CardDieUse> Uses { get; }

        /// <summary><see cref="Entries"/> 중 사건 항목만.</summary>
        public IReadOnlyList<CardEvent> Events { get; }

        /// <summary>이 카드가 준 피해의 합(공 결과 + 추가 피해 + 무작위 피해). 적 편의 「타격 합」이 이것이다.</summary>
        public BigInteger DamageDealt { get; }

        /// <summary>합계 중 막힌 양(적 편이면 0).</summary>
        public BigInteger Blocked { get; }

        /// <summary>합계 중 막히지 않은 양(적 편이면 0). 플레이어의 오버킬 판정에 쓴다.</summary>
        public BigInteger Unblocked { get; }

        /// <summary>모든 피해의 막힘이 정해졌는가(적 편이면 false, 피해가 없었으면 true).</summary>
        public bool BlockKnown { get; }

        /// <summary>얻은 방어도의 합(수 결과 + 추가 방어도). 줄어든 양은 <see cref="BlockLost"/>.</summary>
        public BigInteger BlockGained { get; }

        /// <summary>방어도 절반·방어도 차감으로 줄어든 양의 합.</summary>
        public BigInteger BlockLost { get; }

        /// <summary>BlockGained − BlockLost(이 카드가 바꾼 자기 방어도의 순변화).</summary>
        public BigInteger NetBlock => BlockGained - BlockLost;

        /// <summary>카드가 끝난 뒤의 자기 방어도(플레이어 편이면 PlayerBlock, 적 편이면 EnemyBlock).</summary>
        public BigInteger OwnBlockAfter { get; }

        /// <summary>카드가 끝난 뒤의 상대 방어도.</summary>
        public BigInteger OpponentBlockAfter { get; }

        /// <summary>
        /// 상대 인력이 0 이하가 되어 카드가 거기서 끝났고, 하지 않은 단계(남은 주사위·결과·after·재사용)가 남아 있었는가.
        /// 남은 효과의 조건까지는 보지 않는다(남은 after 효과가 있으면 true).
        /// </summary>
        public bool StoppedEarly { get; }

        /// <summary>사용 기록마다의 원래 눈(호환용 목록).</summary>
        public IReadOnlyList<BigInteger> RawRolls { get; }

        /// <summary>사용 기록마다의 지금 눈(호환용 목록).</summary>
        public IReadOnlyList<BigInteger> AdjustedRolls { get; }

        internal CardEvaluation(CardDefinition card, List<CardRecord> entries, BigInteger damageDealt, BigInteger blocked,
            BigInteger unblocked, bool blockKnown, BigInteger blockGained, BigInteger blockLost, BigInteger ownBlockAfter,
            BigInteger opponentBlockAfter, bool stoppedEarly)
        {
            Card = card;
            Entries = entries.AsReadOnly();
            Uses = entries.OfType<CardDieUse>().ToList().AsReadOnly();
            Events = entries.OfType<CardEvent>().ToList().AsReadOnly();
            DamageDealt = damageDealt;
            Blocked = blocked;
            Unblocked = unblocked;
            BlockKnown = blockKnown;
            BlockGained = blockGained;
            BlockLost = blockLost;
            OwnBlockAfter = ownBlockAfter;
            OpponentBlockAfter = opponentBlockAfter;
            StoppedEarly = stoppedEarly;
            RawRolls = Uses.Select(use => use.RawValue).ToList().AsReadOnly();
            AdjustedRolls = Uses.Select(use => use.FinalValue).ToList().AsReadOnly();
        }
    }
}
