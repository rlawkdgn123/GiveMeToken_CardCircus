using System;
using System.Linq;
using System.Text;
using BalanceTuner.Data;
using Game.Core.Combat;

namespace BalanceTuner
{
    /// <summary>
    /// 로드 결과 요약(적 행 id·인력, 카드 수, 이벤트 챕터 수 …). 같은 값이 Unity 로더로 읽은 값과 같은지 눈으로 비교하는 용도.
    /// </summary>
    internal static class DataSummary
    {
        public static string Format(ToolDataSet data)
        {
            var text = new StringBuilder();
            var combat = data.Combat;
            var rules = combat.Rules;
            text.AppendLine("데이터 파일: " + string.Join(", ", data.SourceFiles));
            text.AppendLine($"전투 규칙: 시작 체력 {rules.StartingHealth}, L {rules.MinimumLeverageTenths / 10m:F1}~{rules.MaximumLeverageTenths / 10m:F1} 단위 {rules.LeverageStepTenths / 10m:F1}, 보상 증가 {rules.LeverageRewardPercent} %, 오버킬 {rules.OverkillReward}, 보스 기본 카드 강화 {rules.BossFaceBonus}");
            var setup = combat.BattleSetup;
            string basics = string.Join(", ", combat.Cards.Where(card => card.IsBasic).Select(card => $"{card.Id}(주사위 {card.DiceCount}개, 비용 {card.Cost})"));
            string startingDeck = string.Join(" ", setup.StartingDeck.GroupBy(id => id, StringComparer.Ordinal).Select(group => $"{group.Key}×{group.Count()}"));
            text.AppendLine($"카드 카탈로그 {combat.Cards.Count}장, 기본 카드: {basics}; 시작 덱 {setup.StartingDeckCount}장({startingDeck}), 시작 손패 {setup.OpeningHandCount}장");
            text.AppendLine($"적 {combat.Enemies.All.Count}행(일반 전투 순서 {combat.Enemies.GeneralBattlesPerChapter}회/챕터, 적 덱 행 {combat.Enemies.All.Count(enemy => enemy.Deck != null)}개):");
            text.AppendLine(string.Join(", ", combat.Enemies.All.Select(enemy => $"{enemy.Id}={enemy.Manpower}")));

            var shop = data.Shop.Settings.Shop;
            var cards = shop.Cards;
            text.AppendLine($"상점: 방문 {shop.VisitCount}회(단계 크기 {shop.PhaseSize}, 단계 {shop.PhaseCount}), 주사위 개조 상품 {shop.Products.Count}종, 카드 슬롯 {cards?.SlotCount}, 카드 카탈로그 {cards?.Products.Count}장");
            text.AppendLine("카드 id: " + string.Join(" ", cards?.Products.Select(product => product.Card.Id) ?? Array.Empty<string>()));
            text.AppendLine($"시작 세트 {data.Shop.StartingSetCount}종, 소득 프로필 {data.Shop.IncomeProfileCount}종, 독립 예산 {data.Shop.Settings.IndependentBudgets.Count}회분, 기본 세트 면 {string.Join(",", data.Shop.StartingDice("basic")[0].Faces)}");

            var events = data.Events;
            text.AppendLine($"이벤트: 챕터 {events.Chapters.Count}개, 이벤트 {events.Events.Count}종(챕터당 {events.EventsPerChapter}개), 레버리지 {events.LeverageTenths / 10m:F1}, 선택지 {events.Events.Sum(entry => entry.Options.Count)}개");
            return text.ToString();
        }
    }
}
