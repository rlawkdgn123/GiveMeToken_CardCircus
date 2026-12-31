using System;
using System.Linq;

namespace Game.Core.Combat
{
    public sealed partial class BattleState
    {
        // 검토 순번 192~290. 손패에서 버려진 원본의 잔향과 제출된 원본의 효과를 구분한다.
        private void DraftD(DraftStep step, int n, DraftRoll r)
        {
            switch (step)
            {
                case DraftStep.Submit:
                    if (n == 257 || n == 260) DraftChoose(1);
                    if (n == 259) Self.Warmup += Math.Min(3, r.Remaining);
                    if (n == 280) Self.Warmup++;
                    break;
                case DraftStep.Echo:
                    LaterEcho(n, r);
                    break;
                case DraftStep.Before:
                    LaterBefore(n, r);
                    break;
                case DraftStep.After:
                    LaterAfter(n, r);
                    break;
            }
        }

        private void LaterEcho(int n, DraftRoll r)
        {
            switch (n)
            {
                case 192: DraftPreserve(1, 1, true); break;
                case 193: DraftChoose(1, 1, true); break;
                case 194: if (hand.Count == 2) DraftPreserve(1, 2, true); break;
                case 195: Self.Momentum++; break;
                case 196: if (Self.Momentum <= 4) Self.Momentum += 2; break;
                case 197:
                    if (Self.Momentum == 8 || Self.Momentum == 9) Self.Momentum = 10;
                    if (Self.Momentum == 18 || Self.Momentum == 19) Self.Momentum = 20;
                    break;
                case 198: if (Self.Unluck > 0) Self.Luck++; break;
                case 199: if (r.Count >= 3 && Self.Luck == 0) Self.Luck++; break;
                case 200: if (Foe.Bleed == 0) Foe.Bleed++; break;
                case 201: if (Foe.Bleed == 4 || Foe.Bleed == 9 || Foe.Bleed == 14) Foe.Bleed++; break;
                case 202: if (Foe.Bleed >= 5 && Foe.Wound == 0) Foe.Wound++; break;
                case 203: Self.Barrier += 2; break;
                case 204: Self.Counter++; break;
                case 205: if (PlayerBlock >= 8) Self.Counter += 2; break;
                case 206: if (Foe.Curse == 0) Foe.Curse += 3; break;
                case 207: if (Foe.Curse >= 1 && Foe.Curse <= 19) Foe.Curse += 2; break;
                case 208: if (Self.Warmup == 0) Self.Warmup++; break;
                case 209: if (Foe.Weak == 0) Foe.Weak++; break;
            }
        }

        private bool LaterSpend(int amount)
        {
            if (Self.Momentum < amount) return false;
            Self.Momentum -= amount;
            return true;
        }

        private void LaterManifest(int bonusLimit = 0)
        {
            int curse = Foe.Curse;
            if (curse <= 0) return;
            Foe.Curse = 0;
            DraftHit(curse + Math.Min(curse, bonusLimit));
        }

        private void LaterBefore(int n, DraftRoll r)
        {
            int s = r.Slot;
            var eye = r.Eye;
            bool even = eye % 2 == 0;

            void Replace(bool when, int bonus)
            {
                if (r.Rerolled) r.Bonus += bonus;
                else if (when) r.Reroll = true;
            }

            switch (n)
            {
                case 192: if (s == 2) r.Bonus += 2 * PreservedCount(); break;
                case 193: if (s == 3) r.Bonus += Math.Min(3, r.DiscardCount) * 3; break;
                case 196: if (s == 2 && Self.Momentum >= 6) r.Bonus += 4; break;
                case 201: if (s == 2) r.Bonus += Math.Min(5, Foe.Bleed / 3); break;
                case 205: if (s == 3) r.Bonus += Math.Min(3, r.DiscardCount) * 2; break;
                case 210: Replace(eye <= 2, 3); break;
                case 211: Replace(eye <= 3, 2); break;
                case 212: if (s == 2) Replace(eye <= 1, 6); break;
                case 213: if (s == 1 || s == 3) Replace(eye <= 2, 0); break;
                case 214: if (s == 1 || s == 4) Replace(eye <= 3, 2); break;
                case 215: if (s == 4) Replace(eye * 6 < r.Faces.Aggregate((a,b) => a+b), 5); break;
                case 218: r.Bonus += 2; break;
                case 219: if (s == 1 && !even) r.Bonus += 4; break;
                case 220: if (s >= 2 && even) r.Bonus += 3; break;
                case 221: if (s == 4 && eye % 3 == 0) r.Bonus += 6; break;
                case 222: r.Pierce = true; break;
                case 223: if (s == 2 && even) r.Pierce = true; break;
                case 224:
                    if (s == 1) r.Pierce = true;
                    if (s == 2 && EnemyBlock > 0) r.Bonus += 5;
                    break;
                case 225: if ((s == 1 || s == 3) && !even) r.Pierce = true; break;
                case 226: if (s == 4) r.Pierce = true; break;
                case 227:
                    if (s == 2 || s == 4) r.Pierce = true;
                    if (s == 4 && EnemyBlock >= 10) r.Bonus += 6;
                    break;
                case 228: r.Bonus += 9; break;
                case 229: r.Bonus += 6; break;
                case 230: r.Bonus += s == 1 ? 5 : 10; break;
                case 231: if (s == 1 || s == 3) r.Bonus += 8; break;
                case 232: r.Bonus += 6; break;
                case 250: if (s == 4 && eye == r.Faces.Max()) { r.Bonus += 5; r.Pierce = true; } break;
                case 253: if (s == 4) Replace(eye == 1 && r.Faces.Max() >= 8, 4); break;
                case 255:
                    if (s == 4 && r.Faces.Distinct().Count() == 2)
                    {
                        if (eye == r.Faces.Min()) Self.Momentum += 5;
                        else if (LaterSpend(4)) r.Bonus += 8;
                    }
                    break;
                case 261: Replace(!r.Rerolled && eye <= 1 && LaterSpend(2), 7); break;
                case 263: if (s == 3 && EnemyBlock > 0 && LaterSpend(6)) { r.Bonus += 6; r.Pierce = true; } break;
                case 275: if (s == 3 && Foe.Curse >= 12) { r.Bonus += 5; r.Pierce = true; } break;
                case 277: if (s == 4) Replace(eye <= 1, 0); break;
                case 279: if (s == 4 && eye == r.Faces.Max()) r.Pierce = true; break;
                case 281: if (r.Retentions >= 1) r.Bonus += 4; break;
                case 285: if (s == 2 && r.Eyes[1] <= 2) r.Bonus += 6; break;
                case 286: if (s == 2) r.Bonus += Capped(6, r.Eyes[1] / 2); break;
                case 287: if (s == 3 && r.Eyes[1] + r.Eyes[2] >= 8) r.Bonus += 7; break;
                case 288: if (s == 4 && eye > r.Eyes[1]) r.Bonus += 8; break;
                case 289: if (s == 4 && (r.Eyes[2] + eye) % 3 == 0) r.Bonus += 9; break;
                case 290:
                    if (s == 4)
                        for (int i = 1; i <= 3; i++)
                            if (r.Eyes[i] < eye) r.Bonus += 4;
                    break;
            }
        }

        private void LaterAfter(int n, DraftRoll r)
        {
            int s = r.Slot;
            var eye = r.Eye;
            bool even = eye % 2 == 0;
            void Repeat(bool when)
            {
                if (when && !r.Reused) r.Reuse = 1;
            }

            switch (n)
            {
                case 194: if (s == 4 && r.Result >= 8) DraftChoose(2); break;
                case 195: Self.Momentum += 2; break;
                case 197: if (s == 4 && !r.Reused && LaterSpend(10)) r.Reuse = 1; break;
                case 198: if (s == 2 && r.Result <= 1) Self.Luck++; break;
                case 199: if (s == 2) Foe.Unluck++; break;
                case 200: case 201: if (s == 1) Foe.Bleed += 2; break;
                case 202: if (s == 3 && r.Damage > 0) Foe.Bleed += 3; break;
                case 203: Self.Barrier += 3; break;
                case 204: if (s == 2) Self.Counter += 2; break;
                case 206: if (s == 2) Foe.Curse += 4; break;
                case 207:
                    if (s == 4)
                    {
                        if (r.Result >= 8) Foe.Curse += 2;
                        LaterManifest();
                    }
                    break;
                case 208: if (s == 3) Self.Warmup += 2; break;
                case 209: if (s == 4 && r.Result >= 8) Foe.Weak += 2; break;
                case 216: if (s == 2 && RemainingEnemyCount == 1) DraftDelay(1); break;
                case 217: if (s == 4 && eye >= 10) DraftDelay(1); break;
                case 233: Repeat(eye <= 1); break;
                case 234: Repeat(s == 1 && eye % 3 == 0); break;
                case 235: Repeat(s == 3 && eye <= 1); break;
                case 236: Repeat(s == 3 && even); break;
                case 237: Repeat(s == 4 && !even); break;
                case 238:
                    if (s == 4 && !r.Reused && r.Faces.Distinct().Count() == 6)
                        r.Reuse = eye == r.Faces.Max() ? 2 : 1;
                    break;
                case 239: if (s == 2 && eye == 0) Self.Momentum += 8; break;
                case 240: if (s == 4 && eye == 0) Self.Warmup += 4; break;
                case 241: if (s == 4) Self.Momentum += Math.Min(3, r.Faces.Count(x => x == 0)) * 2; break;
                case 242: if (s == 3 && eye == 1) Self.Counter += 5; break;
                case 243: if (s == 4 && eye == 1) Self.Counter += 6; break;
                case 244: if (s == 4 && even) Self.Barrier += 10; break;
                case 245: if (s == 3 && even) Foe.Weak += 2; break;
                case 246: if (s == 4 && !even) Foe.Bleed += 3; break;
                case 247: if (s == 3 && !even) Foe.Bleed += eye >= 7 ? 4 : 2; break;
                case 248: if (s == 4 && eye % 3 == 0) Foe.Wound++; break;
                case 249: if (s == 4 && eye % 3 == 0 && Foe.Bleed >= 5) Foe.Wound += 2; break;
                case 251: if (s == 4 && r.Faces.Min() >= 5) DraftChoose(2); break;
                case 252: Repeat(s == 4 && r.Faces.Distinct().Count() == 6 && r.Faces.Count(x => x < eye) < 2); break;
                case 254:
                    // 같은 면의 쌍을 모두 센 뒤 한 대상에 합산한다.
                    if (s == 4) DraftPreserve(r.Faces.Count(x => x == eye) / 2);
                    break;
                case 256:
                    if (s == 4 && !r.Reused && r.Faces.Distinct().Count() == 2)
                    {
                        if (eye == r.Faces.Min()) Self.Momentum += 6;
                        else if (LaterSpend(6)) r.Reuse = 1;
                    }
                    break;
                case 257: Self.Warmup++; break;
                case 258: if (s == 2) Self.Momentum += Math.Min(3, r.Retentions) * 2; break;
                case 260: if (s == 4) Self.Momentum += eye == 0 ? 6 : 2; break;
                case 262:
                    if (s == 1) Self.Momentum += 2;
                    if (s == 2 && LaterSpend(4)) Self.Warmup += 3;
                    break;
                case 263: if (s == 1) Self.Momentum += 2; break;
                case 264: if (s == 3 && LaterSpend(6)) Self.Luck++; break;
                case 265:
                    if (s == 1) Self.Barrier += 5;
                    if (s == 2) Foe.Weak++;
                    break;
                case 266:
                    if (s == 1) Foe.Weak++;
                    if (s == 3) Self.Counter += Math.Min(2, Foe.Weak) * 2;
                    break;
                case 267:
                    if (s == 1) Self.Barrier += 6;
                    if (s == 3 && PlayerBlock >= 10) Self.Counter += 4;
                    break;
                case 268:
                    if (s == 2) Self.Barrier += 6;
                    if (s == 4 && even) Foe.Weak += 2;
                    break;
                case 269: Foe.Bleed += LaterSpend(2) ? 5 : 2; break;
                case 270:
                    if (s == 2)
                    {
                        Foe.Bleed += 2;
                        if (Foe.Bleed >= 5) Foe.Weak++;
                    }
                    break;
                case 271:
                    if (s == 1) Foe.Bleed += 2;
                    if (s == 3) { Repeat(!even); Foe.Bleed++; }
                    break;
                case 272:
                    if (s == 2) Foe.Bleed += 2;
                    if (s == 3) Foe.Weak++;
                    if (s == 4 && eye % 3 == 0 && Foe.Bleed >= 5) Foe.Wound++;
                    break;
                case 273: Foe.Curse += Math.Min(3, r.Retentions) * 3; break;
                case 274:
                    if (s == 1) Foe.Curse += 4;
                    if (s == 2) Self.Momentum += Math.Min(4, Foe.Curse / 5);
                    break;
                case 275: if (s == 2) Foe.Curse += 4; break;
                case 276: if (s == 4 && Foe.Curse > 0 && LaterSpend(5)) LaterManifest(Capped(16, r.Result)); break;
                case 277: if (s == 4 && r.Rerolled) Self.Warmup += 2; break;
                case 278:
                    if (s == 4 && r.Faces.Distinct().Count() == 2)
                    {
                        if (eye == r.Faces.Min()) Self.Momentum += 4;
                        else if (LaterSpend(3)) Self.Counter += 5;
                    }
                    break;
                case 279: if (s == 3 && eye <= 1) Self.Luck++; break;
                case 280: Repeat(s == 4 && r.Faces.Distinct().Count() == 6); break;
                case 282: if (s == 2 && Self.Momentum <= 4) Self.Momentum += 3; break;
                case 283: if (s == 3) Self.Warmup += eye == 0 ? 3 : 1; break;
                case 284:
                    if (s == 4)
                    {
                        if (even) Foe.Curse += 6;
                        else LaterManifest();
                    }
                    break;
            }
        }
    }
}
