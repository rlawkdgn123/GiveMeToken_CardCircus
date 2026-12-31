using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    public sealed class DraftStatus
    {
        public int Luck, Unluck, Warmup, Momentum, Bleed, Wound, Barrier, Counter, Curse, Saving, Excess, Weak, Sealed;

        internal void Normalize()
        {
            int cancel = Math.Min(Luck, Unluck);
            Luck -= cancel;
            Unluck -= cancel;
            Momentum = Math.Min(20, Momentum);
            Bleed = Math.Min(20, Bleed);
            Wound = Math.Min(5, Wound);
        }

        internal BigInteger Fix(BigInteger value, BigInteger low, BigInteger high)
        {
            if (Luck > 0) { Luck--; return high; }
            if (Unluck > 0) { Unluck--; return low; }
            return value;
        }

        internal void End()
        {
            if (Wound > 0) Wound--;
            Sealed = Excess = Weak = 0;
        }
    }

    public sealed partial class BattleState
    {
        public DraftStatus Self { get; } = new DraftStatus();
        public DraftStatus Foe { get; } = new DraftStatus();
        public int PendingPreservation { get; private set; }
        private int[] preservationTargets = Array.Empty<int>();
        private int echoTarget = -1;
        public void SetEchoPreservationTarget(int instanceId) => echoTarget = instanceId;
        public void SetPreservationTargets(params int[] instanceIds) =>
            preservationTargets = instanceIds?.ToArray() ?? Array.Empty<int>();

        public void AssignPreservation(int index)
        {
            if (index < 0 || index >= hand.Count) throw new ArgumentOutOfRangeException(nameof(index));
            hand[0].Preservation -= PendingPreservation;
            hand[index].Preservation += PendingPreservation;
            PendingPreservation = 0;
        }

        private enum DraftStep { Submit, Echo, Use, Before, After, Done }
        private sealed class DraftRoll
        {
            public int Slot, Reuse, Count, DiscardCount, Retentions, Remaining, All, Pass;
            public BigInteger Eye, Result, Damage, Bonus;
            public BigInteger Original => Eye;
            public BigInteger[] Faces, Eyes = new BigInteger[5], Results = new BigInteger[5];
            public bool Reroll, Rerolled, Reused, ZeroResult, Pierce;
            public readonly List<CardRecord> Entries = new List<CardRecord>();
            public BigInteger Blocked, BlockGained;
            public BossPhaseTransition Transition;
        }

        private DraftRoll activeDraft;
        private DraftStep currentStep;

        private void ApplyDraft(DraftStep step, int number)
        {
            if (number == 0) return;
            currentStep = step;
            if (number <= 63) DraftA(step,number,activeDraft);
            else if (number <= 122) DraftB(step,number,activeDraft);
            else if (number <= 191) DraftC(step,number,activeDraft);
            else DraftD(step,number,activeDraft);
            Self.Normalize();
            Foe.Normalize();
        }

        private void DraftChoose(int amount, int count = 1, bool retainedOnly = false)
        {
            // After draw, allocate to the leftmost card until the player confirms the new target.
            if (currentStep == DraftStep.After && count == 1 && hand.Count > 0)
            {
                hand[0].Preservation += amount;
                PendingPreservation += amount;
                return;
            }
            var choices = hand.Where(c => !retainedOnly || c.Retentions > 0)
                .OrderBy(c =>
                {
                    if (currentStep == DraftStep.Echo && c.InstanceId == echoTarget) return -1;
                    int index = Array.IndexOf(preservationTargets, c.InstanceId);
                    return index < 0 ? int.MaxValue : index;
                });
            foreach (var c in choices.Take(count)) c.Preservation += amount;
        }

        private void DraftPreserve(int amount, int count = 1, bool retainedOnly = false, bool zeroOnly = false)
        {
            if (amount <= 0) return;
            // During Echo the hand consists only of retained cards, including those now at zero.
            GrantPreservation(amount,count,retainedOnly && currentStep != DraftStep.Echo,zeroOnly);
        }

        private int DraftRandom(int max) => random.Next(max);
        private void DraftHeal(int amount) => PlayerHealth += amount;
        private void DraftDelay(int amount)
        {
            enemyDeck?.Delay(amount);
            RemainingEnemyCount += amount;
        }

        private void DraftHit(int amount, bool pierce = false)
        {
            var before = EnemyBlock;
            var blocked = DealDraftHit(amount,pierce);
            var r = activeDraft;
            r.Entries.Add(new CardEvent(CardEventKind.ExtraDamage, r.Slot, r.Pass, amount, blocked, amount-blocked,
                before, EnemyBlock) { OwnBlockAfter = PlayerBlock, OpponentBlockAfter = EnemyBlock });
        }

        private BigInteger DealDraftHit(BigInteger amount, bool pierce)
        {
            var blocked = pierce ? 0 : BigInteger.Min(EnemyBlock, amount);
            EnemyBlock -= blocked;
            EnemyManpower -= amount - blocked;
            activeDraft.Blocked += blocked;
            activeDraft.Transition ??= CheckBossPhase();
            return blocked;
        }

        private static int Capped(int limit, BigInteger value) => (int)BigInteger.Min(limit, value);

        private CardEvaluation ResolveDraft(CardDefinition card, PlayerSide side, int warmup, BigInteger previous)
        {
            var r = activeDraft;
            var initialBlock = PlayerBlock;
            int n = card.DraftNumber;
            ApplyDraft(DraftStep.Use,n);
            for (int i = 1; i <= card.DiceCount; i++)
            {
                if ((Self.Sealed & (1 << (i-1))) != 0) continue;
                var die = card.Dice[i-1];
                r.Slot = i;
                r.Faces = dice[i-1].Faces.ToArray();
                int extra = 0;
                for (r.Pass = 0; r.Pass <= extra; r.Pass++)
                {
                    r.Reused = r.Pass > 0;
                    r.Rerolled = false;
                    var rerolls = new List<CardReroll>();
                    BigInteger first = 0;
                    while (true)
                    {
                        r.Reuse = 0;
                        r.Damage = 0;
                        r.Pierce = r.ZeroResult = r.Reroll = false;
                        r.Eye = Self.Fix(side.Roll(i),r.Faces.Min(),r.Faces.Max());
                        r.Eyes[i] = r.Eye;
                        if (r.Rerolled) rerolls.Add(new CardReroll(first, r.Eye, new BigInteger[]{r.Eye}));
                        else first = r.Eye;
                        r.Bonus = warmup - Self.Weak + r.All + (card.IsBasic ? baseCardFaceBonus : 0);
                        r.Result = BigInteger.Max(0, r.Eye + r.Bonus);
                        ApplyDraft(DraftStep.Before,n);
                        if (!r.Reroll || r.Rerolled) break;
                        PlayerBleed();
                        r.Rerolled = true;
                    }
                    r.Results[i] = r.Result = r.ZeroResult ? 0 : BigInteger.Max(0, r.Eye + r.Bonus);
                    BigInteger blocked = 0;
                    if (die.Kind == CardDieKind.Attack)
                    {
                        blocked = DealDraftHit(r.Result,r.Pierce);
                        r.Damage = r.Result - blocked;
                    }
                    else
                    {
                        PlayerBlock += r.Result;
                        r.BlockGained += r.Result;
                    }
                    r.Entries.Add(new CardDieUse(i,r.Pass,die.Kind,new BigInteger[]{first},rerolls.AsReadOnly(),
                        r.Eye,r.Eye,true,r.Result,blocked,r.Damage,true)
                        { OwnBlockAfter = PlayerBlock, OpponentBlockAfter = EnemyBlock });
                    ApplyDraft(DraftStep.After,n);
                    PlayerBleed();
                    if (!r.Reused) extra = r.Reuse;
                }
            }
            ApplyDraft(DraftStep.Done,n);
            BigInteger unblocked = previous - EnemyManpower;
            return new CardEvaluation(card,r.Entries,unblocked+r.Blocked,r.Blocked,unblocked,true,
                r.BlockGained,initialBlock+r.BlockGained-PlayerBlock,PlayerBlock,EnemyBlock,false);
        }

        internal BigInteger FinishEnemyRoll(BigInteger block, bool attack)
        {
            if (attack && Self.Counter > 0)
            {
                var absorbed = BigInteger.Min(block, Self.Counter);
                block -= absorbed;
                EnemyManpower -= Self.Counter - absorbed;
                Self.Counter /= 2;
            }
            if (Foe.Bleed > 0 && EnemyManpower > 0)
            {
                var absorbed = BigInteger.Min(block, Math.Max(0,Foe.Bleed-Foe.Wound));
                block -= absorbed;
                EnemyManpower -= BigInteger.Min(EnemyManpower-1, Foe.Bleed-absorbed);
                Foe.Bleed--;
            }
            return block;
        }

        private BigInteger RollEnemyAttack(BattleActionResult result)
        {
            var faces = Enemy.AttackFaces;
            var rolls = new List<BigInteger>();
            BigInteger sum = 0;
            for (int i = 0; i < CurrentAttackDiceCount && EnemyManpower > 0; i++)
            {
                if ((Foe.Sealed & (1 << i)) != 0) continue;
                var value = Foe.Fix(faces[random.Next(faces.Count)],faces.Min(),faces.Max());
                rolls.Add(value);
                sum += BigInteger.Max(0,value-Foe.Weak);
                EnemyBlock = FinishEnemyRoll(EnemyBlock,true);
            }
            result.EnemyAttackRolls = rolls.AsReadOnly();
            return sum;
        }

        private void PlayerBleed()
        {
            if (Self.Bleed <= 0) return;
            var blocked = BigInteger.Min(PlayerBlock, Math.Max(0, Self.Bleed-Self.Wound));
            PlayerBlock -= blocked;
            PlayerHealth -= BigInteger.Min(BigInteger.Max(0,PlayerHealth-1),Self.Bleed-blocked);
            Self.Bleed--;
        }
    }
}
