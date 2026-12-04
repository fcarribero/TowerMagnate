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

        // Named by the unit window, the fixed unit panel and the rename window (Task 16).
        public const string UnitTitle = "window.unit.title";
        public const string UnitSubtitle = "window.unit.subtitle";
        public const string UnitRename = "window.unit.rename";
        public const string UnitName = "window.unit.name";
        public const string RenameTitle = "dialog.rename.title";
        public const string HoverLobby = "unit.lobby";
        public const string HoverFloor = "unit.floor";
        public const string HoverRuins = "ui.ruins";
        public const string UnitStatus = "window.unit.status";
        public const string UnitEvaluation = "window.unit.evaluation";
        public const string UnitNextPayment = "window.unit.nextPayment";
        public const string UnitWeeklyRent = "window.unit.weeklyRent";
        public const string UnitWeekdayTime = "window.unit.weekdayTime";
        public const string UnitAppraisalCondo = "window.unit.appraisalCondo";
        public const string UnitAppraisalMark = "window.unit.appraisalMark";
        public const string UnitFilm = "window.unit.film";
        public const string UnitFilmAge = "window.unit.filmAge";
        public const string UnitDirtyRooms = "window.unit.dirtyRooms";
        public const string UnitResultToday = "window.unit.resultToday";
        public const string UnitHours = "window.unit.hours";
        public const string UnitHoursValue = "window.unit.hoursValue";
        public const string UnitHoursSlider = "window.unit.hoursSlider";
        public const string UnitHoursOpen = "window.unit.hoursOpen";
        public const string UnitHoursClose = "window.unit.hoursClose";
        public const string UnitEnabled = "window.unit.enabled";
        public const string UnitEnabledFromTomorrow = "window.unit.enabledFromTomorrow";
        public const string UnitParkingUsedBy = "window.unit.parkingUsedBy";
        public const string UnitPricePerWeek = "window.unit.pricePerWeek";
        public const string UnitPricePerNight = "window.unit.pricePerNight";
        public const string UnitPricePerHour = "window.unit.pricePerHour";
        public const string UnitSalePrice = "window.unit.salePrice";
        public const string UnitPriceSlider = "window.unit.priceSlider";
        public const string UnitPriceInput = "window.unit.priceInput";
        public const string UnitSitePriority = "window.unit.sitePriority";
        public const string UnitUpgrades = "window.unit.upgrades";
        public const string UnitUpgradeBuy = "window.unit.upgradeBuy";
        public const string UnitUpgradeMax = "window.unit.upgradeMax";
        public const string UnitChangeFilm = "window.unit.changeFilm";
        public const string UnitBuyBack = "window.unit.buyBack";
        public const string UnitChartTitle = "window.unit.chartTitle";
        public const string UnitChartToday = "window.unit.chartToday";
        public const string UnitChartAverage = "window.unit.chartAverage";
        public const string UnitChartTipToday = "window.unit.chartTipToday";
        public const string UnitChartTipAverage = "window.unit.chartTipAverage";
        public const string ChartMax = "ui.chartMax";
        public const string ChangeFilmTitle = "dialog.changeFilm.title";
        public const string ChangeFilmBody = "dialog.changeFilm.body";
        public const string ChangeFilmConfirm = "dialog.changeFilm.confirm";
        public const string BuyBackUnitTitle = "dialog.buyBackUnit.title";
        public const string BuyBackUnitBody = "dialog.buyBackUnit.body";
        public const string ConstructionInProgress = "value.construction.inProgress";
        public const string ServiceActive = "value.service.active";
        public const string ServiceCrew = "value.service.crew";
        public const string ServiceCalm = "value.service.calm";
        public const string ServiceQuiet = "value.service.quiet";
        public const string ServiceSynergy = "value.service.synergy";
        public const string ServiceReputation = "value.service.reputation";
        public const string ServiceRampConnected = "value.service.rampConnected";
        public const string ServiceRampCut = "value.service.rampCut";
        public const string ServicePeople = "value.service.people";
        public const string ServiceVisitors = "value.service.visitors";
        public const string ServiceUpkeep = "value.service.upkeep";
        public const string UnitServiceCrew = "window.unit.serviceCrew";
        public const string UnitServiceIncome = "window.unit.serviceIncome";
        public const string UnitServiceCalm = "window.unit.serviceCalm";
        public const string UnitServiceQuiet = "window.unit.serviceQuiet";
        public const string UnitServiceSynergy = "window.unit.serviceSynergy";
        public const string UnitServiceLifted = "window.unit.serviceLifted";
        public const string UnitServiceReputation = "window.unit.serviceReputation";
        public const string UnitServiceRamp = "window.unit.serviceRamp";
        public const string UnitServiceSpaces = "window.unit.serviceSpaces";
        public const string UnitServiceServes = "window.unit.serviceServes";
        public const string UnitServiceVisitors = "window.unit.serviceVisitors";
        public const string UnitServiceUpkeep = "window.unit.serviceUpkeep";
        public const string UnitResidents = "window.unit.residents";
        public const string UnitPeopleTenants = "window.unit.peopleTenants";
        public const string UnitPeopleWorkers = "window.unit.peopleWorkers";
        public const string UnitPeopleStaff = "window.unit.peopleStaff";
        public const string UnitPeopleCustomers = "window.unit.peopleCustomers";
        public const string UnitPeopleMaids = "window.unit.peopleMaids";
        public const string UnitPeopleBuilders = "window.unit.peopleBuilders";
        public const string UnitPeopleCleaners = "window.unit.peopleCleaners";
        public const string UnitPeopleOfficers = "window.unit.peopleOfficers";
        public const string UnitPeopleHolder = "window.unit.peopleHolder";
        public const string UnitPeopleAudience = "window.unit.peopleAudience";
        public const string UnitPeopleDoctors = "window.unit.peopleDoctors";
        public const string ReasonCalm = "window.unit.reason.calm";
        public const string ReasonParking = "window.unit.reason.parking";
        public const string ReasonNoParking = "window.unit.reason.noParking";
        public const string ReasonNear = "window.unit.reason.near";
        public const string ReasonDearRent = "window.unit.reason.dear.rent";
        public const string ReasonCheapRent = "window.unit.reason.cheap.rent";
        public const string ReasonDearRate = "window.unit.reason.dear.rate";
        public const string ReasonCheapRate = "window.unit.reason.cheap.rate";
        public const string ReasonFarOffice = "window.unit.reason.far.office";
        public const string ReasonFarShop = "window.unit.reason.far.shop";
        public const string ReasonFarCondo = "window.unit.reason.far.condo";
        public const string ReasonFarRoom = "window.unit.reason.far.room";

        // Named by the person window, Personas seguidas and the people rows (Task 17).
        public const string PersonStress = "window.person.stress";
        public const string PersonUnhappyTitle = "window.person.unhappyTitle";
        public const string PersonHappyTitle = "window.person.happyTitle";
        public const string PersonBio = "window.person.bio";
        public const string PersonFollow = "window.person.follow";
        public const string PersonUnfollow = "window.person.unfollow";
        public const string PersonVehicle = "window.person.vehicle";
        public const string PersonStateInUnit = "value.personState.inUnit";
        public const string Center = "ui.center";
        public const string UnitOpenPerson = "window.unit.openPerson";
        public const string FollowedTitle = "window.followed.title";
        public const string FollowedEmpty = "window.followed.empty";
        public const string BioOrigin = "window.person.bio.origin";
        public const string BioLikes = "window.person.bio.likes";
        public const string BioJob = "window.person.bio.job";
        public const string BioSinceToday = "window.person.bio.sinceToday";
        public const string BioSinceDay = "window.person.bio.sinceDay";
        public const string BioSinceDays = "window.person.bio.sinceDays";
        public const string BioSinceYear = "window.person.bio.sinceYear";
        public const string BioSinceYears = "window.person.bio.sinceYears";
        public const string BioTripToday = "window.person.bio.tripToday";
        public const string BioTripsToday = "window.person.bio.tripsToday";

        // The elevator window and the lobby window (ElevatorWindowPresenter, LobbyWindowPresenter).
        public const string ShaftTitle = "ui.shaftTitle";
        public const string ShaftTypeStandard = "ui.shaftTypeStandard";
        public const string ShaftTypeService = "ui.shaftTypeService";
        public const string ShaftTypeExpress = "ui.shaftTypeExpress";
        public const string ShaftFrom = "ui.shaftFrom";
        public const string ShaftTo = "ui.shaftTo";
        public const string ShaftResize = "ui.shaftResize";
        public const string ShaftStops = "ui.shaftStops";
        public const string ShaftNoStops = "ui.shaftNoStops";
        public const string ShaftStopAt = "ui.shaftStopAt";
        public const string ShaftCar = "ui.shaftCar";
        public const string ShaftCarHome = "ui.shaftCarHome";
        public const string ShaftCarLoad = "ui.shaftCarLoad";
        public const string ShaftAddCar = "ui.shaftAddCar";
        public const string ShaftDisabledNote = "ui.shaftDisabledNote";
        public const string ShaftDiscard = "ui.shaftDiscard";
        public const string ShaftDisable = "ui.shaftDisable";
        public const string ShaftEnable = "ui.shaftEnable";
        public const string ElevatorTitleChanged = "window.elevator.titleChanged";
        public const string ElevatorBand = "window.elevator.band";
        public const string ElevatorBandRange = "window.elevator.bandRange";
        public const string ElevatorBandNow = "window.elevator.bandNow";
        public const string ElevatorMode = "window.elevator.mode";
        public const string ElevatorDwell = "window.elevator.dwell";
        public const string ElevatorResponse = "window.elevator.response";
        public const string ElevatorSeconds = "window.elevator.seconds";
        public const string ElevatorFloors = "window.elevator.floors";
        public const string ElevatorDwellInvalid = "window.elevator.dwellInvalid";
        public const string ElevatorResponseInvalid = "window.elevator.responseInvalid";
        public const string ElevatorCopyToWeekend = "window.elevator.copyToWeekend";
        public const string ElevatorCopyToWeekdays = "window.elevator.copyToWeekdays";

        // Finanzas and Mapa de la torre (Task 20). The category labels are FinanceTable.CategoryKeyPrefix and the category.
        public const string FinanceTitle = "window.finance.title";
        public const string FinanceWeekOf = "window.finance.weekOf";
        public const string FinanceBalance = "window.finance.balance";
        public const string FinanceThisWeek = "window.finance.thisWeek";
        public const string FinanceLastWeek = "window.finance.lastWeek";
        public const string FinanceTotalIncome = "window.finance.totalIncome";
        public const string FinanceTotalExpenses = "window.finance.totalExpenses";
        public const string FinanceResult = "window.finance.result";
        public const string FinanceLoan = "window.finance.loan";
        public const string FinanceLoanOwed = "window.finance.loanOwed";
        public const string FinanceLoanInterest = "window.finance.loanInterest";
        public const string FinanceLoanTake = "window.finance.loanTake";
        public const string FinanceLoanRepay = "window.finance.loanRepay";
        public const string MapTitle = "window.map.title";

        // Estrellas, Pronóstico and Objetivos (Task 21). The keys built from data (a rank, a
        // requirement id, a milestone group, a segment, a condition, a season, a visit kind, an award
        // id) take their prefixes from StarsModel, WeatherModel and GoalsModel.
        public const string StarsTitle = "window.stars.title";
        public const string StarsCurrent = "window.stars.current";
        public const string StarsCurrentOne = "window.stars.currentOne";
        public const string StarsCurrentTower = "window.stars.currentTower";
        public const string StarsNext = "window.stars.next";
        public const string StarsNextTower = "window.stars.nextTower";
        public const string StarsMax = "window.stars.max";
        public const string StarsPopulation = "window.stars.population";
        public const string StarsReputation = "window.stars.reputation";
        public const string StarsMilestones = "window.stars.milestones";
        public const string StarsMilestone = "window.stars.milestone";
        public const string StarsMilestoneMax = "window.stars.milestoneMax";
        public const string StarsCheckPopulation = "stars.check.population";
        public const string StarsRequirementTower = "stars.req.tower";
        public const string WeatherTitle = "window.weather.title";
        public const string WeatherToday = "window.weather.today";
        public const string WeatherSeasonLine = "window.weather.seasonLine";
        public const string WeatherConditionClear = "window.weather.condition.clear";
        public const string GoalsTitle = "window.goals.title";
        public const string GoalsContracts = "window.goals.contracts";
        public const string GoalsNoContracts = "window.goals.noContracts";
        public const string GoalsContractUnits = "window.goals.contract.units";
        public const string GoalsContractGoodGrades = "window.goals.contract.goodGrades";
        public const string GoalsContractPopulation = "window.goals.contract.population";
        public const string GoalsContractGuests = "window.goals.contract.guests";
        public const string GoalsProgress = "window.goals.progress";
        public const string GoalsReward = "window.goals.reward";
        public const string GoalsDayLeft = "window.goals.dayLeft";
        public const string GoalsDaysLeft = "window.goals.daysLeft";
        public const string GoalsDone = "window.goals.done";
        public const string GoalsRequests = "window.goals.requests";
        public const string GoalsRequestsHow = "window.goals.requestsHow";
        public const string GoalsNoRequests = "window.goals.noRequests";
        public const string GoalsRequest = "window.goals.request";
        public const string GoalsRequestsDone = "window.goals.requestsDone";
        public const string GoalsVisits = "window.goals.visits";
        public const string GoalsNoVisit = "window.goals.noVisit";
        public const string GoalsVisitPleased = "window.goals.visitPleased";
        public const string GoalsVisitDispleased = "window.goals.visitDispleased";
        public const string GoalsVisitsDone = "window.goals.visitsDone";
        public const string GoalsAwards = "window.goals.awards";
        public const string GoalsAwardsHow = "window.goals.awardsHow";
        public const string GoalsLastAwards = "window.goals.lastAwards";
        public const string GoalsLastAwardsNone = "window.goals.lastAwardsNone";
        public const string GoalsAwardsWon = "window.goals.awardsWon";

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
            [UnitTitle] = new[] { "type", "level" },
            [UnitSubtitle] = new[] { "type", "level" },
            [UnitWeekdayTime] = new[] { "weekday", "time" },
            [UnitAppraisalMark] = new[] { "price" },
            [UnitFilmAge] = new[] { "w", "age" },
            [UnitHoursValue] = new[] { "from", "to" },
            [UnitHoursSlider] = new[] { "from", "to" },
            [UnitChartTipToday] = new[] { "n" },
            [UnitChartTipAverage] = new[] { "n" },
            [ChartMax] = new[] { "n" },
            [ServiceCrew] = new[] { "count" },
            [ServiceCalm] = new[] { "percent", "cells" },
            [ServiceQuiet] = new[] { "percent" },
            [ServiceSynergy] = new[] { "targets", "percent", "levels", "cells" },
            [ServiceReputation] = new[] { "points" },
            [ServicePeople] = new[] { "count" },
            [ServiceVisitors] = new[] { "percent" },
            [ServiceUpkeep] = new[] { "amount" },
            [ReasonNear] = new[] { "name" },
            [PersonStateInUnit] = new[] { "unit" },
            [FollowedTitle] = new[] { "n" },
            [BioOrigin] = new[] { "age", "town" },
            [BioLikes] = new[] { "hobby" },
            [BioJob] = new[] { "job" },
            [BioSinceDays] = new[] { "n" },
            [BioSinceYears] = new[] { "n" },
            [BioTripsToday] = new[] { "n" },
            [ShaftTitle] = new[] { "type", "bottom", "top" },
            [ShaftStopAt] = new[] { "level" },
            [ShaftCar] = new[] { "k" },
            [ShaftCarLoad] = new[] { "n" },
            [ShaftAddCar] = new[] { "price" },
            [ElevatorTitleChanged] = new[] { "title" },
            [ElevatorBandRange] = new[] { "from", "to" },
            [FinanceWeekOf] = new[] { "day", "month" },
            [FinanceLoanOwed] = new[] { "owed", "limit" },
            [FinanceLoanInterest] = new[] { "amount", "percent" },
            [FinanceLoanTake] = new[] { "amount" },
            [FinanceLoanRepay] = new[] { "amount" },
            [StarsCurrent] = new[] { "n" },
            [StarsNext] = new[] { "n" },
            [StarsPopulation] = new[] { "n", "target" },
            [StarsMilestone] = new[] { "name", "count", "next", "bonus" },
            [StarsMilestoneMax] = new[] { "name", "count", "bonus" },
            [StarsCheckPopulation] = new[] { "n", "target" },
            [WeatherToday] = new[] { "condition", "temperature" },
            [WeatherSeasonLine] = new[] { "season" },
            [GoalsContractUnits] = new[] { "name", "target" },
            [GoalsContractGoodGrades] = new[] { "target" },
            [GoalsContractPopulation] = new[] { "target" },
            [GoalsContractGuests] = new[] { "target" },
            [GoalsProgress] = new[] { "current", "target" },
            [GoalsReward] = new[] { "amount" },
            [GoalsDaysLeft] = new[] { "n" },
            [GoalsDone] = new[] { "n" },
            [GoalsRequest] = new[] { "name" },
            [GoalsRequestsDone] = new[] { "n" },
            [GoalsVisitsDone] = new[] { "n" },
            [GoalsLastAwards] = new[] { "month", "list" },
            [GoalsLastAwardsNone] = new[] { "month" },
            [GoalsAwardsWon] = new[] { "n" },
        };
    }
}
