# 전투 UI 문구 (한국어·영어, 임시)

키와 한국어 기본값은 코드의 값이다. 영어는 임시이며 담백하게 쓴다(N4). `{0}`, `{1}` 자리표시자는 그대로 둔다. 다른 표에 이미 있는 문구(카드 이름·효과, 적 이름, 이벤트, 상점 개조)는 여기 넣지 않는다. 결정 로그 T68(21개 키).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| battle.health | 체력 | Health | — |
| battle.health.preview | 체력 {0} → {1} | Health {0} → {1} | {0} 현재 체력, {1} 결제 뒤 체력 |
| battle.pass | 넘기기 | Pass | — |
| battle.enemy.count | 행동까지 {0}장 | Cards until it acts: {0} | {0} 남은 장수 |
| battle.enemy.countNext | 행동까지 {0}장 · 다음 {1} | Acts in {0} cards · then {1} | {0} 코어 남은 카운트, {1} 리필 패턴의 다음 값(리필이 고정이면 battle.enemy.count만 씀). 기획 제안 키(N40·T91) |
| battle.enemy.attack | 공격 주사위 {0}개 · 눈 {1} | Attack dice: {0} · Faces: {1} | {0} 개수, {1} 눈 목록 (N40 적 카드 방식에서는 쓰지 않을 예정, 코드에서 빠지면 삭제) |
| battle.enemy.attackResult | 타격 합 {0} → 피해 {1} | Hit total {0} → damage {1} | {0} 레버리지 전 적 턴 타격 합(T91), {1} 최종 피해. T91 구현 전에는 적 공격 주사위 눈 합을 넣고 문구는 그대로 쓴다(지금 적 주사위는 전부 공격이라 눈 합 = 타격 합, 2026-12-16) |
| battle.enemy.attackResultLeverage | 타격 합 {0} × {1} (올림) → 피해 {2} | Hit total {0} × {1} (rounded up) → damage {2} | {0} 레버리지 전 적 턴 타격 합(T91), {1} 레버리지 소수(T61), {2} 최종 피해 |
| battle.enemy.next | 다음 행동: {0}장 · {1} | Next turn: {0} cards · {1} | {0} 다음 적 턴 장수, {1} 카드 이름 목록(이름 사이 「, 」, 영어도 「, 」). 적 카드 예고(T91, ART_BIBLE 6.4.2) |
| battle.enemy.dieFaces | {0}번 {1} | Die {0}: {1} | {0} 적 주사위 번호(1~4), {1} 그 주사위의 면 목록(행 상수 그대로, 예 [0,1,2,2,2,2]). 적 주사위는 주사위별 면 목록으로 표시(T98), 팩 2는 1·3번과 2·4번이 다름(ENEMY_DECK_1 1절) |
| battle.card.damage | 피해: {0}번 주사위 눈 | Damage: die {0} face | {0} 주사위 번호 |
| battle.card.damageFactor | 피해: {0}번 주사위 눈의 합 ×{1} (내림) | Damage: sum of die {0} faces ×{1} (rounded down) | {0} 주사위 번호 목록, {1} 소수 배율(T61) |
| battle.card.unsupported | 아직 효과가 구현되지 않은 카드입니다 | This card's effect is not implemented yet | — |
| battle.boss.phase | 보스가 본모습을 드러냅니다 | The boss reveals its true form | — |
| battle.boss.phaseMark | 2단계 | Phase 2 | — (보스 스탠디의 2단계 표식, 아트 P9) |
| battle.reroll.stack | 재굴림 | Reroll | — (재굴림 보상 계수기 이름 글자) |
| battle.overkill | 오버킬 | Overkill | — |
| battle.warning.fatal | 체력이 0 이하가 되어 사망합니다 | Your health drops to 0 or below and you die | — |
| battle.warning.confirmAgain | 사망합니다. 같은 카드를 한 번 더 누르면 계속합니다 | This will be fatal. Press the same card again to continue | — |
| battle.result.won | 승리 | Victory | — |
| battle.result.dead | 사망 | Dead | — |
| battle.enemy.unnamed | (이름 미정) | (Unnamed) | — |

메모: 화면에 보이는 수치는 코어가 내보낸 값 그대로 쓴다(숫자 = 실제 계산). `battle.card.damage`와 `battle.card.damageFactor`의 구체 문구는 카드 효과 문구(CARD_SET_1 9절)와 따로 쓰는 화면용 한 줄이다.

## 2. 상점 카드 제거·덱 보기 문구 (제안 키, T76·T77)

아래 키는 기획 제안이다(아트가 deck.view.*, shop.remove.* 기획안을 그대로 쓴다. 닫기만 코드 이름 cardlist.close). 코드의 키 이름이 다르면 프로그래밍 쪽 키를 따르고 이 표를 맞춘다. 가격 숫자는 문구에 넣지 않고 데이터 값(가격 표시)으로 따로 보인다(숫자 = 실제 계산).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| shop.remove.name | 카드 제거 | Remove a Card | — |
| shop.remove.effect | 덱에서 카드 한 장을 없앱니다. | Remove one card from your deck. | — |
| shop.remove.blocked | 덱이 {0}장이라 더 제거할 수 없습니다 | Your deck has only {0} cards and can't get smaller | {0} 최소 덱 장수(4) |
| shop.remove.blocked.generic | 덱이 최소 장수라 더 제거할 수 없습니다 | Your deck is at its minimum size and can't get smaller | — (최소 덱 장수 값이 없을 때만, MinimumDeckSize null) |
| shop.remove.used | 이번 상점에서는 이미 제거했습니다 | Already used in this shop | — |
| shop.remove.confirm | 제거할 카드: {0} | Remove: {0} | {0} 카드 이름 |
| shop.removed | 카드를 제거했습니다. | Card removed. | — (제거 완료 토스트) |
| deck.view.deck | 덱 {0}장 | Deck ({0}) | {0} 총 장수 |
| deck.view.draw | 뽑을 카드 {0}장 | Draw pile ({0}) | {0} 장수 |
| deck.view.discard | 버린 카드 {0}장 | Discard pile ({0}) | {0} 장수 |
| deck.view.drawHint | 뽑을 순서는 보이지 않습니다 | Draw order is hidden | — |
| deck.view.count | ×{0} | ×{0} | {0} 같은 카드 장수 |
| battle.pile.draw | 드로우 더미 | Draw Pile | — (전투 더미 이름 명판) |
| battle.pile.discard | 버린 더미 | Discard Pile | — (전투 더미 이름 명판) |
| shop.deck.view | 덱 보기 | View Deck | — (상점 버튼) |
| cardlist.close | 닫기 | Close | — (카드 목록 닫기) |

## 3. 상점 개조 미리보기 띠 문구 (T78, 키 이름은 코드 ShopTexts.cs 그대로)

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| shop.currentFaces | 현재 면 | Current faces | — |
| shop.preview.afterFaces | 개조 후 | After | — |
| shop.expectedChange | 합계 변화(기대) | Expected total change | — (숫자는 화면이 BigNumberFormat.Signed로 뒤에 붙임, 코어 ExpectedTotalChange) |
| shop.chooseFace | 개조할 면을 고르세요 | Choose a face to modify | — (면 선택 상품 안내) |

네 키 모두 코드 ShopTexts.cs의 이름 그대로다.

## 4. 상점·사망 경고 공통 문구 (코드 기본값 그대로, 영어만 기획)

한국어는 코드(ShopTexts.cs 등 UiText.Get 두 번째 인자) 기본값 그대로다. 영어는 임시이며 담백하게 쓴다(N4).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| shop.row.dice | 주사위 | Dice | — (상점 줄 이름) |
| shop.row.card | 카드 | Cards | — (상점 줄 이름) |
| shop.health | 체력 | Health | — |
| shop.choose | 선택 | Choose | — (대상 미정 칸) |
| shop.chooseDie | 개조할 주사위를 고르세요 | Choose a die to modify | — |
| shop.dieLabel | {0}번 주사위 | Die {0} | {0} 주사위 번호(1부터) |
| shop.cancelHint | 우클릭·Esc: 취소 | Right-click / Esc: Cancel | — |
| shop.previewHint | 상품에 마우스를 올려 보세요 | Hover over an item to preview it | — |
| shop.strong | 강함 | Strong | — (강한 등급 카드 표시) |
| shop.sold | 품절 | Sold out | — |
| shop.unavailable | 구매 불가 | Unavailable | — |
| shop.cannotBuy | 구매할 수 없습니다 | Can't buy this | — |
| shop.purchased | 구매 완료 | Purchased | — |
| shop.reroll | 리롤 | Reroll | — (버튼) |
| shop.rerolled | 리롤 | Rerolled | — (리롤 뒤 알림) |
| shop.exit | 나가기 | Leave | — |
| shop.mod.unknown.name | (이름 미정) | (Unnamed) | — |
| shop.mod.unknown.effect | (효과 미정) | (Effect TBD) | — |
| warning.fatal.line | 체력이 0 이하가 되어 사망합니다 | Your health drops to 0 or below and you die | — (battle.warning.fatal과 같은 영어) |
| warning.fatal.confirm | 사망합니다. 계속할까요? | This will be fatal. Continue? | — |
| warning.fatal.continue | 계속 | Continue | — |
| warning.fatal.cancel | 취소 | Cancel | — |

## 5. 이벤트 목표 간판 문구 (ART_BIBLE 6.8, T82)

키 이름과 한국어는 코드 기본값 기준이다. 목표 뜻은 BOSS_EVENT_1 5-1·5-2절과 대조했다.

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| battle.event.goals | 이벤트 목표 | Event Goals | — (간판 제목) |
| battle.event.goal.cards | 카드 {0}장 이내 | Win within {0} cards | {0} 목표 장수(장수 · 느슨/빡빡) |
| battle.event.goal.damage | 받은 피해 {0} 이하 | Take {0} damage or less | {0} 피해 상한(피해 · 느슨/빡빡) |
| battle.event.goal.noDamage | 받은 피해 0 | Take no damage | — (피해 상한 0인 목표. 코드 기본값 「피해 0」에서 고침 권장, 표 등록값은 받은 피해 0) |
| battle.event.goal.overkill | 오버킬 | Overkill | — |
| battle.event.goal.progress | {0}/{1} | {0}/{1} | {0} 현재 값, {1} 목표 값 |
| battle.event.restoreNote | 이벤트 전투: 승리하면 체력 복원 | Event battle: win to restore your health | — |
| battle.event.restored | 체력 {0} → {1} (복원) | Health {0} → {1} (restored) | {0} 전투 중 체력, {1} 복원 체력(코어 EventBattleRestoreHealth). 이벤트 전투 승리 때(T83) |

- **규칙 대조:** `restoreNote`는 규칙과 맞다. 이벤트 전투는 이기면 목표 달성 여부와 상관없이 체력이 전투 전 값으로 돌아오고(달성하면 보상도), 지면 사망이다(BOSS_EVENT_1 5-1절, N23).
- **noDamage 문구:** 「피해 0」은 「준 피해 0」으로도 읽혀서, 목표 정의(받은 피해 합계 0 이하)에 맞게 「받은 피해 0」을 권장한다. 영어는 그 뜻으로 썼다.

## 6. 챕터 선택·노드 선택 문구 (N39, T85~T90)

키 이름은 아트 코드와 같다(확인 2026-12-15, 6-1절 desc 키 포함).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| node.kind.general | 일반 전투 | Battle | — |
| node.kind.event | 이벤트 | Event | — |
| node.kind.elite | 엘리트 | Elite | — |
| node.kind.boss | 보스 | Boss | — |
| chapter.pack | 챕터 {0} | Chapter {0} | {0} 챕터 번호(팩 고유 번호, 진입 순서 아님) |
| chapter.cleared | 완료 | Cleared | — |
| chapter.confirm | 이 챕터로 | Enter This Chapter | — |
| chapter.back | 다른 팩 | Other Packs | — |
| chapter.bossDesc | 보스 설명 | Boss | — (패널 제목) |
| chapter.order | {0}번째 챕터 | Stage {0} of 3 | {0} 진입 순서 1~3(T89 패널, 기획 제안 키) |
| chapter.boss.manpower | 인력 {0} | Strength {0} | {0} 이번 진입 순서의 보스 인력(9행 값, T86·T89). 영어 Strength는 보스 설명의 half strength와 맞춤 |
| node.enter | 들어가기 | Enter | — |
| node.remaining | 남은 구성 | Remaining | — |
| node.flipHint | 뒷면 카드를 {0}장 뒤집으세요 | Flip {0} face-down card(s) | {0} 앞면을 채우려고 더 뒤집어야 할 장수(T87 보충 필수, 1~3) |

### 6-1. 보스 이름과 한 줄 설명 (보스 설명 패널)

보스 이름은 기존 `enemy.chapter-n-boss.name`(챕터 n 보스 / Chapter n Boss, BOSS_EVENT_1 9절)을 재사용한다. 순서 자유에서 「챕터 n 보스」가 어색해 사용자에게 이름을 묻는 중이며, 답이 오기 전까지 임시로 유지한다. 여기서 n은 **팩의 챕터 번호(보스 정체성)**다. 한 줄 설명은 보스 정체성마다 하나라 진입 순서와 무관하게 쓰고, 수치(인력·카운트·공격 주사위)는 설명에 넣지 않는다(패널이 진입 순서 표 값을 따로 보인다, T89). 설명 키는 이름 키와 같은 형식의 기획 제안이다.

| 키 | 한국어 | English |
|---|---|---|
| enemy.chapter-1-boss.desc | 단계 전환이 없다. 끝까지 같은 방식으로 공격한다. | No phase change. Attacks the same way to the end. |
| enemy.chapter-2-boss.desc | 인력이 절반 이하가 되면 공격 주사위가 1개 늘어난다. | At half strength or less, rolls one more attack die. |
| enemy.chapter-3-boss.desc | 인력이 절반 이하가 되면 카드 1장마다 행동한다. | At half strength or less, acts after every card. |

「절반 이하」는 규칙의 「인력이 시작값의 50 % 이하」와 같은 뜻이다(BOSS_EVENT_1 2절). 일반 적 이름 `enemy.chapter-n-easy|medium|hard|elite.name`의 n은 이제 진입 순서(T85)라 「챕터 n」 표기가 어색하다. 컨셉 이름이 정해질 때 같이 고친다.

## 7. 이벤트 선택지 화면 문구 (아트 요청, T108·T109)

키 이름과 한국어는 코드 기준이고, 영어는 기획이 정했다. 수치는 코어 값 그대로 넣는다(화면 숫자 = 실제 계산).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| event.kind.battle | 전투 | Battle | — (선택지 종류 표시) |
| event.kind.trade | 교환 | Trade | — (선택지 종류 표시) |
| event.trade.costLine | 체력 −{0} | Health −{0} | {0} 교환 비용(체력 결제, T56) |
| event.health.change | 체력 {0} → {1} | Health {0} → {1} | {0} 결제 전 체력, {1} 결제 후 체력 |
| event.reward.pickCard | 보상 카드를 한 장 고르세요 | Choose one reward card | — |
| event.reward.pickMod | 주사위 개조를 하나 고르세요 | Choose one die modification | — |
| event.mod.die | {0}번 주사위 | Die {0} | {0} 주사위 번호(1~4) |
| event.mod.after | {0}번 주사위: {1} | Die {0}: {1} | {0} 주사위 번호, {1} 개조 뒤 면 목록 |

- **문구 맞춤:** 「체력」은 battle.event.restored의 「체력 {0} → {1}」과 같은 표기다.
- **교환 사망 경고:** 결제 후 체력이 0 이하가 되는 치명 결제(T56)는 간판 아래에 warning.fatal.line과 계속·취소 버튼(warning.fatal.continue, warning.fatal.cancel)을 띄우고 계속을 눌러야 진행한다(T109). 공통 키(4절)만 쓰고 이 절에 새 키는 없다.

## 8. 임시 타이틀 화면 문구 (아트 요청, T107·T110)

키 이름은 코드 기준이다. 게임 이름은 N27 임시 제목 그대로 쓴다(한국어·영어 같은 표기).

| 키 | 한국어 | English | 비고 |
|---|---|---|---|
| title.name | Cardice Circus | Cardice Circus | 임시 제목(N27, T107) |
| title.note | 임시 타이틀 · 시험용 메뉴 | Temporary title · Test menu | 임시 안내 줄 |
| title.menu.newGame | 새 게임 | New Game | 전체 루프 |
| title.menu.battle | 전투만 | Battle Only | 시험용 |
| title.menu.shop | 상점만 | Shop Only | 시험용 |
| title.menu.eventBattle | 이벤트 전투 | Event Battle | 시험용 |
| title.menu.quit | 게임 종료 | Quit Game | Soot 바탕 탭(T110) |

## 9. 레버리지 선택 문구 (아트 요청, ART_BIBLE 6.12, T113)

키 이름과 한국어는 코드 기준이고, 영어는 기획이 정했다. 숫자는 코어 계산값 그대로다(화면 숫자 = 실제 계산).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| battle.leverage.title | 레버리지 | Leverage | — (간판 제목) |
| battle.leverage.confirm | 이 배율로 시작 | Start at this rate | — (확정 버튼) |
| battle.leverage.damage | 적 공격 피해 × {0} (올림) | Enemy attack damage × {0} (rounded up) | {0} 고른 레버리지 L(1.0~5.0, 0.1 단위, 소수 한 자리) |
| battle.leverage.reward | 승리 보상 {0} · 오버킬이면 {1} | Victory reward {0} · {1} with overkill | {0} = ceil(적 시작 인력 × L), {1} = ceil((적 시작 인력 + 오버킬 보상 5) × L) (GAME_CONTEXT 5-1, N18) |

- **규칙 대조:** 레버리지는 적 공격 피해와 승리 보상에만 곱하고 내가 주는 피해에는 곱하지 않는다(GAME_CONTEXT 5-1). 문구도 그 두 가지만 보인다.
- **이벤트 전투:** 레버리지 1.0 고정(T42)이라 이 간판을 띄우지 않는다.
- **첫 선택값:** 1.0(T111).
