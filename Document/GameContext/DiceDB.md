# 주사위 개조 상품 데이터베이스

## A. 일반 강화형 — 20종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 01 | 무작위 강화 I | 무작위 한 면 +1 | +0.167 | 저가 |
| 02 | 무작위 강화 II | 무작위 한 면 +2 | +0.333 | 저가 |
| 03 | 2면 강화 I | 무작위 두 면 각각 +1 | +0.333 | 저가 |
| 04 | 저점 강화 I | 최솟값 +2 | +0.333 | 저가 |
| 05 | 고점 강화 I | 최댓값 +2 | +0.333 | 저가 |
| 06 | 양극 강화 I | 최솟값과 최댓값 각각 +1 | +0.333 | 저가 |
| 07 | 무작위 강화 III | 무작위 한 면 +3 | +0.5 | 중가 |
| 08 | 3면 강화 | 무작위 세 면 각각 +1 | +0.5 | 중가 |
| 09 | 하위 3면 강화 | 가장 낮은 세 면 각각 +1 | +0.5 | 중가 |
| 10 | 상위 3면 강화 | 가장 높은 세 면 각각 +1 | +0.5 | 중가 |
| 11 | 저점 강화 II | 최솟값 +3 | +0.5 | 중가 |
| 12 | 고점 강화 II | 최댓값 +3 | +0.5 | 중가 |
| 13 | 4면 강화 | 무작위 네 면 각각 +1 | +0.667 | 고가 |
| 14 | 2면 강화 II | 무작위 두 면 각각 +2 | +0.667 | 고가 |
| 15 | 양극 강화 II | 최솟값과 최댓값 각각 +2 | +0.667 | 고가 |
| 16 | 하위 2면 강화 | 가장 낮은 두 면 각각 +2 | +0.667 | 고가 |
| 17 | 상위 2면 강화 | 가장 높은 두 면 각각 +2 | +0.667 | 고가 |
| 18 | 도박 강화 | 무작위 한 면 +1~5 | 평균 +0.5 | 중가 |
| 19 | 저점 도박 강화 | 최솟값 +1~5 | 평균 +0.5 | 중가 |
| 20 | 고점 도박 강화 | 최댓값 +1~5 | 평균 +0.5 | 중가 |

## B. 조건부 강화형 — 7종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 21 | 홀수 강화 | 모든 홀수 면 +1 | 0~+1 | 중가 |
| 22 | 짝수 강화 | 모든 짝수 면 +1 | 0~+1 | 중가 |
| 23 | 저점 일괄 강화 | 최솟값과 동일한 모든 면 +1 | +0.167~+1 | 중가 |
| 24 | 고점 일괄 강화 | 최댓값과 동일한 모든 면 +1 | +0.167~+1 | 중가 |
| 25 | 삼배수 강화 | 3의 배수인 모든 면 +1 | 0~+1 | 중가 |
| 26 | 중복 강화 | 중복된 눈을 가진 모든 면 +1 | 0~+1 | 중가 |
| 27 | 비중복 강화 | 중복되지 않은 눈을 가진 모든 면 +1 | 0~+1 | 중가 |

## C. 고정 희생형 — 8종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 28 | 상향 희생 | 0보다 큰 최솟값 -1, 최댓값 +2 | +0.167 | 저가 |
| 29 | 하향 희생 I | 0보다 큰 최댓값 -1, 최솟값 +2 | +0.167 | 저가 |
| 30 | 하향 희생 II | 1보다 큰 최댓값 -2, 최솟값 +4 | +0.333 | 저가 |
| 31 | 2면 상향 희생 | 0보다 큰 가장 낮은 두 면 각각 -1, 최댓값 +5 | +0.5 | 중가 |
| 32 | 2면 하향 희생 | 0보다 큰 가장 높은 두 면 각각 -1, 최솟값 +5 | +0.5 | 중가 |
| 33 | 3면 상향 희생 | 0보다 큰 가장 낮은 세 면 각각 -1, 최댓값 +6 | +0.5 | 중가 |
| 34 | 3면 하향 희생 | 0보다 큰 가장 높은 세 면 각각 -1, 최솟값 +6 | +0.5 | 중가 |
| 35 | 무작위 희생 | 1보다 큰 무작위 한 면 -2, 다른 무작위 한 면 +5 | +0.5 | 중가 |

## D. 수치 이전형 — 6종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 36 | 영점 이전 I | 0보다 큰 최솟값을 0으로 변경. 최댓값에 차감량+2 추가 | +0.333 | 저가 |
| 37 | 일점 이전 I | 1보다 큰 최솟값을 1로 변경. 최댓값에 차감량+1 추가 | +0.167 | 저가 |
| 38 | 영점 이전 II | 0보다 큰 최솟값을 0으로 변경. 최댓값에 차감량+4 추가 | +0.667 | 중가 |
| 39 | 일점 이전 II | 1보다 큰 최솟값을 1로 변경. 최댓값에 차감량+3 추가 | +0.5 | 중가 |
| 40 | 영점 이전 III | 0보다 큰 가장 낮은 두 면을 0으로 변경. 최댓값에 차감량+4 추가 | +0.667 | 중가 |
| 41 | 일점 이전 III | 1보다 큰 가장 낮은 두 면을 1로 변경. 최댓값에 차감량+3 추가 | +0.5 | 중가 |

## E. 가변 희생형 — 8종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 42 | 홀수 집약 | 최댓값을 제외한 홀수 면 각각 -1, 차감한 면 하나당 최댓값 +2 | 0~+0.833 | 중가 |
| 43 | 짝수 집약 | 최댓값을 제외한 0보다 큰 짝수 면 각각 -1, 차감한 면 하나당 최댓값 +2 | 0~+0.833 | 중가 |
| 44 | 상향 집약 | 최댓값을 제외한 1보다 큰 면 각각 -2, 차감한 면 하나당 최댓값 +3 | 0~+0.833 | 중가 |
| 45 | 하향 집약 | 최솟값을 제외한 1보다 큰 면 각각 -2, 차감한 면 하나당 최솟값 +3 | 0~+0.833 | 중가 |
| 46 | 홀수 전환 | 모든 홀수 면 +1, 모든 짝수 면 -1 | -1~+1 | 저가 |
| 47 | 짝수 전환 | 모든 짝수 면 +1, 모든 홀수 면 -1 | -1~+1 | 저가 |
| 48 | 상향 전환 | 가장 낮은 세 면 각각 -1, 가장 높은 세 면 각각 +2 | +0.5~+1 | 중가 |
| 49 | 하향 전환 | 가장 높은 세 면 각각 -1, 가장 낮은 세 면 각각 +2 | +0.5~+1 | 중가 |

46~49번은 기존 예외 규칙을 적용해. 눈이 0인 면은 차감하지 않고, 반대쪽 강화량은 그대로 유지해.

## F. 직접 선택형 — 5종

| ID | 상품명 | 개조 효과 | 성장량 | 가격대 |
|---:|---|---|---:|---|
| 50 | 정밀 강화 I | 원하는 한 면 +1 | +0.167 | 저가 |
| 51 | 정밀 강화 II | 원하는 한 면 +2 | +0.333 | 저가 |
| 52 | 정밀 강화 III | 원하는 한 면 +3 | +0.5 | 중가 |
| 53 | 정밀 강화 IV | 원하는 한 면 +4 | +0.667 | 고가 |
| 54 | 정밀 도박 강화 | 원하는 한 면 +1~5 | 평균 +0.5 | 중가 |

## G. 초희귀 성장형 — 3종

| ID | 상품명 | 개조 효과 | 성장량 |
|---:|---|---|---:|
| 55 | 전면 강화 | 모든 면 +1 | +1 |
| 56 | 초정밀 강화 | 원하는 한 면 +6 | +1 |
| 57 | 하이랜더 | 중복된 눈이 없으면 모든 면 각각 +2 | +2 |

하이랜더는 여섯 눈이 모두 서로 다른 경우에만 등장하도록 처리해.

## H. 특수 개조형 — 7종

| ID | 상품명 | 개조 효과 | 성장량 |
|---:|---|---|---:|
| 58 | 뒤집어 읽기 | 모든 6을 9로 변경 | 0~+3 |
| 59 | 연속화 | 총합 15 이상일 때, 총합이 기존 총합 이상인 가장 작은 연속된 여섯 정수로 모든 눈을 변경 | 0~+0.833 |
| 60 | 극단화 | 기존 총합 2 이상일 때만 등장. 결과는 [1,1,1,1,1,기존 총합−2]를 정렬 | +0.5 |
| 61 | 균질화 | 모든 눈을 평균값으로 통일 (소수점 올림) | 0~+0.833 |
| 62 | 이원화 | 가장 낮은 세 면과 가장 높은 세 면을 각각의 평균값으로 통일 (소수점 올림) | 0~+0.667 |
| 63 | 재구성 | 총합에 +3을 더하고 모든 눈을 무작위 재분배 | +0.5 |
| 64 | 대재구성 | 총합에 +6을 더하고 모든 눈을 무작위 재분배 | +1 |

---

상품 수: A 20 / B 7 / C 8 / D 6 / E 8 / F 5 / G 3 / H 7 = 총 64종.

59번 연속화의 결과는 기존 총합 S에 대해 `a = ceil((S - 15) / 6)`을 구한 뒤 `[a,a+1,a+2,a+3,a+4,a+5]`다. S≥15에서만 적용 가능하며 총합 증가는 0~5, 실제 기댓값 증가는 0~5/6이다. 가격은 기존 특수 상품과 동일한 기본 6칩(주사위 선택 시 +1칩)이다. 이미 결과와 같은 눈이면 공통 규칙에 따라 등장하지 않는다

---

## 영어 문구와 화면용 한국어 (임시, T64)

상점 문자열 키 `shop.mod.{id}.name`, `shop.mod.{id}.effect`의 영어 값이다. `{id}`는 위 표의 ID(01~64)이며, 자릿수 표기(한 자리 앞 0)는 프로그래밍의 기존 키 형식을 따른다. 수치는 위 「개조 효과」와 같다. 표기는 담백하게 쓴다(N4). 용어는 눈 = face, 최솟값 = lowest face, 최댓값 = highest face로 통일한다. 카드 이름(Even Boost 등)과 겹치지 않게 홀수·짝수·전체 강화는 Face를 붙였다. 영어 이름은 컨셉 확정 전의 임시 이름이다.

| ID | English name | English effect |
|---:|---|---|
| 01 | Random Boost I | One random face +1 |
| 02 | Random Boost II | One random face +2 |
| 03 | Twin Boost I | Two random faces, +1 each |
| 04 | Low Boost I | Lowest face +2 |
| 05 | High Boost I | Highest face +2 |
| 06 | Pole Boost I | Lowest and highest faces, +1 each |
| 07 | Random Boost III | One random face +3 |
| 08 | Triple Boost | Three random faces, +1 each |
| 09 | Bottom Three Boost | Lowest three faces, +1 each |
| 10 | Top Three Boost | Highest three faces, +1 each |
| 11 | Low Boost II | Lowest face +3 |
| 12 | High Boost II | Highest face +3 |
| 13 | Quad Boost | Four random faces, +1 each |
| 14 | Twin Boost II | Two random faces, +2 each |
| 15 | Pole Boost II | Lowest and highest faces, +2 each |
| 16 | Bottom Two Boost | Lowest two faces, +2 each |
| 17 | Top Two Boost | Highest two faces, +2 each |
| 18 | Gamble Boost | One random face +1 to +5 |
| 19 | Low Gamble Boost | Lowest face +1 to +5 |
| 20 | High Gamble Boost | Highest face +1 to +5 |
| 21 | Odd Face Boost | All odd faces +1 |
| 22 | Even Face Boost | All even faces +1 |
| 23 | Low Sweep Boost | All faces equal to the lowest face, +1 each |
| 24 | High Sweep Boost | All faces equal to the highest face, +1 each |
| 25 | Multiple-of-3 Boost | All faces that are multiples of 3, +1 each |
| 26 | Duplicate Boost | All faces whose value appears more than once, +1 each |
| 27 | Unique Boost | All faces whose value appears only once, +1 each |
| 28 | Rise Sacrifice | Lowest face above 0 −1, highest face +2 |
| 29 | Fall Sacrifice I | Highest face above 0 −1, lowest face +2 |
| 30 | Fall Sacrifice II | Highest face above 1 −2, lowest face +4 |
| 31 | Two-Face Rise Sacrifice | Lowest two faces above 0, −1 each. Highest face +5 |
| 32 | Two-Face Fall Sacrifice | Highest two faces above 0, −1 each. Lowest face +5 |
| 33 | Three-Face Rise Sacrifice | Lowest three faces above 0, −1 each. Highest face +6 |
| 34 | Three-Face Fall Sacrifice | Highest three faces above 0, −1 each. Lowest face +6 |
| 35 | Random Sacrifice | One random face above 1 −2, another random face +5 |
| 36 | Zero Transfer I | Lowest face above 0 becomes 0. Highest face gains the amount removed, +2 |
| 37 | One Transfer I | Lowest face above 1 becomes 1. Highest face gains the amount removed, +1 |
| 38 | Zero Transfer II | Lowest face above 0 becomes 0. Highest face gains the amount removed, +4 |
| 39 | One Transfer II | Lowest face above 1 becomes 1. Highest face gains the amount removed, +3 |
| 40 | Zero Transfer III | Lowest two faces above 0 become 0. Highest face gains the amount removed, +4 |
| 41 | One Transfer III | Lowest two faces above 1 become 1. Highest face gains the amount removed, +3 |
| 42 | Odd Concentrate | Each odd face except the highest −1. Highest face +2 per face reduced |
| 43 | Even Concentrate | Each even face above 0 except the highest −1. Highest face +2 per face reduced |
| 44 | Rise Concentrate | Each face above 1 except the highest −2. Highest face +3 per face reduced |
| 45 | Fall Concentrate | Each face above 1 except the lowest −2. Lowest face +3 per face reduced |
| 46 | Odd Shift | All odd faces +1, all even faces −1 |
| 47 | Even Shift | All even faces +1, all odd faces −1 |
| 48 | Rise Shift | Lowest three faces −1 each, highest three faces +2 each |
| 49 | Fall Shift | Highest three faces −1 each, lowest three faces +2 each |
| 50 | Precision Boost I | Chosen face +1 |
| 51 | Precision Boost II | Chosen face +2 |
| 52 | Precision Boost III | Chosen face +3 |
| 53 | Precision Boost IV | Chosen face +4 |
| 54 | Precision Gamble Boost | Chosen face +1 to +5 |
| 55 | All-Face Boost | All faces +1 |
| 56 | Ultra Precision Boost | Chosen face +6 |
| 57 | Highlander | If no two faces match, all faces +2 each |
| 58 | Flip Reading | All 6s become 9 |
| 59 | Sequence | If the total is 15 or more, faces become the smallest run of six consecutive integers whose sum is at least the current total |
| 60 | Extremize | Faces become 1, 1, 1, 1, 1 and (total −2). Available only if the total is 2 or more |
| 61 | Homogenize | All faces become the average (rounded up) |
| 62 | Bisect | The lowest three faces and the highest three faces each become their group's average (rounded up) |
| 63 | Reshuffle | Total +3, then all faces are redistributed randomly |
| 64 | Grand Reshuffle | Total +6, then all faces are redistributed randomly |

### 화면용 한국어 고침 (T64)

이름과 나머지 효과 문구는 위 표 그대로 쓴다. 아래 8개만 화면에서 뜻이 불분명해 고친다. 수치는 바뀌지 않는다.

| ID | 고친 한국어 효과 |
|---:|---|
| 36 | 0보다 큰 최솟값을 0으로 변경. 줄어든 만큼 +2를 더해 최댓값에 추가 |
| 37 | 1보다 큰 최솟값을 1로 변경. 줄어든 만큼 +1을 더해 최댓값에 추가 |
| 38 | 0보다 큰 최솟값을 0으로 변경. 줄어든 만큼 +4를 더해 최댓값에 추가 |
| 39 | 1보다 큰 최솟값을 1로 변경. 줄어든 만큼 +3을 더해 최댓값에 추가 |
| 40 | 0보다 큰 가장 낮은 두 면을 0으로 변경. 줄어든 합계 +4를 더해 최댓값에 추가 |
| 41 | 1보다 큰 가장 낮은 두 면을 1로 변경. 줄어든 합계 +3을 더해 최댓값에 추가 |
| 59 | 총합 15 이상일 때, 합이 기존 총합 이상인 가장 작은 연속 여섯 정수로 모든 눈을 변경 |
| 60 | 모든 눈을 1, 1, 1, 1, 1, (총합 −2)로 변경. 총합 2 이상일 때만 등장 |

