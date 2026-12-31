using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 그림 슬롯 키 목록(ART_BIBLE §8, A-1 합의). 점 표기, 각 구간 PascalCase, 대소문자 구분.
    /// 새 슬롯은 여기에 상수를 추가하고 ART_BIBLE §8 표도 같이 고친다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ArtSlotKeys
    {
        // 8.1 테이블·배경
        public const string TableCloth = "Table.Cloth";
        public const string TableRail = "Table.Rail";
        public const string TableCorner = "Table.Corner";
        public const string BackdropTent = "Backdrop.Tent";
        public const string BackdropFlag = "Backdrop.Flag";
        public const string FrameVignette = "Frame.Vignette";

        // 8.2 카드
        public const string CardBackNode = "Card.Back.Node";
        public const string CardFaceNode = "Card.Face.Node";
        public const string CardIconNodeType = "Card.Icon.NodeType";
        public const string CardFaceBattle = "Card.Face.Battle";
        public const string CardArt = "Card.Art";
        public const string CardCost = "Card.Cost";
        public const string CardBackBattle = "Card.Back.Battle";
        public const string CardFaceChapter = "Card.Face.Chapter";
        public const string CardBasePlusMark = "Card.BasePlusMark";

        // 8.3 주사위
        public const string DiceBody = "Dice.Body";
        public const string DiceFace = "Dice.Face";
        public const string DiceWell = "Dice.Well";
        public const string DiceStrip6 = "Dice.Strip6";

        // 8.4 적
        public const string EnemyStandee = "Enemy.Standee";
        public const string EnemyBase = "Enemy.Base";
        public const string EnemyShadow = "Enemy.Shadow";
        public const string EnemyNameTag = "Enemy.NameTag";
        public const string EnemyInfoBoard = "Enemy.InfoBoard";
        public const string EnemyPhaseMark = "Enemy.PhaseMark";
        public const string EnemyPhaseBanner = "Enemy.PhaseBanner";

        // 8.5 테이블 사물·상점
        public const string TablePassObject = "Table.PassObject";
        public const string TableDeckDraw = "Table.DeckDraw";
        public const string TableDeckDiscard = "Table.DeckDiscard";
        public const string TableHealthMeter = "Table.HealthMeter";
        public const string TableRerollStack = "Table.RerollStack";
        public const string TableGoalBoard = "Table.GoalBoard";
        public const string ShopCanopy = "Shop.Canopy";
        public const string ShopShelf = "Shop.Shelf";
        public const string ShopItemCard = "Shop.ItemCard";
        public const string ShopCardItem = "Shop.CardItem";
        public const string ShopRowSign = "Shop.RowSign";
        public const string ShopPriceTag = "Shop.PriceTag";
        public const string ShopGradeMark = "Shop.GradeMark";
        public const string ShopRerollLever = "Shop.RerollLever";
        public const string ShopExitSign = "Shop.ExitSign";
        public const string ShopRerollShredder = "Shop.RerollShredder";
        public const string ShopRemoveShredder = "Shop.RemoveShredder";

        // 8.6 이벤트·보상
        public const string EventScroll = "Event.Scroll";
        public const string EventOptionCard = "Event.OptionCard";
        public const string EventRewardIcon = "Event.RewardIcon";
        public const string RewardBanner = "Reward.Banner";
        public const string RewardInnovation = "Reward.Innovation";
        public const string RewardInnovationBadge = "Reward.InnovationBadge";

        // 8.7 UI 공통
        public const string UiPanel = "Ui.Panel";
        public const string UiButton = "Ui.Button";
        public const string UiIconHealth = "Ui.Icon.Health";
        public const string UiArrowUp = "Ui.Arrow.Up";
        public const string UiArrowDown = "Ui.Arrow.Down";
        public const string UiIconWarning = "Ui.Icon.Warning";
        public const string UiWarningConfirm = "Ui.Warning.Confirm";
        public const string UiTitle = "Ui.Title";
        public const string UiFontBase = "Ui.Font.Base";
        public const string UiFontDisplay = "Ui.Font.Display";

        public static readonly IReadOnlyList<string> All = new[]
        {
            TableCloth, TableRail, TableCorner, BackdropTent, BackdropFlag, FrameVignette,
            CardBackNode, CardFaceNode, CardIconNodeType, CardFaceBattle, CardArt, CardCost, CardBackBattle,
            CardFaceChapter, CardBasePlusMark,
            DiceBody, DiceFace, DiceWell, DiceStrip6,
            EnemyStandee, EnemyBase, EnemyShadow, EnemyNameTag, EnemyInfoBoard, EnemyPhaseMark, EnemyPhaseBanner,
            TablePassObject, TableDeckDraw, TableDeckDiscard, TableHealthMeter, TableRerollStack, TableGoalBoard,
            ShopCanopy, ShopShelf, ShopItemCard, ShopCardItem, ShopRowSign, ShopPriceTag, ShopGradeMark,
            ShopRerollLever, ShopExitSign, ShopRerollShredder, ShopRemoveShredder,
            EventScroll, EventOptionCard, EventRewardIcon, RewardBanner, RewardInnovation, RewardInnovationBadge,
            UiPanel, UiButton, UiIconHealth, UiArrowUp, UiArrowDown, UiIconWarning, UiWarningConfirm, UiTitle, UiFontBase, UiFontDisplay
        };

        public static bool IsKnown(string key)
        {
            foreach (var known in All)
            {
                if (known == key) return true;
            }

            return false;
        }
    }
}
