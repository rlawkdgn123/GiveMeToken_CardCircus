using System;
using System.Linq;

namespace Game.Core.Combat
{
    public sealed partial class BattleState
    {
        // Dice 검토 순번 123~191. 결과 보정은 방어도·피해 적용 전에, 부여 및 발현은 적용 후에 처리한다.
        private void DraftC(DraftStep step, int n, DraftRoll r)
        {
            int slot = r.Slot;
            if (step == DraftStep.Submit)
            {
                if (n == 173) Self.Warmup += 2;
                if (n == 181) Self.Warmup += 1;
                return;
            }

            if (step == DraftStep.Echo)
            {
                if (n == 191) DraftPreserve(1, retainedOnly: true, zeroOnly: true);
                return;
            }

            if (step == DraftStep.Before)
            {
                switch (n)
                {
                    case 127: r.Bonus += Math.Min(8, Foe.Curse / 4); break;
                    case 128: r.Bonus += Math.Min(12, Foe.Curse / 3); break;
                    case 130: if (Foe.Curse >= 15) r.Bonus += 6; break;
                    case 132: if (slot == 2 && Foe.Curse > 0) r.Bonus += 4; break;
                    case 133: if (slot == 2) r.Bonus += Math.Min(10, Foe.Curse / 3); break;
                    case 142: if (slot == 3 && Foe.Curse >= 10) r.Bonus += 10; break;
                    case 143: r.Bonus += Math.Min(6, Foe.Curse / 5); break;
                    case 144: if (slot == 3) r.Bonus += Math.Min(15, Foe.Curse / 2); break;
                    case 159:
                        if (slot == 4)
                        {
                            int kinds = r.Faces.Distinct().Count();
                            r.Bonus += 2 * kinds + (kinds == 6 && r.Faces.Min() >= 5 ? 6 : 0);
                        }
                        break;
                    case 170: r.Bonus -= 3; break;
                    case 178: if (slot == 3) r.Bonus += Math.Min(3, Foe.Weak) * 2; break;
                    case 185: if (slot == 2) r.Bonus += 8; break;
                    case 186: if (slot == 2 || slot == 3) r.Bonus += 6; break;
                    case 189: r.ZeroResult = true; break;
                }
                return;
            }

            if (step != DraftStep.After) return;
            var value = r.Result;
            var eye = r.Eye;
            switch (n)
            {
                case 123: Foe.Curse += 5; break;
                case 124: Foe.Curse += 4; break;
                case 125: Foe.Curse += Capped(12, value); break;
                case 126: if (eye <= 1) Foe.Curse += 10; break;
                case 129:
                case 130: ReleaseCurse(); break;
                case 131: Foe.Curse += 3; break;
                case 132:
                case 133: if (slot == 1) Foe.Curse += 4; break;
                case 134: if (slot == 2) Foe.Curse += Capped(5, value / 2) * 3; break;
                case 135: if (slot == 2 && eye % 2 == 0) Foe.Curse += 8; break;
                case 136: if (slot == 2 && eye % 2 == 1) ReleaseCurse(); break;
                case 137:
                    if (slot == 1) Foe.Curse += 3;
                    if (slot == 2 && eye % 3 == 0) Foe.Curse += 9;
                    break;
                case 138: if (slot == 2) Foe.Curse += Math.Min(10, Foe.Curse / 4); break;
                case 139: if (slot == 2) ReleaseCurse(pierce: true); break;
                case 140:
                    if (slot == 1) Foe.Curse += 5;
                    if (slot == 2 && eye <= 1) ReleaseCurse(Math.Min(15, Foe.Curse));
                    break;
                case 141: if (slot == 1 || slot == 3) Foe.Curse += 4; break;
                case 144: if (slot == 1) Foe.Curse += 5; break;
                case 145:
                    if (slot == 2) Foe.Curse += 4;
                    if (slot == 3) ReleaseCurse();
                    break;
                case 146: if (slot == 3) Foe.Curse += r.Faces.Count(face => face == r.Original) * 3; break;
                case 147: if (slot == 3) Foe.Curse += r.Faces.Distinct().Count() * 2; break;
                case 148:
                    if (slot == 1) Foe.Curse += 5;
                    if (slot == 3 && !r.Reused && Foe.Curse >= 20) r.Reuse++;
                    break;
                case 149: if (slot == 3 && eye % 3 == 0) ReleaseCurse(Math.Min(20, Foe.Curse)); break;
                case 150:
                    if (slot == 1) Foe.Curse += 3;
                    if (slot == 4) Foe.Curse += Capped(25, value);
                    break;
                case 151: if (slot == 4) Foe.Curse += Capped(6, value / 3) * 5; break;
                case 152:
                    if (slot == 1 || slot == 2) Foe.Curse += 4;
                    if (slot == 4) ReleaseCurse(Capped(25, value));
                    break;
                case 153:
                    // 미확정 소수점은 추가 피해 계산이 끝난 뒤 한 번만 버린다.
                    if (slot == 4) ReleaseCurse((int)Math.Min(40L, (long)Foe.Curse * Capped(4, value / 5) / 4));
                    break;
                case 154: if (slot == 4 && eye <= 1) Foe.Curse += 20; break;
                case 155: if (slot == 4) Foe.Curse += r.Faces.Count(face => face <= 1) * 4; break;
                case 156:
                    if (slot == 4 && eye <= 1) ReleaseCurse(Math.Min(40, Math.Min(40, Foe.Curse) * (2 - (int)eye)));
                    break;
                case 157:
                    if (slot == 4 && eye <= 1) Foe.Curse += 15;
                    if (slot == 4 && eye >= 15) ReleaseCurse(Math.Min(50, Foe.Curse));
                    break;
                case 158: if (slot == 4) Foe.Curse += r.Faces.Count(face => face == r.Original) * 4; break;
                case 160:
                    if (slot == 4 && r.Faces.Distinct().Count() == 1) ReleaseCurse(Math.Min(30, Foe.Curse));
                    break;
                case 161:
                    if (slot == 4 && r.Faces.Distinct().Count() == 6)
                    {
                        Foe.Curse += r.Faces.Min() >= 5 ? 12 : 6;
                        ReleaseCurse();
                    }
                    break;
                case 162:
                    if (slot != 4) break;
                    if (eye % 2 == 0) Foe.Curse += 14;
                    else ReleaseCurse(Foe.Curse >= 12 ? 6 : 0);
                    break;
                case 163:
                    if (slot == 4 && eye % 3 == 0)
                    {
                        Foe.Curse += 4;
                        Foe.Curse += Math.Min(20, Foe.Curse / 2);
                    }
                    break;
                case 164:
                    if (slot < 4) Foe.Curse += 3;
                    else if (eye % 3 == 0) ReleaseCurse(Math.Min(25, Foe.Curse));
                    break;
                case 165:
                    if (slot == 2) Foe.Curse += 6;
                    if (slot == 4) Foe.Curse += Capped(6, value / 3);
                    break;
                case 166: if (slot == 4) ReleaseCurse(value >= 8 ? 4 : 0); break;
                case 167: Self.Warmup += 2; break;
                case 168: Foe.Weak++; break;
                case 169: Self.Warmup += Capped(4, value / 4); break;
                case 170: Foe.Weak += 2; break;
                case 171: if (slot == 2) Self.Warmup += 2; break;
                case 172:
                case 176: if (slot == 2) Foe.Weak++; break;
                case 174: if (slot == 2) Foe.Weak += Capped(2, value / 5); break;
                case 175: if (slot == 3) Self.Warmup += r.Original % 3 == 0 ? 3 : 1; break;
                case 177: if (slot == 3) Self.Warmup += value >= 8 ? 4 : 2; break;
                case 178: if (slot == 1) Foe.Weak++; break;
                case 179: if (slot == 4) Self.Warmup += value >= 8 ? 3 : 2; break;
                case 180: if (slot == 4) Foe.Weak += value >= 8 ? 2 : 1; break;
                case 181: if (slot == 4) Self.Warmup += Capped(4, value / 5); break;
                case 182:
                    if (slot == 2) Foe.Weak++;
                    if (slot == 4) Foe.Weak += Capped(2, value / 6);
                    break;
                case 183: Self.Saving++; break;
                case 184: if (slot == 4) Self.Saving += Capped(3, value / 5); break;
                case 185: if (slot == 2) Self.Excess++; break;
                case 186: if (slot == 3) Self.Excess += 2; break;
                case 187: if (slot == 2 && value >= 8) Foe.Sealed |= 1 << 3; break;
                case 188: if (slot == 4 && value >= 12) Foe.Sealed |= 1 << DraftRandom(4); break;
                case 189: DraftHeal(2); break;
                case 190: if (slot == 3 && value >= 10) DraftHeal(5); break;
                case 191: DraftChoose(1); break;
            }
        }

        private void ReleaseCurse(int bonus = 0, bool pierce = false)
        {
            int consumed = Foe.Curse;
            Foe.Curse = 0;
            if (consumed > 0) DraftHit(consumed + bonus, pierce);
        }
    }
}
