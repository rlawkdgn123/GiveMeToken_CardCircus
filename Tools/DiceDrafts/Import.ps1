[CmdletBinding()]
param([switch]$Check)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$context = Join-Path $PSScriptRoot '../../Document/GameContext'
$source = Join-Path $context 'Dice20261224'
$output = Join-Path $context 'DiceDrafts.generated.json'
$registry = Get-Content -LiteralPath "$source/data/card-id-registry.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$lines = Get-Content -LiteralPath "$source/docs/card-build-drafts.md" -Encoding UTF8
$keywords = @(Get-Content -LiteralPath "$source/docs/combat-keywords.md" -Encoding UTF8 |
    ForEach-Object { if ($_ -match '^## (.+?)(?: N)?$' -and $Matches[1] -ne '공통 처리 규칙') { $Matches[1] } })

function Get-Columns([string]$Line) {
    $Line.Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() }
}

# 원본 등록표를 읽기만 한다. 후보 번호는 이 사본에서만 증가시킨다.
$used = @{}
$serial = @{}
foreach ($id in $registry.deletedIds) { $used.Add($id, $true) }
foreach ($group in $registry.groups) {
    $config = $group.configuration
    $code = [Convert]::ToInt32($config.Replace('공','0').Replace('수','1'), 2).ToString('00')
    if ($config.Length -ne $group.diceCount -or $code -ne $group.configurationCode) {
        throw "Bad registry configuration: $config"
    }
    $serial.Add($config, [int]$group.highestSerial)
    foreach ($id in $group.activeIds) { $used.Add($id, $true) }
    if ($group.reservedBasicId) { $used.Add($group.reservedBasicId, $true) }
}
if ($serial.Count -ne 30 -or $registry.deletedIds.Count -ne 103 -or $keywords.Count -ne 24) {
    throw 'Unexpected registry or keyword edition.'
}

$cards = [Collections.Generic.List[object]]::new()
$builds = [ordered]@{}
$build = ''
$subgroup = ''
$columns = @()
foreach ($line in $lines) {
    if ($line -match '^## (\d+)\. (.+) (\d+)장$') {
        $build = $Matches[2]
        $builds.Add($build, [int]$Matches[3])
        $subgroup = ''
    }
    if ($line -match '^### (.+)$') { $subgroup = $Matches[1] }
    if ($line -match '^\| .*\| 검토 순번 \|$') {
        $columns = @(Get-Columns $line)
        continue
    }
    if ($line -notmatch '^\|') { $columns = @(); continue }
    if (!$columns.Count -or $line -match '^\|[:-]') { continue }
    $values = @(Get-Columns $line)
    if (!$build -or $values.Count -ne $columns.Count) { throw "Invalid row: $line" }
    $fields = [ordered]@{}
    for ($i = 0; $i -lt $columns.Count; $i++) { $fields.Add($columns[$i], $values[$i]) }
    $review = [int]$fields['검토 순번']
    $config = $fields['구성']
    $cost = [int]$fields['사용 비용(칩)']
    $rarity = $fields['희귀도']
    if ($review -ne $cards.Count + 1 -or !$serial.ContainsKey($config) -or
        $rarity -notin '일반','희귀','초희귀' -or $cost -lt 1 -or $cost -gt 6) {
        throw "Invalid card: $line"
    }
    $serial[$config]++
    $code = [Convert]::ToInt32($config.Replace('공','0').Replace('수','1'), 2)
    $candidate = '{0}{1:00}{2:00}' -f $config.Length,$code,$serial[$config]
    if ($serial[$config] -gt 99 -or $used.ContainsKey($candidate)) { throw "Unavailable ID: $candidate" }
    $used.Add($candidate, $true)

    $slotEffect = [string]$fields['슬롯 효과']
    if (!$slotEffect) { $slotEffect = [string]$fields['사용 시 슬롯 효과'] }
    if (!$slotEffect) { throw "Missing slot effect: $review" }
    $cardEffect = [string]$fields['카드 효과']
    $echo = [string]$fields['잔향']
    $search = "$cardEffect $slotEffect $echo " + $fields['키워드']
    if ($echo) { $search += ' 잔향' }
    $cards.Add([ordered]@{
        reviewNo = $review; proposedId = $candidate; build = $build; subgroup = $subgroup
        rarity = $rarity; configuration = $config; diceCount = $config.Length; cost = $cost
        cardEffect = $cardEffect; slotEffect = $slotEffect; echo = $echo
        keywords = @($keywords | Where-Object { $search.Contains($_) })
        sourceFields = $fields
    })
}

if ($cards.Count -ne 290 -or $builds.Count -ne 22) { throw 'Expected 290 drafts in 22 builds.' }
if (@($cards | Where-Object { $_.echo }).Count -ne 19) { throw 'Expected 19 echo rows.' }
foreach ($pair in @(@('일반',121), @('희귀',126), @('초희귀',43))) {
    if (@($cards | Where-Object { $_.rarity -eq $pair[0] }).Count -ne $pair[1]) {
        throw "Unexpected rarity count: $($pair[0])"
    }
}
foreach ($key in $builds.Keys) {
    if (@($cards | Where-Object { $_.build -eq $key }).Count -ne $builds[$key]) { throw "Wrong count: $key" }
}
foreach ($pair in @(@('cost','61,70,63,73,20,3'), @('diceCount','69,81,59,81'))) {
    $name = $pair[0]
    $counts = ($cards | Group-Object { $_[$name] } | Sort-Object Name | ForEach-Object { $_.Count }) -join ','
    if ($counts -ne $pair[1]) { throw "Unexpected $name histogram: $counts" }
}
$rows = @($cards | ForEach-Object { ConvertTo-Json -InputObject $_ -Depth 6 -Compress })
$json = '{"schemaVersion":1,"status":"draft","cards":[' + "`n" + ($rows -join ",`n") + "`n]}`n"
if ($Check) {
    if ([IO.File]::ReadAllText($output).Replace("`r`n","`n") -cne $json) { throw 'Draft catalog differs. Run Import.ps1.' }
} else {
    [IO.File]::WriteAllText($output, $json, [Text.UTF8Encoding]::new($false))
}
Write-Output '290 drafts, 22 builds, 103 retired IDs excluded. Registry unchanged.'
