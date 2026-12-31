using System;
using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Combat;
using Game.Data.Combat;
using Game.Data.Simulation;
using UnityEditor;

namespace Game.Editor
{
    // Opening plays only. No prior buffs, upgrades, or enemy defense. This does not value future turns.
    public static class DiceCardReport
    {
        [MenuItem("CardCircus/Dice 290/Measure opening plays")]
        public static void Run()
        {
            const int count = 256, seed = 20261224;
            var data = SimulationDataLoader.LoadDefault();
            var shop = data.Settings.Shop;
            var combat = DiceTrial.Load(CombatDataLoader.LoadDefault(), ref shop);
            var enemy = new EnemyDefinition("training", 1, EnemyTier.Medium, 10000, 8, 1, new[]{1,2,3,4,5,6});
            Directory.CreateDirectory("Logs");
            using var output = new StreamWriter("Logs/Dice290.csv", false, new UTF8Encoding(true));
            output.WriteLine("set,reviewNo,id,name,rarity,cost,samples,seed,damage,block,damageVariance,blockVariance,damagePerChip,blockPerChip");
            foreach (var set in new[]{"basic","gamble","stable"})
            {
                var dice = data.StartingDice(set);
                foreach (var c in combat.Cards.Where(card => card.DraftNumber > 0))
                {
                    var deck = new[]{ c }.Concat(combat.CreateStartingDeck()).ToArray();
                    double d = 0, g = 0, dd = 0, gg = 0;
                    for (int i = 0; i < count; i++)
                    {
                        var battle = BattleState.Start(combat, enemy, dice, new Random(seed + i), 10,
                            deck:deck, shuffleDeck:false);
                        var turn = battle.PlayCard(0);
                        double damage = (double)turn.CardDamage, block = (double)turn.CardBlockGained;
                        d += damage; dd += damage*damage;
                        g += block; gg += block*block;
                    }
                    d /= count; g /= count;
                    output.WriteLine(FormattableString.Invariant($"{set},{c.DraftNumber},{c.Id},{c.Name},{c.DraftRarity},{c.Cost},{count},{seed},{d:F6},{g:F6},{dd/count-d*d:F6},{gg/count-g*g:F6},{d/c.Cost:F6},{g/c.Cost:F6}"));
                }
            }
        }
    }
}
