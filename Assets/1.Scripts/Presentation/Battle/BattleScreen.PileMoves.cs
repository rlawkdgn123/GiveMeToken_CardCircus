using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// T105-D-ART 손패 교체 연출(ART_BIBLE §6.3, A-006 PileMoves). 카드를 낼 때 코어가 준 불변 스냅샷 <see cref="BattleActionResult.PileMoves"/>를
    /// 기록된 순서대로만 보여 준다: 비용 → 남은 손패 버림(HandDiscarded) → [섞기(Reshuffled)] → 한 장씩 뽑기(Drawn) → 굴림·효과 → 낸 카드 버림(PlayedDiscarded).
    /// 더미 숫자는 이동 하나마다 그 이동의 DrawCountAfter·DiscardCountAfter로 바꾸고 시작 숫자는 DrawCountAtSubmit·DiscardCountAtSubmit이다.
    /// 최종 손패를 역추적하지 않는다(battle.Hand·DrawCount·DiscardPile은 연출이 끝난 뒤의 동기화에만 쓴다).
    /// 이 파일은 BattleScreen의 부분 클래스다(PlayCardSequence가 부르는 함수 모음).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float HandDiscardSeconds = 0.2f;   // 남은 손패가 버린 더미로 날아가는 시간(§6.3 0.2초)
        private const float HandDiscardStagger = 0.02f;  // 장마다 출발 간격(한 번에 날아가는 것처럼 보이되 숫자는 이동마다 바뀐다)
        private const float DrawGapSeconds = 0.08f;      // 뽑는 장 사이 간격(§6.3 장당 0.08초)
        private const float ShuffleSeconds = 0.3f;       // 섞기 한 장이 버린 더미에서 드로우 더미까지 가는 시간
        private const float ShuffleStagger = 0.05f;
        private const int ShuffleGhostMax = 6;           // 섞기 연출에 보이는 카드 뒷면 수(실제 장수는 숫자로만 보인다)
        private const float PlayedDiscardSeconds = 0.3f;
        private const float PaidAwaySeconds = 0.35f;
        private const float DrawStartLift = 0.8f;        // 뽑는 카드 시작 높이(세워 둔 카드의 아랫변이 테이블 위에 오도록)

        // 테이블에 눕힌 카드(더미 위 카드와 같은 자세). 앞면이 위를 본다.
        private static readonly Quaternion PileLying = Quaternion.Euler(90f, 0f, 0f);

        /// <summary>
        /// 비용을 낸 뒤, 낸 카드를 뺀 남은 손패를 PileMoves(HandDiscarded → Reshuffled → Drawn) 순서대로 바꾼다.
        /// 새 손패는 굴림·효과 동안 이미 보이되 누를 수 없다(sequenceBusy가 입력을 막는다). 이동 기록이 없으면 아무것도 하지 않는다.
        /// </summary>
        private IEnumerator PlayHandSwap(BattleActionResult result)
        {
            var moves = result.PileMoves;
            if (moves == null || moves.Count == 0) yield break;

            drawPile.SetCount(result.DrawCountAtSubmit);
            discardPile.SetCount(result.DiscardCountAtSubmit);

            var index = 0;
            var drawn = 0;
            while (index < moves.Count && moves[index].Kind != PileMoveKind.PlayedDiscarded)
            {
                var move = moves[index];
                if (move.Kind == PileMoveKind.HandDiscarded)
                {
                    // 연달아 기록된 HandDiscarded는 손패 순서대로 한꺼번에 날린다.
                    var group = new List<PileMove>();
                    while (index < moves.Count && moves[index].Kind == PileMoveKind.HandDiscarded) group.Add(moves[index++]);
                    yield return PlayHandDiscarded(group);
                    continue;
                }

                if (move.Kind == PileMoveKind.Reshuffled)
                {
                    yield return PlayReshuffle(move);
                }
                else if (move.Kind == PileMoveKind.Drawn)
                {
                    if (drawn > 0) yield return Pause(DrawGapSeconds);
                    PlayDrawn(move);
                    drawn++;
                }

                index++;
            }

            if (drawn > 0) yield return Pause(0.15f); // 마지막 카드가 손패 자리에 앉을 시간
            var battle = run.Battle;
            if (hand.Count == battle.Hand.Count) MarkSupported(battle);
        }

        // 손패에서 버리기로 결정된 복사본만 버린 더미로 날린다.
        // 화면 카드 모형과 코어 기록은 **카드 인스턴스(CardView.Card.InstanceId = 기록의 Card.InstanceId)**로 짝짓고, 날리는 순서는 기록 순서다.
        // 그 기록의 직후 장수(DrawCountAfter·DiscardCountAfter)는 짝이 된 모형이 닿을 때 그대로 쓴다. 기록에 없는 모형은 숫자 갱신 없이 날리기만 한다.
        private IEnumerator PlayHandDiscarded(IReadOnlyList<PileMove> group)
        {
            var views = new List<CardView>();
            // 보존된 복사본은 제자리에 둔다. 같은 카드 종류도 복사본마다 상태가 다르다.
            foreach (var move in group)
            {
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand.ViewAt(i).Card?.InstanceId != move.Card?.InstanceId) continue;
                    views.Add(hand.Detach(i, transform));
                    break;
                }
            }

            var flights = new List<Coroutine>();
            var launched = 0;
            foreach (var record in group)
            {
                var view = TakeViewFor(views, record);
                if (view == null) continue; // 화면에 그 카드 모형이 없다: 지어내지 않고 건너뛴다(숫자도 바꾸지 않는다)
                var move = record;
                flights.Add(StartCoroutine(FlyCard(view, discardPile.TopPoint, PileLying, 1f, HandDiscardSeconds,
                    launched++ * HandDiscardStagger, 0.3f, () => ApplyCounts(move))));
            }

            // 짝을 못 찾은 모형(코어 기록과 화면이 어긋난 경우)은 숫자 갱신 없이 날리기만 한다.
            foreach (var view in views)
            {
                flights.Add(StartCoroutine(FlyCard(view, discardPile.TopPoint, PileLying, 1f, HandDiscardSeconds,
                    launched++ * HandDiscardStagger, 0.3f, null)));
            }

            foreach (var flight in flights) yield return flight;
        }

        // 기록의 카드 인스턴스와 같은 카드 모형을 목록에서 꺼낸다(없으면 null).
        private static CardView TakeViewFor(List<CardView> views, PileMove record)
        {
            if (record.Card == null) return null;
            for (var i = 0; i < views.Count; i++)
            {
                if (views[i].Card != null && views[i].Card.InstanceId == record.Card.InstanceId)
                {
                    var view = views[i];
                    views.RemoveAt(i);
                    return view;
                }
            }

            return null;
        }
        // 버린 더미를 섞어 드로우 더미로 옮긴다: 카드 뒷면 몇 장이 버린 더미에서 드로우 더미로 차례로 날아간다.
        private IEnumerator PlayReshuffle(PileMove move)
        {
            var ghosts = Mathf.Clamp(move.Count, 1, ShuffleGhostMax);
            var from = discardPile.TopPoint;
            var to = drawPile.TopPoint;
            var flights = new List<Coroutine>();
            for (var i = 0; i < ghosts; i++)
                flights.Add(StartCoroutine(FlyGhostBack(from, to, i * ShuffleStagger, i)));
            foreach (var flight in flights) yield return flight;
            ApplyCounts(move);
        }

        // 드로우 더미 맨 위에서 한 장이 손패로 들어온다(손패가 한 장 늘어난 부채꼴 자리로 끌려온다).
        private void PlayDrawn(PileMove move)
        {
            // 뽑는 카드는 손패 부모를 따라 세워진 채 시작한다. 더미 맨 위(테이블 면)에 중심을 두면 카드 아랫부분이 테이블에 파묻혀
            // 잘려 보였다(캡처 hand-replace-t69). 카드 아랫변이 더미 맨 위에 오도록 세운 카드 높이의 절반(× cos pitch ≈ 0.75)보다 조금 더 올린다.
            var from = drawPile.TopPoint + Vector3.up * DrawStartLift;
            ApplyCounts(move);
            if (move.Card == null) return;
            hand.AddDrawn(new HandEntry(move.Card.Definition, move.Card), from, 1.1f, run.BaseCardFaceBonus);
        }

        /// <summary>
        /// 낸 카드를 제출 자리에서 버린 더미로 보낸다(PlayedDiscarded). 기록이 없으면(= 결제 사망) 날리지 않고 흐려지며 사라진다.
        /// 적을 죽였든 못 죽였든 같다(승리·반격은 그 뒤에 이어진다).
        /// </summary>
        private IEnumerator PlayPlayedDiscard(BattleActionResult result, CardView played)
        {
            if (played == null) yield break;
            PileMove? record = null;
            foreach (var move in result.PileMoves)
            {
                if (move.Kind == PileMoveKind.PlayedDiscarded || move.Kind == PileMoveKind.PlayedReturned) record = move;
            }

            if (record == null)
            {
                yield return PlayPaidAway(played);
                yield break;
            }

            var destination = record.Value.Kind == PileMoveKind.PlayedReturned ? drawPile.TopPoint : discardPile.TopPoint;
            yield return FlyCard(played, destination, PileLying, 1f, PlayedDiscardSeconds, 0f, 0.4f,
                () => ApplyCounts(record));
        }

        /// <summary>결제 사망: 낸 카드는 제출 자리에서 어둠으로 흐려지며 사라진다(버린 더미로 날아가지 않는다, §6.3).</summary>
        private IEnumerator PlayPaidAway(CardView played)
        {
            if (played == null) yield break;
            var veil = ModelMesh.Part(played.transform, "PaidAwayVeil", MaterialLibrary.Unlit(ArtPalette.Void, null, true),
                m => m.Panel(0.05f, 0f));
            veil.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            veil.transform.localScale = new Vector3(CardView.Width + 0.1f, CardView.Height + 0.1f, 1f);
            var renderer = veil.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            yield return Tween.Run(PaidAwaySeconds * Pace, Ease.OutCubic, t =>
            {
                if (renderer == null) return;
                var color = (Color)ArtPalette.Void;
                color.a = t;
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            });
            Destroy(played.gameObject);
        }

        // 이동 하나가 끝났을 때 두 더미 숫자를 그 이동 직후 값(코어 값 그대로)으로 바꾼다.
        private void ApplyCounts(PileMove? move)
        {
            if (move == null) return;
            drawPile.SetCount(move.Value.DrawCountAfter);
            discardPile.SetCount(move.Value.DiscardCountAfter);
        }

        /// <summary>
        /// 카드 한 장을 지금 월드 자세에서 (위치·회전·크기)로 날린다. 카드는 임시 운반 오브젝트(carrier)에 얹어 그 운반체를 움직이므로
        /// 카드 자신의 손패 로컬 따라가기(CardView.Update)와 겹치지 않는다. 도착하면 landed를 부르고 카드를 지운다. lift = 날아가는 동안 위로 솟는 높이.
        /// </summary>
        private IEnumerator FlyCard(CardView card, Vector3 toPosition, Quaternion toRotation, float toScale, float seconds,
            float delay, float lift, Action landed)
        {
            if (card == null) yield break;
            var carrier = new GameObject("CardFlight").transform;
            carrier.SetParent(transform, false);
            carrier.SetPositionAndRotation(card.transform.position, card.transform.rotation);
            var fromScale = card.transform.lossyScale.x;
            carrier.localScale = Vector3.one * fromScale;
            card.transform.SetParent(carrier, true);
            card.ApplyImmediate(Vector3.zero, 0f, 1f);

            if (delay > 0f) yield return Pause(delay);
            var fromPosition = carrier.position;
            var fromRotation = carrier.rotation;
            yield return Tween.Run(seconds * Pace, Ease.OutCubic, t =>
            {
                if (carrier == null) return;
                carrier.position = Vector3.LerpUnclamped(fromPosition, toPosition, t) + Vector3.up * (lift * Mathf.Sin(t * Mathf.PI));
                carrier.rotation = Quaternion.Slerp(fromRotation, toRotation, t);
                carrier.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            });

            landed?.Invoke();
            if (carrier != null) Destroy(carrier.gameObject);
        }

        // 섞기용 카드 뒷면 한 장: 눕힌 채 from → to로 약간 비껴 날아가고 도착하면 사라진다.
        private IEnumerator FlyGhostBack(Vector3 from, Vector3 to, float delay, int order)
        {
            var carrier = new GameObject("ShuffleGhost").transform;
            carrier.SetParent(transform, false);
            carrier.position = from;
            var slot = ArtResolver.CreateSlot(carrier, ArtSlotKeys.CardBackBattle, catalog);
            slot.transform.localRotation = PileLying;
            slot.transform.localScale = new Vector3(CardView.Width, CardView.Height, 1f);
            slot.gameObject.SetActive(false);

            if (delay > 0f) yield return Pause(delay);
            slot.gameObject.SetActive(true);
            var yaw = (order % 3 - 1) * 9f; // 장마다 조금씩 다른 각으로 섞이는 느낌
            yield return Tween.Run(ShuffleSeconds * Pace, Ease.OutCubic, t =>
            {
                if (carrier == null) return;
                carrier.position = Vector3.LerpUnclamped(from, to, t) + Vector3.up * (0.5f * Mathf.Sin(t * Mathf.PI));
                carrier.rotation = Quaternion.Euler(0f, yaw * Mathf.Sin(t * Mathf.PI), 0f);
            });

            if (carrier != null) Destroy(carrier.gameObject);
        }
    }
}
