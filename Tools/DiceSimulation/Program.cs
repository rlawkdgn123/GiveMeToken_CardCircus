using Game.App.Simulation;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;
using System.Numerics;
using System.Text.Json;

string FileAt(string name) => Path.Combine(AppContext.BaseDirectory, name);
JsonElement Read(string name) => JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(FileAt(name)));
int[] Ints(JsonElement j) => j.Deserialize<int[]>();
var j = Read("ShopSimulation.json");
var budget = Read("budget.json");
var tiers = j.GetProperty("tiers").EnumerateArray().ToArray();
var catalog = tiers.SelectMany((t, k) => Ints(t.GetProperty("productIds")).Select(id => new ShopProduct(id, (ShopTier)k))).ToArray();
var shop = new ShopSettings(budget.GetProperty("phaseSize").GetInt32(),
    j.GetProperty("fixedTargetSlots").GetInt32(), j.GetProperty("choiceTargetSlots").GetInt32(),
    j.GetProperty("rerollPriceStep").GetInt32(), j.GetProperty("dieChoiceSurcharge").GetInt32(),
    j.GetProperty("faceChoiceSurcharge").GetInt32(), catalog, tiers.Select(t=>t.GetProperty("price").GetInt32()).ToArray(),
    Ints(j.GetProperty("rarityWeights")), j.GetProperty("phases").EnumerateArray().Select(p => Ints(p.GetProperty("commonWeights"))));
var sets = j.GetProperty("startingSets").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString(),
    x => Enumerable.Repeat(new SixSidedDie(Ints(x.GetProperty("faces"))), 4).ToArray());
var settings = new SimulationSettings(shop, Ints(budget.GetProperty("budgets")), new int[shop.PhaseCount]);
var sim = new BalanceSimulation(settings);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var products = Read("products.json");
var limits = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1,Environment.ProcessorCount/2) };

SimulationRun Run(int seed, string set, InvestmentStrategy policy) =>
    sim.Run(SimulationMode.IndependentBudgets, policy, seed, sets[set], 0);

static string Faces(SixSidedDie die) => string.Join(" ",die.Faces);
static object Describe(SixSidedDie die)
{
    var d = new DieDistribution(die);
    return new { faces=Faces(die), total=die.Total.ToString(), d.Mean,d.Variance,d.StandardDeviation,
        min=d.Minimum.ToString(),max=d.Maximum.ToString(),d.RepeatedFaces,d.RepeatedValues,d.SingleOccurrenceFaces,
        d.EvenFaces,d.OddFaces,d.ZeroFaces,d.OneFaces,d.MultiplesOfThree };
}

object Replay(SimulationRun run) => new {
    run.Seed, strategy = run.Strategy.ToString(), start = run.StartingDice.Select(Faces),
    visits = run.Visits.Select(v => new {v.Number,budget=(int)v.Budget,spent=(int)v.Spent,
        dice = v.EndingDice.Select(Describe),
        actions=v.Actions.Select(a => a.PurchaseResult is {} p ?
            $"구매 #{p.Option.Offer.Product.Id:00} · 주사위 {p.Option.TargetIndex+1}" +
            (p.Option.FaceIndex is int i?$" / {i+1}면":"") +
            $" · {p.Cost}칩 · {Faces(p.Before)} → {Faces(p.After)}":
            (a.Cost==0?"진열":$"리롤 {a.Cost}칩")+" · "+string.Join("  ",a.Offers.Select(o=>$"#{o.ProductId:00}({(o.AssignedTargetIndex+1)?.ToString()??"선택"})")))
    })
};

object Measure(int seed, string set, InvestmentStrategy strategy, int count)
{
    if (count is <1 or >100000) throw new ArgumentException("반복은 1~100000회");
    var samples = new Sample[count];
    Parallel.For(0,count,limits,i=>{
        var run=Run(unchecked(seed+i),set,strategy);
        var dice=run.DescribeFinalDice();
        samples[i]=new Sample(run.Seed,run.Visits.Select(v=>v.EndingDice.Sum(d=>(double)d.Total/6)).ToArray(),
            dice.Select(d=>d.Mean).ToArray(),dice.Select(d=>(double)d.Maximum).ToArray());
    });
    var maxFaces=samples.SelectMany(s=>s.MaxFaces).OrderDescending().ToArray();
    var evs=samples.Select(s=>s.Visits.Last()).ToArray();
    double avg=evs.Average();
    int TopCount(double fraction)=> (int)Math.Ceiling(maxFaces.Length*fraction);
    var peak=samples.MaxBy(x=>x.MaxFaces.Max());
    var best=samples.MaxBy(x=>x.Means.Max());
    var visits=Enumerable.Range(0,15).Select(i=>samples.Average(x=>x.Visits[i])).ToArray();
    return new {
        set,strategy=strategy.ToString(),seed,count,avg,sd=Math.Sqrt(evs.Average(e=>(e-avg)*(e-avg))),
        visits, phases=new[]{visits[4]-14,visits[9]-visits[4],visits[14]-visits[9]},
        byDie=Enumerable.Range(0,4).Select(i=>samples.Average(x=>x.Means[i])),
        spread=samples.Average(s=>s.Means.Max()-s.Means.Min()),
        peak=peak.MaxFaces.Max(),peakSeed=peak.Seed, best=best.Means.Max(),bestSeed=best.Seed,
        maxGrowth=best.Means.Max()-3.5, meanMax=maxFaces.Average(),
        p90=maxFaces[(int)(maxFaces.Length*0.10)], p99=maxFaces[(int)(maxFaces.Length*0.01)],
        top10=maxFaces.Take(TopCount(.1)).Average(), top1=maxFaces.Take(TopCount(.01)).Average()
    };
}

// 이전 입력을 시드부터 다시 실행해 수동 진행도 새로고침과 실행 환경 사이에 재현한다.
object Manual(int seed, string set, int[] commands)
{
    if (commands.Length>200) throw new ArgumentException("입력이 너무 깁니다.");
    var random=new Random(new Random(seed).Next());
    int visit=1;
    var current=new ShopState(shop,visit,sets[set],random);
    BigInteger chips=settings.IndependentBudgets[0];
    List<string> history=new();
    string Display()=>string.Join("  ",current.Offers.Select(o=>$"#{o.Product.Id:00}({(o.AssignedTargetIndex+1)?.ToString()??"선택"})"));
    history.Add($"1 · {chips}칩 · "+Display());
    foreach(var index in commands)
    {
        if(index==-1 && visit<shop.VisitCount)
        {
            current=new ShopState(shop,++visit,current.Dice,random);
            chips=settings.IndependentBudgets[visit-1];
            history.Add($"{visit} · {chips}칩 · "+Display());
        }
        else if(index==-2 && current.TryReroll(chips,out var next))
        {
            history.Add($"리롤 {chips-next}칩 · "+Display());
            chips=next;
        }
        else if(index>=0 && current.GetPurchaseOptions().ElementAtOrDefault(index) is {} choice &&
                current.TryPurchase(choice,chips,out var p))
        {
            chips=p.RemainingBalance;
            history.Add($"#{choice.Offer.Product.Id:00} · {p.Cost}칩 · 주사위 {choice.TargetIndex+1} · {Faces(p.Before)} → {Faces(p.After)}");
        }
        else throw new ArgumentException("실행할 수 없는 명령입니다.");
    }
    return new {visit,chips=(int)chips,reroll=(int)current.NextRerollCost,history,dice=current.Dice.Select(Describe),
        options=current.GetPurchaseOptions().Select((o,id)=>new {id,slot=o.Offer.SlotIndex,product=o.Offer.Product.Id,
            target=o.TargetIndex+1,face=o.FaceIndex+1,cost=(int)o.Cost})};
}

bool smoke = args.Length>0 && args[0]=="smoke";
if (args.Length>0 && !smoke)
{
    if (args[0]=="check")
    {
        Console.WriteLine(JsonSerializer.Serialize(Check.Run(settings,sets["basic"]),json));
        foreach (var key in sets.Keys)
        foreach (var policy in Enum.GetValues<InvestmentStrategy>())
        {
            var first=Run(42,key,policy);
            if(first.Visits.Count!=15 || first.Visits.Any(v=>v.Spent>v.Budget) ||
               JsonSerializer.Serialize(Replay(first),json)!=JsonSerializer.Serialize(Replay(Run(42,key,policy)),json))
                throw new Exception("Replay mismatch");
        }
        Console.WriteLine("12 deterministic replays passed");
        return;
    }
    if (args[0]!="batch") throw new ArgumentException("check | smoke | batch [count] [seed]");
    foreach(var key in sets.Keys)
    foreach(var policy in Enum.GetValues<InvestmentStrategy>())
        Console.WriteLine(JsonSerializer.Serialize(Measure(args.Length>2?int.Parse(args[2]):42,key,policy,args.Length>1?int.Parse(args[1]):100),json));
    return;
}
var app=WebApplication.CreateBuilder().Build();
app.MapGet("/",()=>Results.File(FileAt("index.html"),"text/html; charset=utf-8"));
app.MapGet("/products",()=>products);
app.MapPost("/run",(Request request)=>{
    try
    {
        var q=request;
        if(!sets.ContainsKey(q.Set) || !Enum.IsDefined(q.Policy))return Results.BadRequest("시작 조건 확인");
        if(q.Mode=="test")
        {
            if(q.Product<1 || q.Product>64 || q.Faces?.Length!=6 || q.Faces.Any(x=>x<0))return Results.BadRequest("면 확인");
            var die=new SixSidedDie(q.Faces);
            int? f=DiceModification.RequiresFaceSelection(q.Product)?q.Face-1:null;
            if(!DiceModification.TryApply(q.Product,die,f,new Random(q.Seed),out var d))return Results.BadRequest("적용할 수 없는 상품입니다.");
            return Results.Ok(new{before=Faces(die),after=Faces(d),growth=(double)(d.Total-die.Total)/6});
        }
        object result=q.Mode switch {
            "manual"=>Manual(q.Seed,q.Set,q.Commands??[]),
            "batch"=>Measure(q.Seed,q.Set,q.Policy,q.Count),
            _=>Replay(Run(q.Seed,q.Set,q.Policy)) };
        return Results.Ok(result);
    }
    catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
});
if (!smoke) app.Run("http://127.0.0.1:5729");
else
{
    app.Urls.Add("http://127.0.0.1:0");
    await app.StartAsync();
    try
    {
        using var http=new HttpClient { BaseAddress=new Uri(app.Urls.Single()) };
        if (!(await http.GetStringAsync("/")).Contains("주사위 개조 실험실") ||
            (await http.GetFromJsonAsync<JsonElement>("/products")).GetArrayLength()!=64)
            throw new Exception("Missing HTML or catalog");
        foreach (var mode in new[]{"test","manual","batch","replay"})
        {
            var request=new Request(mode,"basic",InvestmentStrategy.Equal,42,12,[-2,-1],59,[0,0,0,0,0,15],1);
            using var response=await http.PostAsJsonAsync("/run",request);
            response.EnsureSuccessStatusCode();
            var record=await response.Content.ReadFromJsonAsync<JsonElement>();
            bool valid=mode switch {
                "test"=>record.GetProperty("after").GetString()=="0 1 2 3 4 5",
                "manual"=>record.GetProperty("chips").GetInt32()==7,
                "batch"=>record.GetProperty("visits").GetArrayLength()==15,
                _=>record.GetProperty("visits").GetArrayLength()==15
            };
            if(!valid)throw new Exception(mode);
        }
        Console.WriteLine("Web smoke passed");
    }
    finally { await app.StopAsync(); }
}

record Sample(int Seed,double[] Visits,double[] Means,double[] MaxFaces);
record Request(string Mode,string Set,InvestmentStrategy Policy,int Seed,int Count,int[] Commands,int Product,int[] Faces,int Face);
