# 전투·상점 화면 임시 아트 구현 계획

2026-12-14 아트 팀장 초안. 규격은 [ART_BIBLE](ART_BIBLE.md) §6·§8이 기준이고 이 문서는 구현 순서와 경계만 다룬다. 화면 구조·Presentation 경계·Unity 일정은 `Document/Other/COORD/AGREEMENTS.md` A-8, A-9에서 프로그래밍 팀장과 협의한다. 코드는 협의 합의 전에는 쓰지 않는다.

## 1. 전제 (커밋된 Core·App 기준)

- 전투: `BattleState`(Hand, DiscardPile, DrawCount, PlayerHealth, EnemyManpower, RemainingEnemyCount, LeverageTenths, Status), `PreviewCard`, `PlayCard`→`BattleActionResult`(PlayerRolls, AdjustedPlayerRolls, CardDamage, EnemyAttacked, EnemyDamage, VictoryReward, Status), `Pass`.
- 상점: `ShopState`/`RunState`의 `ModificationOffers`(6칸), `CardOffers`(3칸), `NextRerollCost`, `GetPurchaseOptions`/`TryPurchase`/`TryPurchaseCard`/`TryReroll`. 산 칸은 `IsSold`, 구매 불가는 `IsAvailable=false`.
- 수치는 `BigInteger`다. 표시 코드는 임의 크기 정수를 문자열로 그대로 내야 하고(A-2 합의) double 변환을 거치지 않는다.
- 상태 갱신은 `PlayCard` 호출 즉시 끝난다. 화면 연출은 그 결과를 시간순으로 재생하므로 **호출 전 값(이전 체력·적 인력·카운트·손패)을 화면이 먼저 잡아 두어야** 한다.

## 2. 구조 제안 (A-8)

폴더(`Game.Presentation`, 프로그래밍 팀장이 A-1에서 정한 `Presentation/Art/`를 포함):

```
Assets/1.Scripts/Presentation/
  Art/        ArtPalette, ArtSlot, ArtSlotCatalog, 임시 생성기(프리미티브·절차 텍스처), 슬롯별 한 곳
  Common/     BigNumberText(자릿수 자동 크기), 문자열 조회 어댑터, 입력 레이캐스터, 카메라 포즈, 트윈 유틸
  Battle/     BattleScreen(진입점), BattleViewModel, BattleSequencer(연출), 손패·주사위줄·적 스탠디·간판·벨
  Shop/       ShopScreen, ShopViewModel, 진열대 9칸, 주사위 6면 전개도, 대상 선택
```

- **화면 코드는 규칙을 계산하지 않는다.** Core·App의 상태를 읽어 보이고, 입력은 명령(카드 내기, 넘기기, 구매, 리롤, 나가기)으로만 App에 넘긴다. 규칙 판정·가격·유효성은 Core 결과를 그대로 표시한다(보이는 숫자 = 실제 계산).
- **뷰모델(읽기 전용 스냅샷):** 화면은 `BattleViewModel`/`ShopViewModel`이 내는 값만 본다. 뷰모델은 Presentation 안에서 Core 상태를 읽어 만든다. Core·App에는 화면용 필드를 추가하지 않는다. 연출에 필요한 "호출 전 값"은 뷰모델이 호출 직전에 잡는다.
- **씬:** 기존 `Bootstrap.unity`에 더해 `Battle.unity`, `Shop.unity` 두 씬을 만들고 각 씬은 빈 루트 + 진입점 컴포넌트 하나만 둔다. 사물은 진입점이 런타임에 코드로 만든다(임시 아트가 코드 생성이므로 씬·프리팹을 손으로 편집하지 않는다). 그래서 이 작업의 Unity 사용은 컴파일·플레이 캡처 확인에 한정된다. 나중에 실제 그림으로 바꿀 때 사물의 프리팹화는 그때 정한다.
- **슬롯 연결:** 모든 사물은 `ArtSlot` 키로 `ArtSlotCatalog`에서 내용을 받는다(A-1). 반응 연출은 슬롯 부모 트랜스폼·틴트에만 건다.
- **테스트:** 표시 규칙 중 Unity 없이 검증 가능한 것(자릿수별 글자 크기 단계, 가격표 문자열, 칸 배치 좌표 계산)은 순수 함수로 빼 EditMode로 검증한다. 화면 모양은 캡처로 확인한다.
- **입력:** 마우스 중심. 호버(올라옴+Candle 테두리), 클릭(선택·실행), 우클릭 또는 Esc(취소). 키보드 단축은 후속.

## 3. 작업 순서

| 단계 | 내용 | 산출 | Unity |
|---|---|---|---|
| P0 | 공통 기반: `ArtPalette`, `ArtSlot`, `ArtSlotCatalog`, 프리미티브·절차 텍스처 헬퍼, `BigNumberText`(실제 값 그대로·자릿수 자동 크기), 문자열 조회 어댑터, 카메라 포즈 | 컴파일되는 기반 + EditMode | 컴파일·EditMode |
| P1 | 전투 테이블 정적 배치: 천·레일·구역 표시·모서리 장식·스포트라이트·비네트 (§6.1) | 빈 전투 화면 | 컴파일·캡처 |
| P2 | 카드: 전투 카드 앞·뒷면, 손패 부채꼴 배치, 호버·선택, 드로우·버림 더미 (§6.2) | 손패 상호작용 | 컴파일·캡처 |
| P3 | 주사위: 큐브, 면 숫자 규칙(0 Blood·큰 수 Candle·자릿수 축소), 4개 자리, 굴림 연출 (§6.3) | 주사위 줄 | 컴파일·캡처 |
| P4 | 적: 스탠디(일반·엘리트·보스 도형), 이름표, 정보 간판(인력·카운트·행동), 반응 (§6.4) | 적 구역 | 컴파일·캡처 |
| P5 | 전투 연결: 체력 표시, 행동 패스 벨(§6.5), `BattleSequencer`로 카드 제출 연출 전체 순서 연결, 승패 표시, 오버킬 보상 표시 | 한 전투 끝까지 | 컴파일·플레이 |
| P6 | 상점 진열대: 천막·선반 2줄 9칸, 주사위 상품·카드 상품 칸, 가격표, 품절·구매 불가, 리롤 레버, 나가기 (§6.6) | 정적 진열 | 컴파일·캡처 |
| P7 | 상점 상호작용: 호버 미리보기(6면 전후 전개도, 카드 확대), 구매 흐름(직접 선택 슬롯의 대상 주사위·면 선택), 자원 표시 | 구매·리롤 | 컴파일·플레이 |
| P8 | 점검: 1280×720·1920×1080 캡처, 세이프 영역, 큰 수·0 면, 9칸 가독성, 텍스트 잘림, 검수 표 | 캡처·검수 기록 | 플레이 캡처 |

- P0은 선행이고 나머지는 P1→P2→P3→P4→P5가 전투, P6→P7이 상점이다. 전투와 상점은 P0 이후 병렬 가능하다.
- 완료 기준: 한 전투를 시작부터 승·패까지 마우스로 진행할 수 있고, 상점에서 주사위 개조·카드 구매·리롤·나가기가 된다. 화면 숫자는 전부 Core 값이다.

## 4. 인력 배분 안 (총괄 확인 필요)

- 파일 소유를 나누면 동시에 작업할 수 있다. P0(`Art/`, `Common/`)은 아트 팀장이 먼저 쓰고, P1~P5 `Battle/`은 아트 팀장, P6~P7 `Shop/`은 **아트 팀원 세션 1개**(P0 완료 뒤 투입). 같은 파일을 두 세션이 고치지 않는다.
- 팀원이 필요한지는 합의 뒤 총괄에게 요청한다.

## 5. 위험·열린 질문

1. 손패가 늘어날 때 배치(기획서상 손패 4장)와 카드 확대 규칙은 4장 기준으로 시작한다. 이 값은 설정으로 둔다.
2. 주사위 면 숫자가 4자리 이상이면 보조 표시(툴팁에 전체 값)를 둔다(A-2 후속).
3. 적 종류별 도형(§6.4)은 적 명세(EnemyCatalog)의 종류·이름을 그대로 읽는다. 챕터 3 적 구성이 정해지기 전까지 일반·엘리트·보스 3종 도형으로 시작한다.
4. 이벤트·노드 선택·챕터 선택·타이틀·보상 화면은 이 계획 범위 밖이다(다음 계획).
