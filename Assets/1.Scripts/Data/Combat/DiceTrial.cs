using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Shop;
using UnityEngine;

namespace Game.Data.Combat
{
    // 검토 순번은 효과 매핑에만 쓴다. 정식 발급 전인 기본 카드에는 별도 시험 키를 사용한다.
    public static class DiceTrial
    {
        [Serializable] private sealed class Pool
        {
            public int normalPrice, rarePrice;
            public int[] rarityWeights, diceWeights;
            public Row[] cards;
        }
        [Serializable] private sealed class Row
        {
            public int number, cost;
            public string name, id, slots, rarity, description;
        }

        public static CombatData Load(CombatData legacy, ref ShopSettings shop)
        {
            var pool = JsonUtility.FromJson<Pool>(Resources.Load<TextAsset>("CardCircus/DiceTrial").text);
            var attack = Basic("trial-attack", "기본 공격", CardDieKind.Attack);
            var guard = Basic("trial-guard", "기본 수비", CardDieKind.Guard);
            var offers = pool.cards.Select(row => Create(row, pool)).ToArray();
            int Weight(CardDefinition c)
            {
                int tier = c.DraftRarity == "일반" ? 0 : c.DraftRarity == "희귀" ? 1 : 2;
                return checked(pool.rarityWeights[tier] * pool.diceWeights[c.DiceCount - 1]);
            }
            shop = shop.WithCards(new ShopCardSettings(4, pool.normalPrice, pool.rarePrice,
                offers.Select(c => new ShopCardProduct(c)), Weight),
                Game.Core.Progression.ChapterNodes.GeneralBattleCount + 1);
            var deck = Enumerable.Repeat(attack.Id, 3).Concat(Enumerable.Repeat(guard.Id, 3));
            // 기존 적 덱 45행은 이전 효과를 참조한다. 플레이어 상점과 이벤트 추첨은 새 풀로 한정한다.
            return new CombatData(legacy.Rules, legacy.Enemies, offers.Concat(new[]{attack,guard}),
                new BattleSetup(deck, 4), legacy.BossRewards, legacy.Cards);
        }

        private static CardDefinition Basic(string id, string name, CardDieKind kind) =>
            new CardDefinition(id, CardTier.Basic, 1, null, false, new[]{new CardDie(1,kind)}, draftName:name);

        private static CardDefinition Create(Row row, Pool pool)
        {
            int n = row.number;
            if (n < 1 || n > 290) throw new InvalidOperationException($"Unsupported draft {n}");
            int settle = n switch
            {
                2 => 3,
                1 or 4 or 11 or 12 or 21 or 23 or 28 or 258 or 259 or 273 => 2,
                24 or 30 or 281 => 1,
                _ => 0
            };
            var cycle = new CardCycle(settle,
                exhaust: n is 183 or 184 or 188 or 189 or 190 or 216 or 217 or (>= 228 and <= 232),
                returnToDraw: n is (>= 218 and <= 221) or (>= 281 and <= 284),
                draftEcho: n >= 191 && n <= 209);
            var dice = row.slots.Select((kind,i)=>new CardDie(i+1,kind=='공'?CardDieKind.Attack:CardDieKind.Guard));
            bool normal = row.rarity=="일반";
            return new CardDefinition(row.id, normal?CardTier.Normal:CardTier.Strong, row.cost,
                normal?pool.normalPrice:pool.rarePrice,true,dice,cycle,row.name ?? $"카드 {n}",row.description,row.rarity,n);
        }
    }
}
