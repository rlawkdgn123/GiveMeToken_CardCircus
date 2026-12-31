$ErrorActionPreference='Stop'
$root=Resolve-Path "$PSScriptRoot/../.."
$rows=(Get-Content "$root/Document/GameContext/DiceDrafts.generated.json" -Raw -Encoding utf8|ConvertFrom-Json).cards
$ids=1..290
$names=[IO.File]::ReadAllLines("$PSScriptRoot/Names.txt")
if ($names.Count -ne 290 -or ($names|Sort-Object -Unique).Count -ne 290 -or $names -contains '') { throw "Need 290 unique display names" }
$cards=foreach($id in $ids){
    $r=$rows[$id-1]
    if($r.reviewNo -ne $id){throw "Missing $id"}
    $effects=@($r.cardEffect,$r.slotEffect) | Where-Object {$_ -and $_ -notin '-','—'}
    if ($r.echo){$effects=@("잔향 · "+$r.echo)+@($effects)}
    [ordered]@{number=$id;name=$names[$id-1];id=$r.proposedId;slots=$r.configuration;cost=$r.cost;rarity=$r.rarity;description=($effects -join "`n")}
}
$target="$root/Assets/3.Resources/Balance/Combat/Resources/CardCircus/DiceTrial.json"
$json=[ordered]@{normalPrice=6;rarePrice=10;rarityWeights=@(1,1,1);diceWeights=@(1,1,1,1);cards=@($cards)}|ConvertTo-Json -Depth 5
[IO.File]::WriteAllText($target,$json+"`n",[Text.UTF8Encoding]::new($false))
