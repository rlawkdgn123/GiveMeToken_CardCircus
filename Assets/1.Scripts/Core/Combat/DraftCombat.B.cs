using System;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    public sealed partial class BattleState
    {
        private void DraftB(DraftStep step, int n, DraftRoll r)
        {
            int i = r.Slot;
            int b = Foe.Bleed;
            if (step == DraftStep.Submit)
            {
                if (n == 71) Self.Luck++;
                if (n == 77) Self.Unluck += 2;
                if (n == 82) Self.Luck += 4;
                return;
            }
            if (step == DraftStep.Done)
            {
                if (n == 70) Self.Unluck += 3;
                if (n == 81) Self.Unluck += 4;
                return;
            }
            if (step == DraftStep.Before)
            {
                switch (n)
                {
                    case 65: r.ZeroResult = true; break;
                    case 69: r.Bonus += 12; break;
                    case 76: if (i == 1) r.Bonus += 16; break;
                    case 80: if (i > 1) r.Bonus += 12; break;
                    case 86: case 103: r.Bonus += Math.Min(5, b / 2); break;
                    case 87: r.Bonus += Math.Min(10, b); break;
                    case 94: if (i == 2) r.Bonus += Math.Min(10, b); break;
                    case 108: r.Bonus += Math.Min(6, b / 2 * 2); break;
                    case 113:
                        r.Bonus += (int)BigInteger.Min(20, PlayerBlock / 2);
                        PlayerBlock = 0;
                        break;
                }
                return;
            }
            if (step != DraftStep.After) return;
            switch (n)
            {
                case 64: Self.Luck++; break;
                case 65: Self.Luck += 2; break;
                case 66: case 73: if (i == 1 && r.Result <= 1) Self.Luck += 2; break;
                case 67: Foe.Unluck++; break;
                case 68: if (r.Result <= 1) Foe.Unluck += 2; break;
                case 69: case 76: case 80: if (i == 1) Self.Unluck += 2; break;
                case 70: if (!r.Reused) r.Reuse++; break;
                case 71: Self.Unluck++; break;
                case 72: case 78:
                    if (i != 1) break;
                    if (r.Result % 2 == 0) Self.Luck += n == 72 ? 3 : 1;
                    else Self.Unluck += n == 72 ? 4 : 1;
                    break;
                case 74: case 77: if (i == 2) Self.Luck += 2; break;
                case 75: if (i == 2) Foe.Unluck += 2; break;
                case 79: if (i == 3) Foe.Unluck += Capped(3, r.Result / 5); break;
                case 81: if (i == 3 && !r.Reused) r.Reuse += 2; break;
                case 82: if (i == 4) Self.Unluck++; break;
                case 83: Foe.Bleed += 3; break;
                case 84: if (r.Damage > 0) Foe.Bleed += 4; break;
                case 85: Foe.Bleed += Capped(5, 1 + r.Result / 4); break;
                case 88: Foe.Wound++; break;
                case 89: if (b >= 5) Foe.Wound += 2; break;
                case 90: if (r.Damage > 0) Foe.Wound += 2; break;
                case 91: Foe.Bleed += i; break;
                case 92: if (i == 2) Foe.Bleed += 2; break;
                case 93: if (i == 1) Foe.Bleed += 2; else if (r.Damage > 0) Foe.Bleed += 3; break;
                case 94: if (i == 1) Foe.Bleed += 2; break;
                case 95: if (i == 1) Foe.Wound++; else Foe.Bleed += 2; break;
                case 96: if (i == 2) Foe.Wound++; break;
                case 97: if (i == 1) Foe.Bleed += 2; else if (b >= 5) Foe.Wound += 2; break;
                case 98: if (i == 2 && r.Eye == r.Faces.Max()) Foe.Wound += 2; break;
                case 99: if (i == 2) Foe.Wound += 2; break;
                case 100: if (i == 2) Foe.Wound += Math.Min(3, b / 5); break;
                case 101:
                    if (i == 1 && b >= 10 && !r.Reused) r.Reuse++;
                    if (i == 2) Foe.Bleed += 2;
                    break;
                case 102: if (i != 2) Foe.Bleed++; break;
                case 104: if (i >= 2 && r.Damage > 0) Foe.Bleed += 3; break;
                case 105:
                    if (i == 2) Foe.Bleed += 2;
                    if (i == 3 && b >= 10) Foe.Wound += 3;
                    break;
                case 106:
                    if (i == 1) Foe.Bleed += 2;
                    if (i == 3 && b >= 15 && !r.Reused) r.Reuse += 2;
                    break;
                case 107: Foe.Bleed++; break;
                case 109:
                    if (i <= 2) Foe.Bleed += 2;
                    if (i == 4) { Foe.Bleed = 0; Foe.Wound += Math.Min(5, b / 4); }
                    break;
                case 110: Self.Barrier += 6; break;
                case 111: Self.Barrier += Capped(10, r.Result); break;
                case 112: Self.Counter += 4; break;
                case 114: if (i == 2) Self.Barrier += 8; break;
                case 115: if (i == 1) Self.Barrier += 5; break;
                case 116: Self.Counter += 2; break;
                case 117: if (i == 2) Self.Counter += 5; break;
                case 118: if (i == 3) Self.Barrier += (int)BigInteger.Min(15, PlayerBlock / 2); break;
                case 119: if (i <= 2) Self.Counter += 3; break;
                case 120: if (i == 4 && r.Result >= 10) Self.Barrier += 18; break;
                case 121: Self.Barrier += 2; break;
                case 122: if (i == 4) Self.Counter += 4; break;
            }
        }
    }
}
