using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The string keys that code names directly, and the placeholders code passes for each key it
    /// formats. Keys built from data (<c>unit.&lt;id&gt;</c>, <c>error.&lt;CODE&gt;</c>, news ids,
    /// <c>calendar.*</c>) are not listed here; StringTableTests checks them against the engine.
    /// Every task that names a key in code or adds a Format call adds its entries here.
    /// </summary>
    public static class StringKeys
    {
        public const string ErrorUnknown = "error.unknown";
        public const string Date = "ui.date";
        public const string LevelBasement = "ui.levelBasement";
        public const string LevelCathedral = "ui.levelCathedral";
        public const string StressScore = "window.stressScore";
        public const string WindowTooSmall = "ui.windowTooSmall";

        // Named by the UI gallery (Dev/UiGallery), which shows each control with a text of the game.
        public const string Accept = "ui.accept";
        public const string Apply = "ui.apply";
        public const string Cancel = "ui.cancel";
        public const string Discard = "ui.discard";
        public const string See = "ui.see";
        public const string ShaftDemolish = "ui.shaftDemolish";
        public const string ShaftRemoveCar = "ui.shaftRemoveCar";
        public const string MainLobby = "ui.mainLobby";
        public const string SkyLobby = "ui.skyLobby";
        public const string ShaftAllStops = "ui.shaftAllStops";
        public const string ShaftTabRoute = "ui.shaftTabRoute";
        public const string ShaftTabCars = "ui.shaftTabCars";
        public const string ShaftTabSchedule = "ui.shaftTabSchedule";
        public const string ElevatorWeekdays = "window.elevator.weekdays";
        public const string ElevatorWeekend = "window.elevator.weekend";
        public const string ListedRent = "window.unit.listedRent";
        public const string ListedSale = "window.unit.listedSale";
        public const string PriceHigh = "value.price.high";
        public const string PriceNormal = "value.price.normal";
        public const string PriceLow = "value.price.low";
        public const string PriceMinimum = "value.price.minimum";
        public const string WindowMap = "ui.windowMap";
        public const string WindowFinance = "ui.windowFinance";
        public const string WindowGoals = "ui.windowGoals";
        public const string GameNameTop = "ui.gameNameTop";
        public const string GameNameBottom = "ui.gameNameBottom";
        public const string NewsTag = "ui.newsTag";
        public const string GoneFromTower = "ui.goneFromTower";
        public const string CategoryStructure = "category.structure";
        public const string CategoryTransport = "category.transport";
        public const string CategoryOfficesAndHousing = "category.offices-and-housing";
        public const string CategoryHotel = "category.hotel";
        public const string CategoryCommerce = "category.commerce-and-entertainment";
        public const string CategoryServices = "category.services";

        // Named by the gallery's sample window and its three dialogs (Task 5).
        public const string UnitOffice = "unit.office";
        public const string LevelFloor = "ui.levelFloor";
        public const string BombTitle = "dialog.bomb.title";
        public const string BombBodyUnpriced = "dialog.bomb.bodyUnpriced";
        public const string BombPayUnpriced = "dialog.bomb.payUnpriced";
        public const string BombRefuse = "dialog.bomb.refuse";
        public const string DeadlineToday = "dialog.deadlineToday";
        public const string WelcomeTitle = "dialog.welcome.title";
        public const string WelcomeBody = "dialog.welcome.body";
        public const string NewTowerTitle = "dialog.newTower.title";
        public const string NewTowerBody = "dialog.newTower.body";
        public const string NewTowerConfirm = "dialog.newTower.confirm";

        // Named by the top bar and the Menú (Task 8).
        public const string Menu = "ui.menu";
        public const string Population = "ui.population";
        public const string TowerRank = "ui.towerRank";
        public const string SaveFailing = "game.saveFailing";
        public const string Offline = "status.offline";
        public const string WindowFollowed = "ui.windowFollowed";
        public const string WindowNotices = "ui.windowNotices";
        public const string WindowMusic = "ui.windowMusic";

        // Named by the speed row and the skip-ahead list (Task 9).
        public const string SpeedLabel = "ui.speed.label";
        public const string SpeedPause = "ui.speed.pause";
        public const string SkipTitle = "ui.skip.title";
        public const string SkipCancel = "ui.skip.cancel";
        public const string SkipMorning = "ui.skip.morning";
        public const string SkipMonday = "ui.skip.monday";
        public const string SkipEvent = "ui.skip.event";

        // Named by the toolbar model and the build bar (Task 11).
        public const string Size = "ui.size";
        public const string SizeOrList = "ui.sizeOrList";
        public const string SizeShaft = "ui.sizeShaft";
        public const string SizeShaftExpress = "ui.sizeShaftExpress";
        public const string SizeTransport = "ui.sizeTransport";
        public const string PricePerCell = "ui.pricePerCell";
        public const string PriceShaft = "ui.priceShaft";
        public const string LockedStars = "ui.lockedStars";
        public const string DetailSize = "ui.detailSize";
        public const string DetailPrice = "ui.detailPrice";
        public const string LobbyHeight = "ui.lobbyHeight";
        public const string LobbyHeightLocked = "ui.lobbyHeightLocked";
        public const string MainLobbyWarning = "ui.mainLobbyWarning";
        public const string ZoomIn = "ui.zoomIn";
        public const string ZoomOut = "ui.zoomOut";

        // Named by the cost label next to the build ghost (Task 14).
        public const string ShaftSpanCost = "ui.shaftSpanCost";

        // Named by the Topadora's confirm dialogs (Task 15). The titles and bodies are
        // dialog.<id>.title and dialog.<id>.body of each ConfirmDialogs id.
        public const string Demolish = "dialog.demolish";
        public const string DemolishRentedConfirm = "dialog.demolishRented.confirm";
        public const string DemolishRentedKeep = "dialog.demolishRented.keep";
        public const string BuyBackCondoConfirm = "dialog.buyBackCondo.confirm";
        public const string BuyBackCondoTitle = "dialog.buyBackCondo.title";
        public const string BuyBackCondoBody = "dialog.buyBackCondo.body";
        public const string BuyBackCondosTitle = "dialog.buyBackCondos.title";
        public const string BuyBackCondosBody = "dialog.buyBackCondos.body";
        public const string DemolishExpensiveTitle = "dialog.demolishExpensive.title";
        public const string DemolishExpensiveBody = "dialog.demolishExpensive.body";
        public const string DemolishShaftTitle = "dialog.demolishShaft.title";
        public const string DemolishShaftBody = "dialog.demolishShaft.body";
        public const string DemolishUnitsTitle = "dialog.demolishUnits.title";
        public const string DemolishUnitsBody = "dialog.demolishUnits.body";
        public const string DemolishRentedTitle = "dialog.demolishRented.title";
        public const string DemolishRentedBody = "dialog.demolishRented.body";
        public const string DemolishRentedUnitsTitle = "dialog.demolishRentedUnits.title";
        public const string DemolishRentedUnitsBody = "dialog.demolishRentedUnits.body";
        public const string DemolishLastCarTitle = "dialog.demolishLastCar.title";
        public const string DemolishLastCarBody = "dialog.demolishLastCar.body";

        /// <summary>For each key code formats, the placeholder names it passes (or reads, for <see cref="Date"/>).</summary>
        public static readonly IReadOnlyDictionary<string, string[]> Params = new Dictionary<string, string[]>
        {
            [Date] = new[] { "weekday", "day", "month", "year" },
            [LevelBasement] = new[] { "n" },
            [StressScore] = new[] { "n" },
            [LevelFloor] = new[] { "n" },
            [DeadlineToday] = new[] { "time" },
            [Population] = new[] { "n" },
            [Size] = new[] { "w", "h" },
            [SizeOrList] = new[] { "list", "last" },
            [SizeShaft] = new[] { "w" },
            [PricePerCell] = new[] { "price" },
            [PriceShaft] = new[] { "total", "car" },
            [LockedStars] = new[] { "n" },
            [ShaftSpanCost] = new[] { "n", "price" },
            [BuyBackCondoConfirm] = new[] { "price" },
            [BuyBackCondosBody] = new[] { "count" },
            [DemolishExpensiveTitle] = new[] { "typeName" },
            [DemolishExpensiveBody] = new[] { "typeName", "price" },
            [DemolishShaftBody] = new[] { "price" },
            [DemolishUnitsBody] = new[] { "count", "price" },
            [DemolishRentedTitle] = new[] { "typeName" },
            [DemolishRentedBody] = new[] { "indemnity" },
            [DemolishRentedUnitsBody] = new[] { "count", "indemnity" },
            [DemolishLastCarBody] = new[] { "price" },
        };
    }
}
