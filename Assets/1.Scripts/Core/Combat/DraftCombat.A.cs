using System;

namespace Game.Core.Combat
{
    public sealed partial class BattleState
    {
        private bool SpendMomentum(int amount)
        {
            if (Momentum < amount) return false;
            Momentum -= amount;
            return true;
        }

        private void DraftA(DraftStep step, int n, DraftRoll r)
        {
            int i = r.Slot, t = r.Retentions, left = r.Remaining;
            if (step == DraftStep.Submit)
            {
                switch (n)
                {
                    case 5: case 17: DraftPreserve(2); break;
                    case 7: case 20: DraftChoose(1); break;
                    case 9: case 13: DraftPreserve(1,2); break;
                    case 10: DraftChoose(2); break;
                    case 15: DraftChoose(1,2); break;
                    case 18: DraftChoose(3); break;
                    case 19: case 31: DraftPreserve(1,0); break;
                    case 25: GrantPreservation(2,0,true,false); break;
                }
            }
            if (step == DraftStep.Use)
            {
                switch (n)
                {
                    case 8: GrantPreservation(1,0,true,false); break;
                    case 12: if (t >= 3) DraftHit(10); break;
                    case 43: GainMomentum(10); r.All = -4; break;
                    case 45: if (SpendMomentum(8)) r.All = 6; break;
                    case 49: r.All = Momentum / 3 * 2; Momentum = 0; break;
                    case 54: GainMomentum(14); r.All = -4; break;
                    case 55: if (SpendMomentum(12)) r.All = 6; break;
                    case 58: GainMomentum(7); break;
                    case 59: GainMomentum(20); r.All = -5; break;
                    case 61: if (SpendMomentum(16)) r.All = 6; break;
                    case 63: if (Momentum == 20) r.All = 4; break;
                }
            }
            if (step == DraftStep.Before)
            {
                int p = PreservedCount();
                switch (n)
                {
                    case 1: r.Bonus += 5*t; break;
                    case 2: r.Bonus += 3*t + (t >= 3 ? 6 : 0); break;
                    case 3: r.Bonus += 4*t; if (t >= 3) r.Reuse++; break;
                    case 4: r.Bonus += 4*left; break;
                    case 5: r.Bonus += 4*p; break;
                    case 7: r.Bonus += 3*left; break;
                    case 11: r.Bonus += 3*t; break;
                    case 12: if (i == 2) r.Bonus += 2*t; break;
                    case 13: if (i == 2) r.Bonus += 6*t; break;
                    case 14: if (i == 1) r.Bonus += 3*left; else if (left >= 2) r.Reuse++; break;
                    case 16: r.Bonus += Math.Min(9,3*p); break;
                    case 21: r.Bonus += i == 1 ? 2*t : i == 3 ? 5*t : 0; break;
                    case 22: if (i == 3) r.Reuse += Math.Min(3,t/2); break;
                    case 23: if (i == 2) r.Bonus += 2*t; else if (t >= i+1) r.Reuse++; break;
                    case 24: if (i == 2) r.Bonus += 3*left; else if (i == 3 && left >= 3) r.Reuse++; break;
                    case 26: if (i == 3) { r.Bonus += 3*p; if (p >= 2) r.Reuse++; } break;
                    case 27: r.Bonus += 2*t; break;
                    case 28: if (i == 1) r.Bonus += 2*t; if (i == 4 && t >= 3) r.Bonus += 15; break;
                    case 29: if (i%2 == 0) r.Bonus += 2*t; if (i == 4 && t >= 3) r.Reuse++; break;
                    case 30: r.Bonus += 2*left; break;
                    case 32: if (i <= 2) r.Bonus += 4*p; if (i == 4 && p >= 3) r.Reuse++; break;
                    case 34: r.Bonus -= 3; break;
                    case 37: case 47: if (SpendMomentum(4)) r.Bonus += 6; break;
                    case 38: if (!r.Reused && SpendMomentum(8)) r.Reuse++; break;
                    case 39: r.Bonus += Momentum/2*2; Momentum = 0; break;
                    case 40: r.Bonus += Momentum/3; break;
                    case 41: r.Bonus += Momentum == 20 ? 10 : Momentum >= 15 ? 5 : 0; break;
                    case 46: if (i == 2 && SpendMomentum(6)) r.Bonus += 9; break;
                    case 50: if (i == 2 && Momentum >= 10) r.Bonus += 6; break;
                    case 51: if (Momentum >= 10) r.Bonus += 5; break;
                    case 52: if (i == 2) { r.Bonus += Momentum/2*3; Momentum = 0; } break;
                    case 56: if (i == 3 && !r.Reused) { r.Reuse = Momentum/10; Momentum %= 10; } break;
                    case 57:
                        if (i == 1 && Momentum >= 15) r.Bonus += 9;
                        if (i == 2 && !r.Reused && SpendMomentum(10)) r.Reuse++;
                        break;
                    case 60: if (i == 4 && SpendMomentum(12)) r.Bonus += 18; break;
                    case 62: if (i%2 == 0 && !r.Reused && SpendMomentum(10)) r.Reuse++; break;
                }
            }
            if (step != DraftStep.After) return;
            switch (n)
            {
                case 6: DraftPreserve(Capped(3, r.Result/4)); break;
                case 20: if (i == 2) DraftPreserve(Capped(2, r.Result/4)); break;
                case 31: if (i == 4) DraftChoose(2); break;
                case 33: GainMomentum(4); break;
                case 34: GainMomentum(6); break;
                case 35: if (Momentum <= 4) GainMomentum(4); break;
                case 36: case 44: if (i == 1) GainMomentum(Capped(5, r.Result/3)); break;
                case 42: GainMomentum(i); break;
                case 46: case 52: if (i == 1) GainMomentum(2); break;
                case 48: GainMomentum(3); break;
                case 53: if (i != 2) GainMomentum(2); break;
                case 60: if (i == 2 || i == 3) GainMomentum(2); break;
            }
        }
    }
}
