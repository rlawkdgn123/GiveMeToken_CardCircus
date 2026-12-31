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
| battle.enemy.dieFaces | {0}번 {1} | Die {0}: {1} | {0} 적 주사위 번호(1~4, 면이 같은 주사위는 「1·3」처럼 묶음), {1} 그 주사위의 면 목록(행 상수 그대로, 예 [0,1,2,2,2,2]). 적 주사위는 주사위별 면 목록으로 표시(T98), 팩 2는 1·3번과 2·4번이 다름(ENEMY_DECK_1 1절) |
| battle.card.damage | 피해: {0}번 주사위 눈 | Damage: die {0} face | {0} 주사위 번호 |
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

메모: 화면에 보이는 수치는 코어가 내보낸 값 그대로 쓴다(숫자 = 실제 계산). `battle.card.damage`의 구체 문구는 카드 효과 문구(CARD_SET_1 9절)와 따로 쓰는 화면용 한 줄이다. `battle.card.damageFactor`는 T105로 폐기해 1절 표에서 뺐다(2026-12-19).

## 2. 상점 카드 제거·덱 보기 문구 (제안 키, T76·T77)

아래 키는 기획 제안이다(아트가 deck.view.*, shop.remove.* 기획안을 그대로 쓴다. 닫기만 코드 이름 cardlist.close). 코드의 키 이름이 다르면 프로그래밍 쪽 키를 따르고 이 표를 맞춘다. 가격 숫자는 문구에 넣지 않고 데이터 값(가격 표시)으로 따로 보인다(숫자 = 실제 계산).

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| shop.remove.name | 카드 제거 | Remove a Card | — |
| shop.remove.effect | 덱에서 카드 한 장을 없앱니다. | Remove one card from your deck. | — |
| shop.remove.blocked | 덱이 {0}장이라 더 제거할 수 없습니다 | Your deck has only {0} cards and can't get smaller | {0} 최소 덱 장수(5, T120. 기본 카드 6장은 제거 불가라 실제로는 나오지 않음) |
| shop.remove.blocked.generic | 덱이 최소 장수라 더 제거할 수 없습니다 | Your deck is at its minimum size and can't get smaller | — (최소 덱 장수 값이 없을 때만, MinimumDeckSize null) |
| shop.remove.blocked.noRemovable | 제거할 수 있는 카드가 없습니다(기본 카드는 제거할 수 없음) | No cards can be removed (basic cards can't be removed) | — (덱에 제거 불가 기본 카드 10000·10100만 있을 때, 코드 CardRemovalBlock.NoRemovableCard, T104, 요청 A-010) |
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
| battle.leverage.damage | 적 공격 피해 × {0} (올림) | Enemy attack damage × {0} (rounded up) | {0} 고른 레버리지 L(1.0~3.0, 0.1 단위, 소수 한 자리) |
| battle.leverage.reward | 승리 보상 × {2} → {0} · 오버킬이면 {1} | Victory reward × {2} → {0} · {1} with overkill | {2} 보상 배율 R = 1 + (L − 1) × 0.5(1.0~2.0, T148), {0} = ceil(적 시작 인력 × R), {1} = ceil((적 시작 인력 + 오버킬 보상 5) × R) (GAME_CONTEXT 5-1, N18) |

- **규칙 대조:** 레버리지는 적 공격 피해에 그대로, 승리 보상에는 보상 배율 R로 곱하고(N52) 내가 주는 피해에는 곱하지 않는다(GAME_CONTEXT 5-1). 문구도 그 두 가지만 보인다.
- **이벤트 전투:** 레버리지 1.0 고정(T42)이라 이 간판을 띄우지 않는다.
- **첫 선택값:** 1.0(T111).

## 10. 카드 이름·효과 문구 (T105·T106, 요청 T-001)

키 이름은 코드 기준(Presentation/Battle/CardTextSource.cs)이고 id는 5자리 카드 번호다. 문안은 [CARD_SET_1](CARD_SET_1.md) 9절(T106)과 같다. 한쪽을 고치면 다른 쪽도 같이 고친다. 효과 문구에는 효과만 적고, 공·수 결과(눈만큼 피해·방어도)는 카드의 주사위별 공·수 표시가 맡는다. 효과 없는 00번 카드는 기본 동작을 문장으로 적는다. 자리표시자는 bonus 키와 battle.card.block만 쓴다.

**공통 키**

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| card.10000.text.bonus | 1번 주사위의 눈 + {bonus}만큼 피해. | Damage equal to die 1 + {bonus}. | {bonus} 보스 강화 값(T7, 보스 1 뒤 2, 보스 2 뒤 4) |
| card.10100.text.bonus | 1번 주사위의 눈 + {bonus}만큼 방어도. | Block equal to die 1 + {bonus}. | {bonus} 보스 강화 값(T7, T104) |
| battle.card.block | 방어도: {0}번 주사위 눈 | Block: die {0} face | {0} 수 주사위 번호 목록(+로 연결). 효과 문구 키가 없을 때의 대체 줄, 짝은 battle.card.damage |

**카드별 키 (103장)**

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| card.10000.name | 기본 공격 | Basic Attack | — |
| card.10000.text | 1번 주사위의 눈만큼 피해. | Damage equal to die 1. | — |
| card.10001.name | 여섯 더하기 | Plus Six | — |
| card.10001.text | 눈 +6. | Value +6. | — |
| card.10002.name | 작은 눈 세 배 | Small Triple | — |
| card.10002.text | 눈이 6 이하이면 눈 ×3. | If the value is 6 or less, value ×3. | — |
| card.10003.name | 영점 재굴림 | Zero Reroll | — |
| card.10003.text | 눈이 0이면 재굴림(최대 2회). | If the value is 0, reroll (up to 2 times). | — |
| card.10004.name | 하나 더 | One More | — |
| card.10004.text | 눈이 1이면 재사용(최대 2회). | If the value is 1, reuse (up to 2 times). | — |
| card.10005.name | 최고 두 배 | Top Double | — |
| card.10005.text | 눈이 최대 면이면 눈 ×2. | If the value is this die's highest face, value ×2. | — |
| card.10006.name | 방어 깨기 | Guard Breaker | — |
| card.10006.text | 상대에게 방어도가 있으면 눈 +10. | If the enemy has Block, value +10. | — |
| card.10007.name | 홀짝 공격 | Odd or Even | — |
| card.10007.text | 홀수면 눈 +6. 짝수면 원래 눈만큼 방어도를 더 얻는다. | If odd, value +6. If even, gain Block equal to the original value. | — |
| card.10008.name | 셋의 배수 | Multiple of Three | — |
| card.10008.text | 눈이 3의 배수면 눈 +9. | If the value is a multiple of 3, value +9. | — |
| card.10009.name | 운 시험 | Gamble | — |
| card.10009.text | 눈을 0으로 바꾸고, 0~30의 무작위 추가 피해. | Set the value to 0, then deal 0 to 30 random extra damage. | — |
| card.10100.name | 기본 수비 | Basic Guard | — |
| card.10100.text | 1번 주사위의 눈만큼 방어도. | Block equal to die 1. | — |
| card.10101.name | 단단한 수비 | Solid Guard | — |
| card.10101.text | 눈 +6. | Value +6. | — |
| card.10102.name | 다시 막기 | Guard Again | — |
| card.10102.text | 눈이 최대 면이 아니면 재사용(최대 1회). | If the value is not this die's highest face, reuse (once). | — |
| card.10103.name | 바닥 보강 | Low Brace | — |
| card.10103.text | 눈이 최소 면이면 눈 +6. | If the value is this die's lowest face, value +6. | — |
| card.10104.name | 반격 수비 | Counter Guard | — |
| card.10104.text | 짝수면 눈 +6. 홀수면 원래 눈만큼 추가 피해. | If even, value +6. If odd, deal extra damage equal to the original value. | — |
| card.10105.name | 두 번 굴림 | Best of Two | — |
| card.10105.text | 두 번 굴려 큰 값을 쓴다. | Roll twice and use the higher. | — |
| card.10106.name | 영점 수비 | Zero Guard | — |
| card.10106.text | 눈이 0이면 눈 +10. | If the value is 0, value +10. | — |
| card.10107.name | 모두 다른 면 | Distinct Faces | — |
| card.10107.text | 이 주사위의 면이 모두 다르면 눈 +10. | If all faces of this die are different, value +10. | — |
| card.20000.name | 두 번 치기 | Double Hit | — |
| card.20000.text | 1·2번 주사위의 눈만큼 피해. | Damage equal to dice 1 and 2. | — |
| card.20001.name | 큰 눈 둘 | Big Pair | — |
| card.20001.text | 1·2번: 눈이 6 이상이면 눈 +6. | Dice 1 and 2: if the value is 6 or more, value +6. | — |
| card.20002.name | 하나 되돌리기 | Undo One | — |
| card.20002.text | 1번: 눈이 1이면 재굴림(최대 2회). 2번: 1번 눈이 1이면 재사용(최대 1회). | Die 1: if the value is 1, reroll (up to 2 times). Die 2: if die 1 is 1, reuse (once). | — |
| card.20003.name | 같은 눈 | Matching Pair | — |
| card.20003.text | 2번: 1번과 눈이 같으면 눈 ×2. | Die 2: if equal to die 1, value ×2. | — |
| card.20004.name | 둘 다 하나 | Double Ones | — |
| card.20004.text | 2번: 두 주사위 눈이 모두 1이면 눈 +30. | Die 2: if both dice are 1, value +30. | — |
| card.20005.name | 최고 이어받기 | Top Carry | — |
| card.20005.text | 2번: 1번 눈이 최대 면이면 1번 눈만큼 눈 증가. | Die 2: if die 1 shows its highest face, add die 1's value. | — |
| card.20006.name | 셋의 짝 | Threes | — |
| card.20006.text | 1번: 3의 배수면 눈 +3. 2번: 두 눈이 모두 3의 배수면 눈 +12. | Die 1: if a multiple of 3, value +3. Die 2: if both values are multiples of 3, value +12. | — |
| card.20007.name | 바닥과 천장 | Floor and Ceiling | — |
| card.20007.text | 1번: 눈이 최소 면이면 다음 주사위 눈 +10. 2번: 원래 눈이 최대 면이면 재사용(최대 1회). | Die 1: if it shows its lowest face, next die +10. Die 2: if the original value is its highest face, reuse (once). | — |
| card.20008.name | 홀수 연타 | Odd Flurry | — |
| card.20008.text | 1번: 홀수면 눈 +3. 2번: 두 주사위의 원래 눈이 모두 홀수면 재사용(최대 1회). | Die 1: if odd, value +3. Die 2: if both original values are odd, reuse (once). | — |
| card.20100.name | 치고 막기 | Strike and Guard | — |
| card.20100.text | 1번 주사위의 눈만큼 피해, 2번 주사위의 눈만큼 방어도. | Damage equal to die 1, Block equal to die 2. | — |
| card.20101.name | 고른 손 | Steady Hands | — |
| card.20101.text | 1·2번: 눈 +3. | Dice 1 and 2: value +3. | — |
| card.20102.name | 엇갈린 짝 | Crossed Parity | — |
| card.20102.text | 1번: 홀수면 눈 +6. 2번: 짝수면 눈 +6. | Die 1: if odd, value +6. Die 2: if even, value +6. | — |
| card.20103.name | 넘어서기 | Overtake | — |
| card.20103.text | 2번: 1번 눈보다 크면 1번 눈만큼 추가 피해. | Die 2: if higher than die 1, deal extra damage equal to die 1. | — |
| card.20104.name | 따라잡기 | Catch Up | — |
| card.20104.text | 2번: 1번 눈보다 작으면 1번 눈과 같게 바꾼다. | Die 2: if lower than die 1, set it to die 1's value. | — |
| card.20105.name | 다른 면 둘 | Distinct Pair | — |
| card.20105.text | 1·2번: 그 주사위의 면이 모두 다르면 눈 +6. | Dice 1 and 2: if all faces of that die are different, value +6. | — |
| card.20106.name | 홀수 묶음 | Odd Bundle | — |
| card.20106.text | 1번: 홀수면 눈 +6. 2번: 두 눈이 모두 홀수면 둘 중 작은 값만큼 눈 증가. | Die 1: if odd, value +6. Die 2: if both values are odd, add the lower of the two. | — |
| card.20107.name | 온전한 주사위 | Full Set | — |
| card.20107.text | 1번: 그 주사위의 면이 1, 2, 3, 4, 5, 6이면 눈 +12. | Die 1: if its faces are 1, 2, 3, 4, 5, 6, value +12. | — |
| card.20200.name | 막고 치기 | Guard and Strike | — |
| card.20200.text | 1번 주사위의 눈만큼 방어도, 2번 주사위의 눈만큼 피해. | Block equal to die 1, damage equal to die 2. | — |
| card.20201.name | 영점 증폭 | Zero Boost | — |
| card.20201.text | 1번: 눈이 0이면 다음 주사위 눈 ×2. | Die 1: if the value is 0, next die ×2. | — |
| card.20202.name | 작은 눈 보강 | Small Boost | — |
| card.20202.text | 1·2번: 눈이 6 이하이면 눈 +6. | Dice 1 and 2: if the value is 6 or less, value +6. | — |
| card.20203.name | 셋의 신호 | Three Signal | — |
| card.20203.text | 1번: 눈이 3의 배수면 다음 주사위 눈 +6. | Die 1: if a multiple of 3, next die +6. | — |
| card.20204.name | 모아 치기 | Wind Up | — |
| card.20204.text | 1번: 눈이 6 이하이면 눈을 0으로 바꾸고 다음 주사위 눈 +12. | Die 1: if the value is 6 or less, set it to 0 and next die +12. | — |
| card.20205.name | 가까운 눈 | Close Call | — |
| card.20205.text | 2번: 1번 눈과 차이가 2 이하이면 눈 +10. | Die 2: if within 2 of die 1, value +10. | — |
| card.20206.name | 방패 밀치기 | Shield Bash | — |
| card.20206.text | 1번: 짝수면 눈 +6. 2번: 짝수면 현재 방어도만큼 추가 피해, 방어도를 절반으로(올림). | Die 1: if even, value +6. Die 2: if even, deal extra damage equal to your Block, then halve your Block (rounded up). | — |
| card.20207.name | 좁은 면 | Narrow Faces | — |
| card.20207.text | 1·2번: 그 주사위의 최대 면과 최소 면의 차이가 2 이하이면 눈 +4. | Dice 1 and 2: if that die's highest and lowest faces differ by 2 or less, value +4. | — |
| card.20300.name | 이중 수비 | Double Guard | — |
| card.20300.text | 1·2번 주사위의 눈만큼 방어도. | Block equal to dice 1 and 2. | — |
| card.20301.name | 가시 방패 | Spiked Guard | — |
| card.20301.text | 1·2번: 눈의 절반(올림)만큼 추가 피해. | Dice 1 and 2: deal extra damage equal to half the value (rounded up). | — |
| card.20302.name | 짝수 벽 | Even Wall | — |
| card.20302.text | 1번: 짝수면 눈 +4. 2번: 두 눈이 모두 짝수면 눈 +6. | Die 1: if even, value +4. Die 2: if both values are even, value +6. | — |
| card.30000.name | 세 번 치기 | Triple Hit | — |
| card.30000.text | 1~3번 주사위의 눈만큼 피해. | Damage equal to dice 1 to 3. | — |
| card.30001.name | 고른 세 타 | Steady Three | — |
| card.30001.text | 1~3번: 눈 +2. | Dice 1 to 3: value +2. | — |
| card.30002.name | 셋 계단 | Three Steps | — |
| card.30002.text | 1번: 3의 배수면 눈 +3. 2번: 3의 배수면 눈 +6. 3번: 3의 배수면 눈 +9. | Die 1: if a multiple of 3, value +3. Die 2: same, +6. Die 3: same, +9. | — |
| card.30003.name | 셋의 완성 | All Threes | — |
| card.30003.text | 3번: 세 눈이 모두 3의 배수면 눈 +30. | Die 3: if all three values are multiples of 3, value +30. | — |
| card.30004.name | 낮은 눈 모으기 | Low Gather | — |
| card.30004.text | 1·2번: 눈이 3 이하이면 마지막 주사위 눈 +3. | Dice 1 and 2: if the value is 3 or less, last die +3. | — |
| card.30005.name | 흡수 | Drain | — |
| card.30005.text | 3번: 이 주사위로 준 막히지 않은 피해만큼 방어도를 더 얻는다. | Die 3: gain Block equal to the unblocked damage it dealt. | — |
| card.30006.name | 바닥 더하기 | Add the Lowest | — |
| card.30006.text | 3번: 세 눈 중 가장 작은 값만큼 눈 증가. | Die 3: add the lowest of the three values. | — |
| card.30101.name | 엇갈린 둘 | Crossed Two | — |
| card.30101.text | 1번: 홀수면 눈 +6. 2번: 짝수면 눈 +6. | Die 1: if odd, value +6. Die 2: if even, value +6. | — |
| card.30102.name | 하나 모으기 | Ones Gather | — |
| card.30102.text | 3번: 세 눈 중 1인 눈 하나당 눈 +6. | Die 3: value +6 for each 1 among the three values. | — |
| card.30103.name | 높고 낮게 | High and Low | — |
| card.30103.text | 1·2번: 눈이 6 이상이면 눈 +6. 3번: 눈이 3 이하이면 눈 +6. | Dice 1 and 2: if 6 or more, value +6. Die 3: if 3 or less, value +6. | — |
| card.30104.name | 물러섰다 치기 | Step Back | — |
| card.30104.text | 1번: 눈 −4. 2번: 눈 +12. | Die 1: value −4. Die 2: value +12. | — |
| card.30105.name | 막힌 만큼 | Blocked Return | — |
| card.30105.text | 3번: 이 카드로 준 피해 중 상대 방어도에 막힌 양만큼 눈 증가. | Die 3: add the damage from this card that the enemy's Block stopped. | — |
| card.30200.name | 치고 막고 치기 | Hit Guard Hit | — |
| card.30200.text | 1·3번 주사위의 눈만큼 피해, 2번 주사위의 눈만큼 방어도. | Damage equal to dice 1 and 3, Block equal to die 2. | — |
| card.30201.name | 같은 앞 둘 | Front Match | — |
| card.30201.text | 3번: 1번과 2번 눈이 같으면 눈 +12. | Die 3: if dice 1 and 2 are equal, value +12. | — |
| card.30202.name | 갈림길 | Fork | — |
| card.30202.text | 1번: 홀수면 눈 +3. 2번: 짝수면 눈 +3. 3번: 홀수면 1번 눈만큼 추가 피해, 짝수면 2번 눈만큼 방어도를 더 얻는다. | Die 1: if odd, value +3. Die 2: if even, value +3. Die 3: if odd, deal extra damage equal to die 1; if even, gain Block equal to die 2. | — |
| card.30203.name | 셋의 사슬 | Three Chain | — |
| card.30203.text | 1·2번: 3의 배수면 다음 주사위 눈 +6. 3번: 3의 배수면 눈 +6. | Dice 1 and 2: if a multiple of 3, next die +6. Die 3: if a multiple of 3, value +6. | — |
| card.30204.name | 앞뒤 보강 | Both Ends | — |
| card.30204.text | 1번: 눈 +3. 3번: 눈 +6. | Die 1: value +3. Die 3: value +6. | — |
| card.30300.name | 치고 두 번 막기 | Hit and Hold | — |
| card.30300.text | 1번 주사위의 눈만큼 피해, 2·3번 주사위의 눈만큼 방어도. | Damage equal to die 1, Block equal to dice 2 and 3. | — |
| card.30301.name | 첫 타 보강 | Strong Opener | — |
| card.30301.text | 1번: 눈 +6. | Die 1: value +6. | — |
| card.30302.name | 최고의 한 수 | Top Repeat | — |
| card.30302.text | 1번: 눈이 최대 면이면 재사용(최대 1회). | Die 1: if it shows its highest face, reuse (once). | — |
| card.30303.name | 고른 첫 타 | Picked Opener | — |
| card.30303.text | 1번: 두 번 굴려 큰 값을 쓴다. | Die 1: roll twice and use the higher. | — |
| card.30304.name | 가시 벽 | Spiked Wall | — |
| card.30304.text | 1번: 눈 −6. 2·3번: 눈의 절반(올림)만큼 추가 피해. | Die 1: value −6. Dice 2 and 3: deal extra damage equal to half the value (rounded up). | — |
| card.30305.name | 밑 받치기 | Underpin | — |
| card.30305.text | 2·3번: 1번 눈보다 작으면 눈 +6. | Dice 2 and 3: if lower than die 1, value +6. | — |
| card.30306.name | 다져 놓기 | Set Firm | — |
| card.30306.text | 1번: 눈이 6 미만이면 6으로 바꾼다. 2·3번: 눈 +3. | Die 1: if below 6, set it to 6. Dice 2 and 3: value +3. | — |
| card.30400.name | 막고 두 번 치기 | Guard and Twin Hit | — |
| card.30400.text | 1번 주사위의 눈만큼 방어도, 2·3번 주사위의 눈만큼 피해. | Block equal to die 1, damage equal to dice 2 and 3. | — |
| card.30401.name | 셋의 신호 둘 | Double Signal | — |
| card.30401.text | 1번: 눈이 3의 배수면 다음 두 주사위 눈 각각 +6. | Die 1: if a multiple of 3, the next two dice +6 each. | — |
| card.30402.name | 다른 면 신호 | Distinct Signal | — |
| card.30402.text | 1번: 그 주사위의 면이 모두 다르면 다음 두 주사위 눈 각각 +6. | Die 1: if all its faces are different, the next two dice +6 each. | — |
| card.30403.name | 내주고 치기 | Trade Off | — |
| card.30403.text | 1번: 눈 −6. 2·3번: 눈 +6. | Die 1: value −6. Dice 2 and 3: value +6. | — |
| card.30404.name | 짝 하나 홀 둘 | Even Then Odds | — |
| card.30404.text | 1번: 짝수면 눈 +4. 2·3번: 홀수면 눈 +6. | Die 1: if even, value +4. Dice 2 and 3: if odd, value +6. | — |
| card.30601.name | 앞질러 치기 | Outpace | — |
| card.30601.text | 3번: 처음 쓸 때, 자신의 눈보다 작은 앞 주사위 하나당 재사용 1회(최대 2회). | Die 3: on first use, reuse once for each earlier die lower than it (up to 2). | — |
| card.30602.name | 방패 던지기 | Shield Throw | — |
| card.30602.text | 3번: 현재 방어도를 최대 12까지 깎고, 깎은 만큼 눈 증가. | Die 3: spend up to 12 of your Block and add the amount spent. | — |
| card.30603.name | 영점 모으기 | Zero Gather | — |
| card.30603.text | 1·2번: 눈이 0이면 마지막 주사위 눈 +10. | Dice 1 and 2: if the value is 0, last die +10. | — |
| card.30604.name | 높은 둘 | High Pair | — |
| card.30604.text | 3번: 앞의 두 눈이 모두 8 이상이면 눈 +10. | Die 3: if both earlier values are 8 or more, value +10. | — |
| card.30605.name | 짝수 모으기 | Even Gather | — |
| card.30605.text | 1·2번: 짝수면 마지막 주사위 눈 +4. 3번: 홀수면 눈 +8. | Dice 1 and 2: if even, last die +4. Die 3: if odd, value +8. | — |
| card.30606.name | 셋 모으기 | Three Gather | — |
| card.30606.text | 1·2번: 3의 배수면 마지막 주사위 눈 +6. 3번: 원래 눈이 3의 배수면 눈 +12. | Dice 1 and 2: if a multiple of 3, last die +6. Die 3: if the original value is a multiple of 3, value +12. | — |
| card.30607.name | 네 배 | Quadruple | — |
| card.30607.text | 1번: 그 주사위의 면이 모두 다르지는 않으면 마지막 주사위 눈 절반(버림). 2번: 그 주사위의 면이 모두 같지는 않으면 마지막 주사위 눈 절반(버림). 3번: 눈 ×4. | Die 1: if its faces are not all different, halve the last die (rounded down). Die 2: if its faces are not all the same, halve the last die (rounded down). Die 3: value ×4. | — |
| card.40000.name | 네 번 치기 | Quad Hit | — |
| card.40000.text | 1~4번 주사위의 눈만큼 피해. | Damage equal to dice 1 to 4. | — |
| card.40001.name | 셋 쌓기 | Three Stack | — |
| card.40001.text | 1~3번: 3의 배수면 마지막 주사위 눈 +3. 4번: 눈이 15 이상이면 재사용(최대 1회). | Dice 1 to 3: if a multiple of 3, last die +3. Die 4: if 15 or more, reuse (once). | — |
| card.40002.name | 큰 마무리 | Big Finish | — |
| card.40002.text | 4번: 눈이 10 이상이면 눈 +12. | Die 4: if 10 or more, value +12. | — |
| card.40003.name | 오르막 | Uphill | — |
| card.40003.text | 2·3번: 앞 주사위 눈보다 크면 눈 +3. 4번: 앞 주사위 눈보다 크면 눈 +6. | Dice 2 and 3: if higher than the previous die, value +3. Die 4: if higher than the previous die, value +6. | — |
| card.40004.name | 모두 걸기 | All In | — |
| card.40004.text | 1~3번: 눈을 0으로 바꾼다. 4번: 앞의 세 주사위에서 잃은 눈의 합이 18 이상이면 재사용 2회. | Dice 1 to 3: set the value to 0. Die 4: if dice 1 to 3 lost 18 or more in total, reuse twice. | — |
| card.40101.name | 버티기 | Hold Out | — |
| card.40101.text | 4번: 눈이 6 미만이면 재굴림(최대 2회). | Die 4: if below 6, reroll (up to 2 times). | — |
| card.40102.name | 확실한 수비 | Sure Guard | — |
| card.40102.text | 4번: 세 번 굴려 가장 작은 값을 쓰고 눈 +12. | Die 4: roll three times, use the lowest, then value +12. | — |
| card.40201.name | 셋의 방패 | Three Shield | — |
| card.40201.text | 3번: 3의 배수면 눈 +9. | Die 3: if a multiple of 3, value +9. | — |
| card.40202.name | 신호 둘 | Two Signals | — |
| card.40202.text | 1번: 눈이 1이면 3번 주사위 눈 +6. 2번: 눈이 0이면 4번 주사위 눈 +10. | Die 1: if 1, die 3 +6. Die 2: if 0, die 4 +10. | — |
| card.40203.name | 모두 다른 넷 | All Unique | — |
| card.40203.text | 4번: 네 주사위 모두 각각 면이 모두 다르면 앞의 세 주사위의 원래 눈 합만큼 눈 증가. | Die 4: if each of the four dice has all different faces, add the original values of dice 1 to 3. | — |
| card.40500.name | 번갈아 | Alternate | — |
| card.40500.text | 1·3번 주사위의 눈만큼 피해, 2·4번 주사위의 눈만큼 방어도. | Damage equal to dice 1 and 3, Block equal to dice 2 and 4. | — |
| card.40501.name | 번갈아 홀짝 | Alternating Parity | — |
| card.40501.text | 1번: 홀수면 눈 +3. 2번: 짝수면 눈 +3. 3번: 홀수면 눈 +6. 4번: 짝수면 눈 +6. | Die 1: if odd, +3. Die 2: if even, +3. Die 3: if odd, +6. Die 4: if even, +6. | — |
| card.40502.name | 다른 면 넷 | Distinct Four | — |
| card.40502.text | 1·2번: 그 주사위의 면이 모두 다르면 눈 +3. 3·4번: 그 주사위의 면이 모두 다르면 눈 +6. | Dice 1 and 2: if all faces of that die are different, value +3. Dice 3 and 4: same, value +6. | — |
| card.40503.name | 최고 넷 | Top Four | — |
| card.40503.text | 1~4번: 눈이 최대 면이면 눈 +3. | Dice 1 to 4: if it shows its highest face, value +3. | — |
| card.40504.name | 뒤집기 | Flip | — |
| card.40504.text | 1~4번: 눈이 0이면 10으로, 아니면 0으로 바꾼다. | Dice 1 to 4: if the value is 0, set it to 10; otherwise set it to 0. | — |
| card.40800.name | 막고 세 번 치기 | Guard and Triple | — |
| card.40800.text | 1번 주사위의 눈만큼 방어도, 2~4번 주사위의 눈만큼 피해. | Block equal to die 1, damage equal to dice 2 to 4. | — |
| card.40801.name | 겹치면 끝 | No Repeats | — |
| card.40801.text | 2·3번: 원래 눈이 바로 앞 주사위의 원래 눈과 같으면 눈을 0으로. 4번: 네 원래 눈이 모두 다르면 재사용(최대 1회). | Dice 2 and 3: if the original value equals the previous die's original value, set it to 0. Die 4: if all four original values are different, reuse (once). | — |
| card.41201.name | 바닥 받치기 | Lowest Support | — |
| card.41201.text | 4번: 앞의 세 눈 중 가장 작은 값만큼 눈 증가. | Die 4: add the lowest of the three earlier values. | — |
| card.41401.name | 바닥 쌓기 | Low Pile | — |
| card.41401.text | 1·2번: 눈이 1 이하이면 마지막 주사위 눈 +3. 3번: 눈이 0이면 마지막 주사위 재사용(최대 1회). | Dice 1 and 2: if 1 or less, last die +3. Die 3: if 0, reuse the last die (once). | — |
| card.41402.name | 하나 쌓기 | Ones Pile | — |
| card.41402.text | 1~3번: 눈이 1이면 마지막 주사위 눈 +4. | Dice 1 to 3: if the value is 1, last die +4. | — |
| card.41500.name | 철벽 | Full Guard | — |
| card.41500.text | 1~4번 주사위의 눈만큼 방어도. | Block equal to dice 1 to 4. | — |

**지우는 키(T105):** card.N1~N7·S1~S3의 name·text, card.basic.name·text·text.bonus, battle.card.damageFactor(새 풀에는 배율이 없음). **그대로 쓰는 키:** shop.remove.blocked.generic(최소 덱 장수 값이 없을 때만), battle.card.unsupported, battle.card.damage. 「제거할 수 있는 카드 없음」은 새 키 shop.remove.blocked.noRemovable(2절, 요청 A-010)이다.

## 11. 전투 화면 공·수·방어도 표시 문구 (아트 요청 A-003, T105, ART_BIBLE 6.13)

키 이름은 코드 기준이다. 숫자는 코어 값 그대로 넣는다(화면 숫자 = 실제 계산). 빼기 기호는 다른 문구(event.trade.costLine)와 맞춰 「−」(U+2212)를 쓴다. 코드 기본값의 ASCII 하이픈보다 이 표를 기준으로 한다.

| 키 | 한국어 | English | 자리표시자 |
|---|---|---|---|
| battle.card.roll.maxOf | 큰 값 {0} | Highest of {0} | {0} 굴림 횟수(n번 굴려 큰 값, CARD_SET_1 6-3 roll) |
| battle.card.roll.minOf | 작은 값 {0} | Lowest of {0} | {0} 굴림 횟수(n번 굴려 작은 값) |
| battle.card.reuse | 재사용 | Reuse | — (주사위 칸 재사용 표식) |
| battle.hit.blocked | 막음 {0} | Blocked {0} | {0} 방어도가 막은 양. 적 방어도가 내 피해를 막을 때와 내 방어도가 적 공격을 막을 때 둘 다 쓴다(막힌 피해, T99). 문구에 누구의 방어도인지 적지 않아 두 경우 모두 맞는다 |
| battle.hit.extra | +{0} 추가 피해 | +{0} extra damage | {0} 추가 피해 양(무작위 피해 포함) |
| battle.block.extra | +{0} 추가 방어도 | +{0} extra Block | {0} 추가 방어도 양 |
| battle.enemy.attackBlocked | 방어도로 막음 {0} · 체력 −{1} | Block stopped {0} · Health −{1} | {0} 내 방어도가 막은 양, {1} 실제 체력 감소(받은 피해, T118) |

- 「Blocked {0} by Block」은 같은 낱말이 겹쳐 영어를 「Block stopped {0}」로 바꿨다.
- 방어도 영어 표기는 Block이다(CARD_SET_1 9절).
