using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BalanceTuner.Input;

namespace BalanceTuner.Eval
{
    /// <summary>
    /// 모의 평가기: 전투 없이 후보 내용만으로 결정적인 가짜 점수를 준다(상한·로그·후보표 동작 검증용).
    /// 같은 후보 입력 → 같은 점수·탈락. 밸런스 의미 없음.
    /// </summary>
    public sealed class MockCandidateEvaluator : ICandidateEvaluator
    {
        public string Name => "mock(no battles, fake deterministic score)";

        public CandidateEvaluation Evaluate(DeckDraft candidate, DeckDraft baseline)
        {
            var text = new StringBuilder();
            foreach (var row in candidate.Rows)
            {
                var deck = row.Deck;
                text.Append(row.Key).Append('|').Append(row.Manpower).Append('|')
                    .Append(string.Join(";", deck.dice.Select(die => string.Join(",", die.faces)))).Append('|')
                    .Append(string.Join(",", deck.cards)).Append('|').Append(deck.order).Append('|')
                    .Append(string.Join(",", (deck.chains ?? Array.Empty<Data.ChainJson>()).Select(chain => chain.from + ">" + chain.to))).Append('|')
                    .Append(deck.refill).Append(string.Join(",", deck.counts)).Append('|').Append(string.Join(",", deck.plays)).Append('\n');
            }

            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
            uint value = BitConverter.ToUInt32(hash, 0);
            return new CandidateEvaluation
            {
                Eliminated = value % 7 == 0,
                Score = (value % 100000) / 100.0,
                Fingerprint = Convert.ToHexString(hash, 0, 8),
                Summary = "mock",
                Battles = 0
            };
        }
    }
}
