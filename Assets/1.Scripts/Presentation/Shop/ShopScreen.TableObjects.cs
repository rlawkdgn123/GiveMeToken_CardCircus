using System.Collections;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 테이블 위의 누를 수 있는 사물(ART_BIBLE §6.6 「사물과 정보판」): 주사위 리롤 레버, 카드 리롤 파쇄기, 카드 제거 파쇄기,
    /// 쌓인 덱, 나가기 이정표. 모두 테이블에 놓인 모형이고 이름은 앞의 명판(TableNameplate)에, 비용은 명판 오른쪽 동전에 적는다.
    /// 상태를 보여 주기만 하는 체력·미리보기 띠는 이 파일에 두지 않는다.
    /// </summary>
    public sealed partial class ShopScreen
    {
        /// <summary>명판 오른쪽의 비용 동전. 치명 결제면 Blood 링과 경고 아이콘을 켠다.</summary>
        private sealed class PriceCoin
        {
            public GameObject Root;
            public BigNumberText Text;
            public GameObject Fatal;

            public void Show(BigInteger? cost, bool fatal)
            {
                Root.SetActive(cost.HasValue);
                Fatal.SetActive(fatal);
                if (cost.HasValue) Text.Show(cost.Value, 3.8f, fatal ? ArtPalette.Blood : ArtPalette.Ink);
            }
        }

        private PriceCoin leverCoin;
        private TableNameplate leverPlate;
        private ShredderView cardReroll;
        private TableNameplate cardRerollPlate;
        private PriceCoin cardRerollCoin;
        private ShredderView removal;
        private TableNameplate removalPlate;
        private PriceCoin removalCoin;
        private DeckStackView deckStack;
        private TableNameplate deckPlate;
        private TableNameplate exitPlate;

        private static string DiceRerollName => $"{ShopStrings.DiceRow} {ShopStrings.Reroll}";
        private static string CardRerollName => $"{ShopStrings.CardRow} {ShopStrings.Reroll} [R]";

        private TableNameplate Plate(string name, Vector3 foot, string text, bool coin) =>
            TableNameplate.Create(transform, name, foot, ShopLayout.StandLean, ShopLayout.NameplateSize, text,
                coin ? ShopLayout.NameplateCoin : 0f);

        private PriceCoin AddCoin(TableNameplate plate)
        {
            var size = plate.Size;
            var root = Empty(plate.transform, "Price", new Vector3(size.x * 0.5f - 0.27f, size.y * 0.5f, -0.05f));
            var ring = Empty(root, "Fatal");
            PrimitiveFactory.Cylinder(ring, "FatalRing", 0.58f, 0.08f, MaterialLibrary.Unlit(ArtPalette.Blood), new Vector3(0f, 0f, 0.014f))
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddWarningIcon(ring, new Vector2(0f, 0.42f), 0.3f);
            ring.gameObject.SetActive(false);
            var coin = ArtResolver.CreateSlot(root, ArtSlotKeys.ShopPriceTag, catalog);
            coin.transform.localScale = new Vector3(0.52f, 0.52f, 1f);
            var text = Label(root, "Cost", "-", 0.26f, ArtPalette.Ink, Vector2.zero, -0.06f);
            return new PriceCoin { Root = root.gameObject, Text = text.gameObject.AddComponent<BigNumberText>(), Fatal = ring.gameObject };
        }

        /// <summary>주사위 리롤 레버: 왼쪽 개조 진열판 옆. 당기면 개조 상품이 바뀐다.</summary>
        private void BuildLever()
        {
            var root = Empty(transform, "Lever", ShopLayout.LeverFoot);
            root.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var slot = ArtResolver.CreateSlot(root, ArtSlotKeys.ShopRerollLever, catalog, new Vector3(0f, 0.95f, 0f));
            slot.transform.localScale = Vector3.one * 1.7f;
            leverSlot = slot.transform;
            leverArm = slot.transform.Find("RerollLever/" + ShopPlaceholderArt.ArmName);

            leverPlate = Plate("LeverPlate", ShopLayout.LeverPlateFoot, DiceRerollName, true);
            leverCoin = AddCoin(leverPlate);

            leverHotspot = Hit(root, "LeverHit", new Vector2(1.5f, 2.3f), new Vector2(0f, 0.9f));
            leverHotspot.Click = () => OnLeverClicked(false);
            leverHotspot.Hover = on =>
            {
                leverPlate.SetHighlighted(on);
                HintFor(on, DiceRerollName, UiText.Get("shop.reroll.dice.hint", "레버를 당기면 진열된 주사위 개조가 모두 바뀝니다"));
                if (mode == Mode.Browse) ShowFatalHint(on ? vm.RerollFatal : null);
            };
        }

        /// <summary>카드 리롤 파쇄기: 진열된 카드를 갈아 넣고 새 카드를 꺼낸다(R 키도 같다).</summary>
        private void BuildCardReroll()
        {
            cardReroll = ShredderView.Create(transform, "CardReroll", ArtSlotKeys.ShopRerollShredder, catalog, ShopLayout.CardRerollFoot);
            cardRerollPlate = Plate("CardRerollPlate", ShopLayout.CardRerollFoot + ShopLayout.ShredderPlateOffset, CardRerollName, true);
            cardRerollCoin = AddCoin(cardRerollPlate);
            cardRerollHotspot = cardReroll.Hotspot;
            cardRerollHotspot.Click = () => OnLeverClicked(false, true);
            cardRerollHotspot.Hover = on =>
            {
                cardReroll.SetHovered(on);
                cardRerollPlate.SetHighlighted(on);
                HintFor(on, $"{ShopStrings.CardRow} {ShopStrings.Reroll}",
                    UiText.Get("shop.reroll.card.hint", "진열된 카드를 모두 갈아 넣고 새 카드로 바꿉니다"));
                if (mode == Mode.Browse) ShowFatalHint(on ? vm.CardRerollFatal : null);
            };
        }

        /// <summary>
        /// 카드 제거 파쇄기(고정 1대, T76): 내 덱의 카드 한 장을 없앤다. 가격·가능 여부·이유는 Core 견적(vm.Removal) 그대로.
        /// 지금 쓸 수 없으면 꽂힌 카드가 빠져 있고, 이유는 올리거나 누르면 보인다.
        /// </summary>
        private void BuildRemoval()
        {
            removal = ShredderView.Create(transform, "CardRemoval", ArtSlotKeys.ShopRemoveShredder, catalog, ShopLayout.RemoveFoot);
            removalPlate = Plate("CardRemovalPlate", ShopLayout.RemoveFoot + ShopLayout.ShredderPlateOffset, ShopStrings.RemoveName, true);
            removalCoin = AddCoin(removalPlate);
            removeHotspot = removal.Hotspot;
            removeHotspot.Click = OnRemoveClicked;
            removeHotspot.Hover = on =>
            {
                removal.SetHovered(on);
                removalPlate.SetHighlighted(on);
                var quote = vm.Removal;
                if (quote == null) return;
                HintFor(on, ShopStrings.RemoveName, quote.IsAvailable ? ShopStrings.RemoveEffect : RemovalReason(quote.Block));
                if (mode == Mode.Browse) ShowFatalHint(on && quote.IsAvailable && quote.WouldBeFatal ? quote.Fatal : null);
            };
        }

        /// <summary>덱 보기: 쌓인 내 덱. 누르면 공용 카드 목록을 보기 전용으로 연다.</summary>
        private void BuildDeck()
        {
            deckStack = DeckStackView.Create(transform, catalog, ShopLayout.DeckFoot);
            deckPlate = Plate("DeckPlate", ShopLayout.DeckFoot + ShopLayout.DeckPlateOffset, ShopStrings.DeckView, false);
            deckStack.Hotspot.Click = OnDeckClicked;
            deckStack.Hotspot.Hover = on =>
            {
                deckStack.SetHovered(on);
                deckPlate.SetHighlighted(on);
                HintFor(on, ShopStrings.DeckTitle(vm.Deck.Count), UiText.Get("shop.deck.hint", "누르면 지금 가진 카드를 모두 봅니다"));
            };
        }

        /// <summary>나가기: 테이블 앞 오른쪽에 세운 화살표 판자 이정표(받침 + 기둥 + 화살표 판).</summary>
        private void BuildExit()
        {
            var root = Empty(transform, "Exit", ShopLayout.ExitFoot);
            const float post = 0.5f;
            PrimitiveFactory.Cylinder(root, "Foot", 0.5f, 0.08f, MaterialLibrary.Lit(ArtPalette.Mustard, 0.4f), new Vector3(0f, 0.04f, 0.12f));
            PrimitiveFactory.Cylinder(root, "Post", 0.13f, post + 0.2f, MaterialLibrary.Lit(ArtPalette.Rail, 0.25f),
                new Vector3(0f, (post + 0.2f) * 0.5f, 0.12f));
            var sign = Empty(root, "Sign", new Vector3(0f, post, 0f));
            sign.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var size = ShopLayout.ExitSignSize;
            var center = new Vector2(0f, size.y * 0.5f);
            var slot = ArtResolver.CreateSlot(sign, ArtSlotKeys.ShopExitSign, catalog, new Vector3(center.x, center.y, 0f));
            slot.transform.localScale = new Vector3(size.x, size.y, 1f);
            var text = Label(sign, "ExitText", ShopStrings.Exit, 0.27f, ArtPalette.Bone, new Vector2(-0.12f, center.y), -0.03f);
            FitText(text, new Vector2(size.x * 0.66f, size.y * 0.8f), 1f, 2.7f, false);

            exitHotspot = Hit(sign, "ExitHit", size, center);
            exitHotspot.Click = OnExitClicked;
            exitHotspot.Hover = on =>
            {
                text.color = on ? (Color)ArtPalette.Candle : ArtPalette.Bone;
                sign.localScale = Vector3.one * (on ? 1.05f : 1f);
            };
        }

        /// <summary>사물에 올렸을 때 아래 정보 띠에 이름과 한 줄 설명을 보인다(상품 미리보기와 같은 자리).</summary>
        private void HintFor(bool on, string title, string line)
        {
            if (mode != Mode.Browse) return;
            ShowPreviewHint();
            if (!on) return;
            previewPanel.gameObject.SetActive(true);
            Label(previewRoot, "ObjectTitle", title, 0.3f, ArtPalette.Bone, ShopLayout.PreviewCenter + new Vector2(0f, 0.2f), -0.02f);
            var text = Label(previewRoot, "ObjectLine", line, 0.2f, ArtPalette.BoneDim, ShopLayout.PreviewCenter + new Vector2(0f, -0.3f), -0.02f);
            FitText(text, new Vector2(ShopLayout.PreviewSize.x * 0.92f, 0.4f), 1f, 2f, false);
        }

        private void RefreshTableObjects()
        {
            leverCoin.Show(vm.NextRerollCost, vm.RerollWouldBeFatal);

            var canRerollCards = vm.NextCardRerollCost.HasValue;
            cardReroll.gameObject.SetActive(canRerollCards);
            cardRerollPlate.gameObject.SetActive(canRerollCards);
            cardReroll.SetLoaded(canRerollCards ? 3 : 0);
            cardRerollCoin.Show(vm.NextCardRerollCost, vm.CardRerollFatal?.WouldBeFatal == true);

            var quote = vm.Removal;
            removal.gameObject.SetActive(quote != null);
            removalPlate.gameObject.SetActive(quote != null);
            if (quote != null)
            {
                removal.SetLoaded(quote.IsAvailable ? 1 : 0);
                removalPlate.SetEnabled(quote.IsAvailable);
                removalCoin.Show(quote.Price, quote.IsAvailable && quote.WouldBeFatal);
            }

            deckStack.SetCount(vm.Deck.Count);
            deckPlate.SetText($"{ShopStrings.DeckView} · {BigNumberFormat.ToText(vm.Deck.Count)}");
        }

        /// <summary>카드 리롤 연출: 진열된 카드를 모두 갈아 넣은 뒤 새 상품을 튀어나오게 한다. 결제는 이미 끝났다.</summary>
        private IEnumerator CardRerollSequence()
        {
            SetItemsInteractable(false);
            ShowPreviewHint();
            ShowFatalHint(null);
            healthMeter.Show(capture().Health);
            var cards = new List<Transform>();
            for (var i = itemViews.Count - 1; i >= 0; i--)
            {
                var view = itemViews[i];
                if (view.Item.Kind != ShopItemKind.Card || view.Item.IsSold) continue;
                itemViews.RemoveAt(i); // 호버 연출이 자리를 되돌리지 않게 뺀다
                if (view.Border != null) view.Border.SetActive(false);
                if (view.Hotspot != null) view.Hotspot.gameObject.SetActive(false);
                var price = view.Root.Find("Price");
                if (price != null) price.gameObject.SetActive(false);
                cards.Insert(0, view.Root);
            }

            yield return cardReroll.Shred(cards, ShopLayout.CardWidth);
            Refresh(false);
            if (!vm.IsOpen)
            {
                StartCoroutine(DeathSequence());
                yield break;
            }

            SetItemsInteractable(true);
            var order = 0;
            foreach (var view in itemViews)
            {
                if (view.Item.Kind != ShopItemKind.Card) continue;
                view.Pop = 0f;
                StartCoroutine(PopIn(view, order++ * 0.05f));
            }

            ShowToast($"{ShopStrings.CardRow} {ShopStrings.Rerolled}");
        }

        /// <summary>카드 제거 연출: 고른 카드가 덱 더미에서 떠올라 파쇄기로 들어간다. 결제·제거는 이미 끝났다.</summary>
        private IEnumerator RemoveSequence(CardDefinition card)
        {
            SetItemsInteractable(false);
            ShowPreviewHint();
            ShowFatalHint(null);
            var after = capture();
            healthMeter.Show(after.Health);
            deckStack.SetCount(after.Deck.Count);

            var carrier = Empty(transform, "RemovedCard", deckStack.TopPoint - Vector3.forward * (DeckStackView.CardHeight * 0.5f));
            carrier.localScale = Vector3.one * (DeckStackView.CardWidth / ShopLayout.CardWidth);
            var stand = Empty(carrier, "Stand");
            stand.localRotation = Quaternion.Euler(90f, 0f, 0f);
            BuildCardFace(Empty(stand, "Face", new Vector3(0f, ShopLayout.CardHeight * 0.5f, 0f)), card, ShopLayout.CardWidth);
            yield return removal.Shred(new[] { carrier }, ShopLayout.CardWidth);
            Destroy(carrier.gameObject);

            mode = Mode.Browse;
            Refresh(false);
            if (!vm.IsOpen)
            {
                StartCoroutine(DeathSequence());
                yield break;
            }

            SetItemsInteractable(true);
            ShowToast(ShopStrings.Removed);
        }
    }
}
