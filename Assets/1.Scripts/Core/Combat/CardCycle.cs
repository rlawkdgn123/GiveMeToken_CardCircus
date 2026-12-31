using System;

namespace Game.Core.Combat
{
    /// <summary>카드 정의에 공유되는 교체 효과. 개별 복사본의 수치는 BattleCard에 둔다.</summary>
    public sealed class CardCycle
    {
        public static CardCycle None { get; } = new CardCycle();
        public int Settle { get; }
        public bool Exhaust { get; }
        public bool ReturnToDraw { get; }
        public int PreserveOnSubmit { get; }
        public int RandomTargets { get; }
        public bool SubmitPreservedOnly { get; }
        public int EchoPreserve { get; }
        public int EchoMomentum { get; }
        public int EchoMomentumMax { get; }
        public int EchoWarmup { get; }
        public bool EchoOnlyEmpty { get; }
        public int PerRetention { get; }
        public int PerRemaining { get; }
        public int PerPreserved { get; }
        public int BonusSlot { get; }
        public int RetainedThreshold { get; }
        public int ThresholdBonus { get; }
        public int ReinforcePreserved { get; }
        public int UseMomentum { get; }
        public int UseWarmup { get; }
        public int MomentumThreshold { get; }
        public int MomentumBonus { get; }
        public int SecondRetentionSlot { get; }
        public int SecondPerRetention { get; }
        public int BonusCap { get; }
        public bool HasEcho => draftEcho || EchoPreserve > 0 || EchoMomentum > 0 || EchoWarmup > 0;

        // randomTargets 0은 전체, bonusSlot 0은 모든 슬롯의 결과에 적용한다.
        private readonly bool draftEcho;
        public CardCycle(int settle = 0, bool exhaust = false, bool returnToDraw = false,
            int preserveOnSubmit = 0, int randomTargets = 0, int echoPreserve = 0, int echoMomentum = 0,
            int echoWarmup = 0, int perRetention = 0, int perRemaining = 0, int perPreserved = 0,
            int bonusSlot = 1, int retainedThreshold = 0, int thresholdBonus = 0, int reinforcePreserved = 0,
            bool submitPreservedOnly = false, int useMomentum = 0, int useWarmup = 0, int echoMomentumMax = 20,
            int momentumThreshold = 0, int momentumBonus = 0, bool echoOnlyEmpty = false,
            int secondRetentionSlot = 0, int secondPerRetention = 0, int bonusCap = int.MaxValue, bool draftEcho = false)
        {
            if (exhaust && returnToDraw) throw new ArgumentException("Exhaust and return cannot coexist.");
            if (bonusSlot < 0 || bonusSlot > CardEvaluator.DiceCount) throw new ArgumentOutOfRangeException(nameof(bonusSlot));
            if (echoMomentumMax > 20) throw new ArgumentOutOfRangeException(nameof(echoMomentumMax));
            if (secondRetentionSlot < 0 || secondRetentionSlot > CardEvaluator.DiceCount || secondPerRetention < 0 || bonusCap < 0)
                throw new ArgumentOutOfRangeException(nameof(secondRetentionSlot));
            this.draftEcho = draftEcho;
            SecondRetentionSlot = secondRetentionSlot;
            SecondPerRetention = secondPerRetention;
            BonusCap = bonusCap;
            foreach (int value in new[] { settle, preserveOnSubmit, randomTargets, echoPreserve, echoMomentum,
                echoWarmup, perRetention, perRemaining, perPreserved, retainedThreshold, thresholdBonus,
                reinforcePreserved, useMomentum, useWarmup, echoMomentumMax, momentumThreshold, momentumBonus })
                if (value < 0) throw new ArgumentException("Cycle amounts cannot be negative.");
            Settle = settle;
            Exhaust = exhaust;
            ReturnToDraw = returnToDraw;
            PreserveOnSubmit = preserveOnSubmit;
            RandomTargets = randomTargets;
            SubmitPreservedOnly = submitPreservedOnly;
            EchoPreserve = echoPreserve;
            EchoMomentum = echoMomentum;
            EchoMomentumMax = echoMomentumMax;
            EchoWarmup = echoWarmup;
            EchoOnlyEmpty = echoOnlyEmpty;
            PerRetention = perRetention;
            PerRemaining = perRemaining;
            PerPreserved = perPreserved;
            BonusSlot = bonusSlot;
            RetainedThreshold = retainedThreshold;
            ThresholdBonus = thresholdBonus;
            ReinforcePreserved = reinforcePreserved;
            UseMomentum = useMomentum;
            UseWarmup = useWarmup;
            MomentumThreshold = momentumThreshold;
            MomentumBonus = momentumBonus;
        }
    }

    /// <summary>손패에서 분리하기 직전의 수치. 이후 보존이 소진되거나 다른 복사본이 뽑혀도 변하지 않는다.</summary>
    public readonly struct CardSubmission
    {
        public int Retentions { get; }
        public int Remaining { get; }
        public int PreservedCount { get; }

        internal CardSubmission(BattleCard card, int preservedCount)
        {
            Retentions = card.Retentions;
            Remaining = card.Preservation;
            PreservedCount = preservedCount;
        }
    }

    internal interface ICardCycleSide
    {
        System.Numerics.BigInteger ResultBonus(int slot);
        void AfterResult(int slot);
    }
}
