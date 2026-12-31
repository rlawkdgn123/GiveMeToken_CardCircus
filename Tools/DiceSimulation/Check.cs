using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;

static class Check
{
    public static object Run(SimulationSettings settings, SixSidedDie[] start)
    {
        var random = new Random(42);
        for (int id=1;id<=64;id++)
        {
            int verified=0;
            for (int attempts=0;attempts<50000 && verified<1000;attempts++)
            {
                int[] f=Enumerable.Range(0,6).Select(_=>random.Next(12)).Order().ToArray();
                var die=new SixSidedDie(f);
                int? face=DiceModification.RequiresFaceSelection(id)?random.Next(6):null;
                if (!DiceModification.TryApply(id,die,face,random,out var result)) continue;
                int change=(int)(result.Total-die.Total);
                int sum=f.Sum();
                int Expected() => id switch
                {
                    1 or 28 or 29 or 37 or 50 => 1,
                    <=6 or 30 or 36 or 51 => 2,
                    <=12 or (>=31 and <=35) or 39 or 41 or 52 or 60 or 63 => 3,
                    <=17 or 38 or 40 or 53 => 4,
                    <=20 or 54 => change is >=1 and <=5 ? change : -1,
                    21 => f.Count(x=>x%2==1), 22=>f.Count(x=>x%2==0),
                    23 => f.Count(x=>x==f.Min()),24=>f.Count(x=>x==f.Max()),25=>f.Count(x=>x%3==0),
                    26 => f.Count(x=>f.Count(y=>x==y)>1),27=>f.Count(x=>f.Count(y=>x==y)==1),
                    42 => f[..5].Count(x=>x%2==1), 43=>f[..5].Count(x=>x>0&&x%2==0),
                    44 => f[..5].Count(x=>x>1),45=>f[1..].Count(x=>x>1),
                    46 => f.Sum(x=>x==0?0:x%2==1?1:-1),47=>f.Sum(x=>x%2==0?1:-1),
                    48 => 6-f[..3].Count(x=>x>0),49=>6-f[3..].Count(x=>x>0),
                    55 or 56 or 64 => 6,57=>12,58=>3*f.Count(x=>x==6),
                    59 => ((sum-15+5)/6)*6+15-sum,
                    61 => (sum+5)/6*6-sum,
                    62 => ((f[..3].Sum()+2)/3+(f[3..].Sum()+2)/3)*3-sum,
                    _=> throw new InvalidOperationException()
                };
                if(change!=Expected() || result.Faces.Min()<0 || !result.Faces.SequenceEqual(result.Faces.Order()) ||
                    (id==57 && f.Distinct().Count()!=6) ||
                    (id==59 && (sum<15 || result[5]-result[0]!=5 || result.Faces.Distinct().Count()!=6)))
                    throw new Exception($"Invalid total for {id}, [{string.Join(',',f)}] → [{string.Join(',',result.Faces)}]");
                verified++;
            }
            if(verified<1000)throw new Exception($"Missing product coverage for {id}");
        }
        int[][] byTier=Enumerable.Range(0,3).Select(_=>new int[5]).ToArray();
        for(int i=0;i<1000;i++)
        {
            var shop=new ShopState(settings.Shop,i%15+1,start,random);
            if(shop.Offers.Count!=6 || shop.Offers.Count(o=>o.AssignedTargetIndex==null)!=1 || shop.CardOffers.Count!=0)
                throw new Exception("Unexpected stock");
            foreach(var o in shop.Offers)
                byTier[shop.PhaseIndex][(int)o.Product.Tier]++;
        }
        return new {applied=64000,shops=1000,byTier};
    }
}
