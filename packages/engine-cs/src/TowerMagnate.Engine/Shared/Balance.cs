using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of balance.ts: every tunable balance number of the game.</summary>
    public static class Balance
    {
        public const double StartingMoney = 2000000;

        public const double MoneyCap = 99999999;

        public const double OfficePopulation = 6;

        /// <summary>Residents a sold condo is counted with when no person of the household exists yet; the real count is the household's people, 1 to CONDO_HOUSEHOLD_SIZES.length (condo households, people.md).</summary>
        public const double CondoPopulation = 3;

        /// <summary>Weights of a condo household having 1, 2 or 3 people, rolled when the buyer's party is sent.</summary>
        public static readonly double[] CondoHouseholdSizes = { 20, 40, 40 };

        /// <summary>A household of 3 always has exactly one child, so its adults are the other two.</summary>
        public const double CondoTrioChildren = 1;

        /// <summary>Chance that a household of 2 is one adult and one child; otherwise it is two adults.</summary>
        public const double CondoPairChildChance = 0.3;

        /// <summary>Party size of a hotel stay by room type (stars spec 3.1).</summary>
        public static readonly JsRecord<double> HotelPartySize = Records.Of<double>(
            ("single-room", 1),
            ("double-room", 2),
            ("suite", 2)
        );

        public static readonly TowerLayoutValues TowerLayout = new TowerLayoutValues
        {
            FloorsAboveGround = 100,
            MainLobbyFloor = 1,
            UsableBasements = 9,
            SubwayTunnelBasement = 10,
            SiteWidthCells = 375,
            SkyLobbyFloors = new double[] { 15, 30, 45, 60, 75, 90 },
        };

        /// <summary>Population needed to rise from the key's rating to the next one.</summary>
        public static readonly JsRecord<double> StarPopulationThresholds = Records.Of<double>(
            ("1", 300),
            ("2", 1000),
            ("3", 5000),
            ("4", 10000),
            ("5", 15000)
        );

        /// <summary>Suites (not infested) a tower needs to reach 4 stars.</summary>
        public const double SuitesForFourStars = 2;

        /// <summary>People one recycling center covers.</summary>
        public const double RecyclingPeoplePerCenter = 2500;

        /// <summary>Security offices run three 8-hour shifts; each shift has one police officer per spot.</summary>
        public const double SecurityShifts = 3;

        public const double SecurityShiftHours = 8;

        public const double SecuritySpots = 7;

        /// <summary>Spots 0 to 2 stay inside the office; the others patrol the floors.</summary>
        public const double SecurityOfficeSpots = 3;

        /// <summary>Each level of an office's guards upgrade adds this many officers to every shift; they patrol.</summary>
        public const double SecurityGuardsPerLevel = 1;

        /// <summary>Cameras: a patrolling officer of an office with cameras watches this many columns either side of the cell they stand on, per camera level, on their level.</summary>
        public const double SecurityCameraColumns = 5;

        public const double SecurityWatchedStress = 0.5;

        /// <summary>Each fire system level in the tower (the best office counts) adds this much containment to every fire front a minute.</summary>
        public const double SecurityFireSystemProgress = 1;

        /// <summary>Each access control level in the tower (the best office counts) takes this much off the base stress of condos and suites.</summary>
        public const double SecurityAccessControlScore = 30;

        /// <summary>Police walk at half the speed of everyone else: one column every this many steps.</summary>
        public const double PoliceStepsPerColumn = 2;

        /// <summary>A relief starts walking in this long before the shift it takes over begins.</summary>
        public const double SecurityArrivalLeadMinutes = 120;

        /// <summary>An officer whose relief has not arrived goes home anyway this long after the shift ends.</summary>
        public const double SecurityReliefGraceMinutes = 120;

        /// <summary>A patrolling officer stays this many minutes at each stop, drawn from the range.</summary>
        public static readonly MinMax SecurityPatrolStopMinutes = new MinMax(3, 10);

        /// <summary>How much crime each unit type draws, used as the weight of a patrol stop.</summary>
        public static readonly JsRecord<double> SecurityPatrolWeights = Records.Of<double>(
            ("floor", 0),
            ("lobby", 0),
            ("stairs", 0),
            ("escalator", 0),
            ("standard-elevator", 0),
            ("service-elevator", 0),
            ("express-elevator", 0),
            ("condo", 0),
            ("housekeeping", 0),
            ("security", 0),
            ("obrador", 0),
            ("cleaning-room", 0),
            ("garden", 0),
            ("lounge", 0),
            ("library", 0),
            ("gym", 1),
            ("daycare", 0),
            ("spa", 1),
            ("coworking", 1),
            ("data-center", 0),
            ("terrace", 1),
            ("viewpoint", 2),
            ("rooftop-pool", 1),
            ("helipad", 0),
            ("recycling-center", 0),
            ("office", 1),
            ("single-room", 1),
            ("double-room", 1),
            ("suite", 1),
            ("medical-center", 2),
            ("cathedral", 2),
            ("parking-ramp", 2),
            ("parking-space", 2),
            ("party-hall", 4),
            ("subway-station", 4),
            ("fast-food", 6),
            ("restaurant", 6),
            ("retail-shop", 6),
            ("cinema", 6)
        );

        public static readonly JsRecord<UnitDefinition> UnitCatalog = BuildUnitCatalog();

        public static readonly JsRecord<double> TowerLimits = Records.Of<double>(
            ("elevator-shafts", 24),
            ("stairs-and-escalators", 64),
            ("medical", 10),
            ("entertainment", 16),
            ("commercial", 512),
            ("parking", 512),
            ("subway", 1),
            ("cathedral", 1)
        );

        public const string DefaultPriceLevel = "normal";

        /// <summary>A shop with fewer customer visits than this in a lease week leaves at once (economy 4.3).</summary>
        public const double ShopEarlyLeaveMinVisits = 70;

        public const double CondoEvaluationWeeks = 4;

        public static readonly JsRecord<PriceTable> WeeklyRent = Records.Of<PriceTable>(
            ("office", new PriceTable { High = 15000, Normal = 10000, Low = 5000, Minimum = 2000 }),
            ("retail-shop", new PriceTable { High = 20000, Normal = 15000, Low = 10000, Minimum = 4000 })
        );

        public static readonly JsRecord<PriceTable> HotelNightlyPrice = Records.Of<PriceTable>(
            ("single-room", new PriceTable { High = 3000, Normal = 2000, Low = 1500, Minimum = 500 }),
            ("double-room", new PriceTable { High = 4500, Normal = 3000, Low = 2000, Minimum = 800 }),
            ("suite", new PriceTable { High = 9000, Normal = 6000, Low = 4000, Minimum = 1500 })
        );

        public static readonly MinMax HotelStayNights = new MinMax(1, 1);

        /// <summary>Percent chance of a stay of 1 night: every stay is one night.</summary>
        public static readonly double[] HotelStayNightWeights = { 100 };

        /// <summary>Percent chance that a free, clean room is booked at its daily roll, by its stored grade.</summary>
        public static readonly HotelBookingChanceValues HotelBookingChance = new HotelBookingChanceValues { Good = 90, Fair = 70, Poor = 40, Ungraded = 80 };

        public static readonly FromUntil HotelCheckInHours = new FromUntil(12, 23);

        /// <summary>The latest hour a guest can stay in the room; each stay draws its own check-out from 07:00.</summary>
        public const double HotelCheckOutHour = 10;

        public const double HotelCheckOutEarliestHour = 7;

        public static readonly PriceTable CondoSalePrice = new PriceTable { High = 230000, Normal = 175000, Low = 115000, Minimum = 45000 };

        /// <summary>Sorted by minCustomers; the last bracket the count reaches applies.</summary>
        public static readonly JsRecord<IncomeBracket[]> DailyIncomeBrackets = Records.Of<IncomeBracket[]>(
            ("fast-food", new[]
                {
                    new IncomeBracket { MinCustomers = 0, Amount = -3000 },
                    new IncomeBracket { MinCustomers = 25, Amount = 2000 },
                    new IncomeBracket { MinCustomers = 35, Amount = 3000 },
                    new IncomeBracket { MinCustomers = 50, Amount = 5000 },
            }),
            ("restaurant", new[]
                {
                    new IncomeBracket { MinCustomers = 0, Amount = -6000 },
                    new IncomeBracket { MinCustomers = 25, Amount = 4000 },
                    new IncomeBracket { MinCustomers = 35, Amount = 6000 },
                    new IncomeBracket { MinCustomers = 50, Amount = 10000 },
            }),
            ("cinema", new[]
                {
                    new IncomeBracket { MinCustomers = 0, Amount = 0 },
                    new IncomeBracket { MinCustomers = 40, Amount = 2000 },
                    new IncomeBracket { MinCustomers = 80, Amount = 10000 },
                    new IncomeBracket { MinCustomers = 100, Amount = 15000 },
            }),
            ("party-hall", new[]
                {
                    new IncomeBracket { MinCustomers = 0, Amount = 0 },
                    new IncomeBracket { MinCustomers = 25, Amount = 5000 },
                    new IncomeBracket { MinCustomers = 40, Amount = 10000 },
            })
        );

        /// <summary>Economy spec 7. Visits count from `opens` until `pays`; the payout lands at the first step of `pays`.</summary>
        public static readonly JsRecord<OpensPays> VenuePayoutHours = Records.Of<OpensPays>(
            ("fast-food", new OpensPays(8, 20)),
            ("restaurant", new OpensPays(17, 23)),
            ("party-hall", new OpensPays(13, 17)),
            ("cinema", new OpensPays(14, 21))
        );

        /// <summary>Cinema shows start at these hours and each lasts 2 hours.</summary>
        public static readonly double[] CinemaShowHours = { 14, 19 };

        public const double CinemaShowLengthHours = 2;

        public const double CinemaMovieChangeCost = 300000;

        /// <summary>Economy 7.3: the show cap from this film age in days on. Sorted by age.</summary>
        public static readonly CinemaShowCap[] CinemaShowCaps = {
            new CinemaShowCap(0, 120),
            new CinemaShowCap(14, 100),
            new CinemaShowCap(28, 85),
            new CinemaShowCap(42, 65),
            new CinemaShowCap(56, 35),
        };

        /// <summary>From this film age the cinema asks for a new film, then again every CINEMA_CHANGE_FILM_REPEAT_DAYS.</summary>
        public const double CinemaChangeFilmFromAgeDays = 56;

        public const double CinemaChangeFilmRepeatDays = 7;

        /// <summary>People spec sections 16 and 17.</summary>
        public const double MedicalVisitChance = 0.1;

        public const double MedicalVisitMinutes = 60;

        public const double MedicalCenterDailyVisits = 100;

        /// <summary>Chance that a hotel guest or outside visitor owns a vehicle, fixed for life.</summary>
        public const double VehicleChance = 0.05;

        /// <summary>Chance that an office worker owns a vehicle, fixed for life.</summary>
        public const double OfficeWorkerVehicleChance = 0.1;

        /// <summary>Chance that a wedding guest comes by car: most of them drive to a wedding.</summary>
        public const double WeddingGuestVehicleChance = 0.5;

        /// <summary>The starting price of an hour in a parking space; one price holds for every space.</summary>
        public const double ParkingHourlyPrice = 90;

        /// <summary>The dearest hourly parking price a player can set: three times the starting price.</summary>
        public const double ParkingPriceMax = 270;

        /// <summary>Stress steps added to the trip in of a person whose vehicle finds every space taken.</summary>
        public const double StressNoParking = 180;

        /// <summary>Events spec section 15. One game hour.</summary>
        public const double DecisionDeadlineSteps = 360;

        public const double ClosedDecisionsKept = 20;

        public const double NoticesKept = 50;

        public const double HelicopterCost = 500000;

        public const double SearchColumnsPerMinute = 4;

        public const double SearchStepsPerMinute = 6;

        public const double FireSpreadSteps = 6;

        public const double FireFrontContainment = 10;

        public const double FireDailyOdds = 84;

        public const double FireMinStars = 3;

        public const double FireRollHour = 15;

        /// <summary>A fire can start on a unit whose bottom level has at least this many structure columns.</summary>
        public const double FireMinFloorColumns = 32;

        /// <summary>The lowest level a fire can start on; it never burns the main lobby floor.</summary>
        public const double FireLowestLevel = 2;

        /// <summary>A level still burning this many steps after it ignited lights the level above.</summary>
        public const double FireClimbSteps = 180;

        /// <summary>A fire burns out by itself this many steps after it started (19:00).</summary>
        public const double FireMaxSteps = 1440;

        /// <summary>Papá Noel crosses the sky once a year at this date and time.</summary>
        public static readonly SantaTimeValues SantaTime = new SantaTimeValues { Month = 12, Day = 24, Hour = 22, Minute = 0 };

        public const double BombDailyOdds = 60;

        public const double BombMinStars = 2;

        public const double BombRollHour = 9;

        public const double BombExplodeHour = 13;

        public const double BombBlastColumnsLeft = 20;

        public const double BombBlastColumnsRight = 19;

        public const double BombBlastLevelsBelow = 2;

        public const double BombBlastLevelsAbove = 3;

        /// <summary>A VIP visit is rolled at 00:00 only at exactly this rating.</summary>
        public const double VipStars = 3;

        /// <summary>Chance in percent of the first roll after a VIP day.</summary>
        public const double VipBasePercent = 8;

        public const double VipStepPercent = 4;

        /// <summary>The roll on this day without a VIP always succeeds.</summary>
        public const double VipGuaranteeDay = 21;

        public const double VipNights = 1;

        /// <summary>The visit is approved when the VIP's average trip stress is under this many steps (15 minutes).</summary>
        public const double VipMaxStressSteps = 90;

        /// <summary>The ransom asked when a bomb threat opens, by star rating.</summary>
        public static double BombRansom(double stars)
        {
            if (stars <= 2) return 200_000;
            if (stars == 3) return 300_000;
            return 1_000_000;
        }

        /// <summary>Commercial units pay upkeep for every hour a day they are open, on top of their flat line: dollars per week for each daily open hour.</summary>
        public static readonly JsRecord<double> OpenHourWeeklyUpkeep = Records.Of<double>(
            ("retail-shop", 150),
            ("fast-food", 250),
            ("restaurant", 400)
        );

        private static UpkeepRule FlatUpkeep(string basis, double amount) =>
            new UpkeepRule
            {
                Basis = basis,
                AmountByStars = new List<StarDependentAmount> { new StarDependentAmount { MinStars = 1, Amount = amount } },
            };

        /// <summary>Charged every Monday at 00:00, economy spec section 8.2. Every unit type has a line.</summary>
        public static readonly JsRecord<UpkeepRule> WeeklyUpkeep = Records.Of<UpkeepRule>(
            ("floor", FlatUpkeep("per-unit", 0)),
            ("lobby", new UpkeepRule
                {
                    Basis = "per-column",
                    AmountByStars = new List<StarDependentAmount>
                    {
                        new StarDependentAmount { MinStars = 1, Amount = 0 },
                        new StarDependentAmount { MinStars = 3, Amount = 300 },
                        new StarDependentAmount { MinStars = 4, Amount = 1000 },
                    },
            }),
            ("stairs", FlatUpkeep("per-unit", 0)),
            ("escalator", FlatUpkeep("per-unit", 15000)),
            ("standard-elevator", FlatUpkeep("per-car", 10000)),
            ("office", FlatUpkeep("per-unit", 0)),
            ("condo", FlatUpkeep("per-unit", 0)),
            ("fast-food", FlatUpkeep("per-unit", 0)),
            ("single-room", FlatUpkeep("per-unit", 2000)),
            ("double-room", FlatUpkeep("per-unit", 3000)),
            ("suite", FlatUpkeep("per-unit", 10000)),
            ("housekeeping", FlatUpkeep("per-unit", 10000)),
            ("security", FlatUpkeep("per-unit", 20000)),
            ("service-elevator", FlatUpkeep("per-car", 10000)),
            ("restaurant", FlatUpkeep("per-unit", 0)),
            ("retail-shop", FlatUpkeep("per-unit", 0)),
            ("cinema", FlatUpkeep("per-unit", 0)),
            ("party-hall", FlatUpkeep("per-unit", 20000)),
            ("express-elevator", FlatUpkeep("per-car", 30000)),
            ("medical-center", FlatUpkeep("per-unit", 0)),
            ("parking-ramp", FlatUpkeep("per-unit", 10000)),
            ("parking-space", FlatUpkeep("per-unit", 0)),
            ("recycling-center", FlatUpkeep("per-unit", 50000)),
            ("subway-station", FlatUpkeep("per-unit", 250000)),
            ("cathedral", FlatUpkeep("per-unit", 200000)),
            ("obrador", FlatUpkeep("per-unit", 10000)),
            ("cleaning-room", FlatUpkeep("per-unit", 10000)),
            ("garden", FlatUpkeep("per-unit", 5000)),
            ("lounge", FlatUpkeep("per-unit", 5000)),
            ("library", FlatUpkeep("per-unit", 10000)),
            ("gym", FlatUpkeep("per-unit", 10000)),
            ("daycare", FlatUpkeep("per-unit", 15000)),
            ("spa", FlatUpkeep("per-unit", 20000)),
            ("coworking", FlatUpkeep("per-unit", 8000)),
            ("data-center", FlatUpkeep("per-unit", 60000)),
            ("terrace", FlatUpkeep("per-unit", 5000)),
            ("viewpoint", FlatUpkeep("per-unit", 10000)),
            ("rooftop-pool", FlatUpkeep("per-unit", 25000)),
            ("helipad", FlatUpkeep("per-unit", 40000))
        );

        private static readonly string[] CommerceAndEntertainment =
        {
            "fast-food",
            "restaurant",
            "retail-shop",
            "cinema",
            "party-hall",
        };

        private static readonly NoiseRule HotelRoomNoise = new NoiseRule
        {
            Radius = 20,
            Sources = new List<string>(CommerceAndEntertainment) { "office" },
        };

        /// <summary>Noise by evaluated unit type (SE-16): a source on the same level within the radius.</summary>
        public static readonly JsRecord<NoiseRule> NoiseRules = Records.Of<NoiseRule>(
            ("single-room", HotelRoomNoise),
            ("double-room", HotelRoomNoise),
            ("suite", HotelRoomNoise),
            ("condo", new NoiseRule
            {
                Radius = 30,
                Sources = new List<string>(CommerceAndEntertainment) { "office", "single-room", "double-room", "suite" },
            }));

        /// <summary>Heat maps (docs/design/stress-evaluation.md 2.6).</summary>
        public const double HeatNoiseCells = 15;

        public const double HeatBagDirtCells = 5;

        /// <summary>Share of a cell's noise that stays after 5 game minutes. It is taken off a little every minute. Dirt does not fade.</summary>
        public const double HeatNoiseDecay = 0.5;

        public const double HeatDecayEveryMinutes = 5;

        /// <summary>The same decay spread over each minute: five minutes of it multiply to the shares above.</summary>
        // TS: HEAT_NOISE_DECAY ** (1 / HEAT_DECAY_EVERY_MINUTES). Math.Pow could differ in the last bit,
        // so this is the bit pattern of the TS value (checked against catalog.json).
        public static readonly double HeatNoiseDecayMinute = BitConverter.Int64BitsToDouble(0x3febdb8cdadbe120);

        /// <summary>Noise a unit adds per game minute to each cell it covers, while it is in use.</summary>
        public static readonly JsRecord<double> UnitNoise = Records.Of<double>(
            ("fast-food", 2),
            ("restaurant", 1.5),
            ("retail-shop", 1),
            ("cinema", 3),
            ("party-hall", 4),
            ("office", 0.5),
            ("condo", 0.08),
            ("single-room", 0.05),
            ("double-room", 0.08),
            ("suite", 0.1)
        );

        /// <summary>A construction site is loud: it adds CONSTRUCTION_NOISE per game minute to the cells of every level it covers and CONSTRUCTION_NOISE_ADJACENT to the level above and the level below, with the same 15-cell fade to the sides.</summary>
        public const double ConstructionNoise = 8;

        public const double ConstructionNoiseAdjacent = 5;

        /// <summary>A person adds this much noise to each cell they walk into, and each minute they stand still.</summary>
        public const double PersonNoiseCell = 0.02;

        public const double PersonNoiseStandMinute = 0.05;

        /// <summary>A builder leaves this much dirt in each cell they walk into; nobody else dirties by walking.</summary>
        public const double PersonDirtCell = 0.005;

        /// <summary>A garbage pile adds this much dirt per game minute at its own cell; a carried bag adds none.</summary>
        public const double BagDirtMinute = 1.5;

        /// <summary>Elevator cars: noise and dirt per rider that boards.</summary>
        public const double CarNoiseRider = 0.3;

        public const double CarDirtRider = 0.1;

        /// <summary>Game hours for the dirt in an elevator car to fall by half when nobody adds more.</summary>
        public const double CarDirtHalfLifeHours = 12;

        /// <summary>What is left of a car's dirt after one game minute.</summary>
        // TS: 0.5 ** (1 / (CAR_DIRT_HALF_LIFE_HOURS * 60)). Same reason as HeatNoiseDecayMinute.
        public static readonly double CarDirtDecayMinute = BitConverter.Int64BitsToDouble(0x3feff81e08b520a5);

        /// <summary>The noise a worker adds to a standard or express car on top of a plain rider, so a worker counts 0.5: people do not like to share a car with builders, cleaners or guards (service units 2.7).</summary>
        public const double CarNoiseWorker = 0.2;

        /// <summary>Stress steps a person feels per game minute for each point of noise and of dirt in their cell.</summary>
        public const double NoiseStressPerLevel = 0.03;

        public const double DirtStressPerLevel = 0.15;

        /// <summary>Dirt people put up with: only the dirt above this level counts as stress.</summary>
        public const double DirtTolerance = 1;

        /// <summary>Below this stress per minute a cell is calm and gives back 1 step on one minute in CALM_ONE_IN.</summary>
        public const double CalmBelow = 0.1;

        public const double CalmOneIn = 5;

        /// <summary>Walking outside a unit adds this much stress, in steps, once every AMBIENT_WALK_COLUMNS_PER_STRESS columns.</summary>
        public const double AmbientWalkCellStress = 1;

        /// <summary>Columns walked for each AMBIENT_WALK_CELL_STRESS: 3, so a walk across a wide floor is mild.</summary>
        public const double AmbientWalkColumnsPerStress = 3;

        /// <summary>A person sitting still between trips is counted for at most this many steps (2 hours).</summary>
        public const double AmbientStayMaxSteps = 720;

        /// <summary>Trip stress parts in steps (SE-01 to SE-09).</summary>
        public const double StressStairFloor = 30;

        public const double StressEscalatorFloor = 6;

        /// <summary>Stress of a ride for each enabled stop of the shaft the car passes between boarding and leaving.</summary>
        public const double StressRideStopPassed = 5;

        public const double StressQueueFull = 12;

        public const double StressNoRoute = 360;

        public const double StressTripCap = 540;

        /// <summary>Wait steps removed from an up ride that boards in a lobby, by lobby height.</summary>
        public static readonly JsRecord<double> StressTallLobbyCut = Records.Of<double>(
            ("1", 0),
            ("2", 18),
            ("3", 36)
        );

        /// <summary>Extra stress of a trip by its slow floors: the first row whose `from` is reached applies.</summary>
        public static readonly LongTripExtra[] StressLongTrip = {
            new LongTripExtra(25, 60),
            new LongTripExtra(15, 30),
        };

        /// <summary>Trips that ended within this many steps (one week) count toward a person's stress.</summary>
        public const double StressWindowSteps = 60480;

        /// <summary>Share of each stress cause a person keeps from one day to the next: about half in 3.5 days.</summary>
        public const double StressCauseDailyKeep = 0.82;

        /// <summary>Steps of stress that put the 0 to 10 score at 6.3, the scale of `stressScore`.</summary>
        public const double StressScoreScaleSteps = 180;

        public const double StressScoreMax = 10;

        /// <summary>Score where people are drawn pink, and red; display only, no rule reads them.</summary>
        public const double StressScorePinkFrom = 4;

        public const double StressScoreRedFrom = 7;

        /// <summary>A venue loses this share of its customers per point of its visitors' stress score.</summary>
        public const double VenueFactorPerPoint = 0.04;

        /// <summary>People per direction at one stop of an elevator shaft.</summary>
        public const double ElevatorQueueCapacity = 40;

        /// <summary>Steps a person waits beside a full queue before checking it again (1 game minute).</summary>
        public const double FullQueueRecheckSteps = 6;

        /// <summary>Added to the route cost of a ride whose queue is full.</summary>
        public const double FullQueueRouteCost = 1000;

        /// <summary>Rechecks a person waits beside a full queue before they may switch to another ride.</summary>
        public const double FullQueueStayRechecks = 3;

        /// <summary>Cost points the new ride must save against the current ride, with its full-queue surcharge.</summary>
        public const double FullQueueSwitchMargin = 500;

        /// <summary>Switches a person may make beside full queues in one trip.</summary>
        public const double FullQueueMaxSwitchesPerTrip = 2;

        /// <summary>Route costs per routing.md section 6, in cost points.</summary>
        public const double RouteFloorCost = 8;

        public const double RouteEscalatorLegCost = 0;

        /// <summary>One ride costs this much for any number of floors; waiting people add to it (ROUTE_QUEUE_PERSON_COST).</summary>
        public const double RouteRideCost = 500;

        /// <summary>Each enabled stop a ride passes before the person's stop adds this, so people take the elevator with fewer stops on the way.</summary>
        public const double RouteStopPassedCost = 30;

        public const double RouteStairLegCost = 0;

        public const double RouteTransferCost = 2500;

        /// <summary>Every column walked on a level adds this to the cost of a route.</summary>
        public const double RouteWalkColumnCost = 2;

        /// <summary>Cost of one stair floor for a person of neutral energy (NEUTRAL_ENERGY).</summary>
        public const double RouteStairFloorCost = 100;

        /// <summary>Each energy level below neutral adds this to a stair floor, each level above takes it off.</summary>
        public const double RouteStairEnergyStep = 20;

        /// <summary>The cheapest a stair floor gets, for the most energetic people.</summary>
        public const double RouteStairFloorMinCost = 10;

        /// <summary>Maids pay this many times the stair floor cost, so they take the service elevator whenever one serves the floors they need and climb stairs only when it does not.</summary>
        public const double RouteMaidStairFactor = 20;

        /// <summary>A worker's ride on a service shaft costs this share of a passenger ride, so workers keep to service shafts and take a passenger car only when it is much better (service units 2.6).</summary>
        public const double RouteWorkerServiceRideFactor = 0.25;

        /// <summary>Added to the cost of a ride for every person already waiting in the queue it starts from.</summary>
        public const double RouteQueuePersonCost = 40;

        /// <summary>Energy runs from 1 to 10; it is kept in thousandths of a level (people.md energy section).</summary>
        public const double MinEnergyLevel = 1;

        public const double MaxEnergyLevel = 10;

        public const double NeutralEnergy = 6;

        public const double EnergyUnit = 1000;

        /// <summary>Thousandths of a level lost each step while walking, climbing stairs and waiting in a line.</summary>
        public const double EnergyWalkDrain = 10;

        public const double EnergyStairsDrain = 50;

        public const double EnergyWaitDrain = 60;

        /// <summary>Thousandths lost each step by a worker inside a unit, and gained by a resident or guest.</summary>
        public const double EnergyWorkerIdleDrain = 1;

        public const double EnergyHomeRestore = 8;

        /// <summary>Levels a resident has less than their own level when they step out of the condo.</summary>
        public const double EnergyResidentExitLoss = 2;

        /// <summary>Movement times per routing.md section 8.1, in steps.</summary>
        public const double WalkColumnsPerStep = 1;

        public const double StairFlightSteps = 12;

        public const double EscalatorFlightSteps = 6;

        /// <summary>Limits for one trip (routing section 5.2).</summary>
        public const double MaxStairFloorsPerTrip = 4;

        public const double MaxEscalatorFloorsPerTrip = 7;

        public const double MaxRidesPerTrip = 3;

        /// <summary>Riders a car holds, by shaft type, read from the catalog.</summary>
        public static double CarCapacity(string shaftType) =>
            UnitCatalog[Units.ShaftUnitTypes[shaftType]].Capacity?.People ?? 0;

        /// <summary>Floors a car moves in one step, by shaft type (elevators 2.2).</summary>
        public static readonly CarFloorsPerStepValues CarFloorsPerStep = new CarFloorsPerStepValues { Standard = 1, Service = 1, Express = 3 };

        /// <summary>Steps a car spends opening its doors at a stop.</summary>
        public const double DoorOpenSteps = 1;

        /// <summary>Steps a car spends closing its doors before it can leave.</summary>
        public const double DoorCloseSteps = 1;

        /// <summary>Dwell choices in game seconds (elevators 14).</summary>
        public static readonly double[] DwellSecondsOptions = { 0, 10, 20, 30, 40, 50, 60 };

        public const double DefaultDwellSeconds = 30;

        public const double ResponseDistanceMin = 1;

        public const double ResponseDistanceMax = 99;

        /// <summary>How far, in floors, a free car will go to answer a call.</summary>
        public const double DefaultResponseDistance = 5;

        public const string DefaultElevatorMode = "normal";

        /// <summary>First step of day of each of the 6 bands: 00:00, 07:00, 10:00, 12:00, 14:00, 17:00.</summary>
        public static readonly double[] ElevatorBandStarts = { 0, 2520, 3600, 4320, 5040, 6120 };

        /// <summary>Age in steps at which any free car answers a hall call (5 game minutes).</summary>
        public const double CallPatienceSteps = 30;

        /// <summary>Office hours that bound the couriers (people spec 23): offices are open on weekdays, in minutes since midnight.</summary>
        public const double CourierOfficeOpenMinute = 9 * 60;

        public const double CourierOfficeCloseMinute = 17 * 60;

        /// <summary>Each office opens and closes up to this many minutes earlier or later than the hours above, a new draw per day.</summary>
        public const double CourierHoursJitterMinutes = 30;

        /// <summary>No courier is sent in the first or the last this many minutes of the office hours.</summary>
        public const double CourierMarginMinutes = 120;

        /// <summary>Length in minutes of the block an office rolls once in for a courier.</summary>
        public const double CourierBlockMinutes = 30;

        /// <summary>Chance per block that an occupied office with no courier on the way gets one.</summary>
        public const double CourierChancePerBlock = 0.4;

        /// <summary>Steps a courier stays at the office door before walking out (30 game seconds).</summary>
        public const double CourierDwellSteps = 3;

        /// <summary>A courier that has not left this many blocks after being sent gives up and is removed.</summary>
        public const double CourierGiveUpBlocks = 3;

        /// <summary>Player prices run from this to that percent of the unit's base ("normal") table price.</summary>
        public static readonly MinMax PriceBoundsPercent = new MinMax(40, 250);

        /// <summary>A price within this percent of the appraisal counts as normal; outside it is low or high.</summary>
        public const double PriceBandMarginPercent = 5;

        /// <summary>The appraisal never leaves this percent range of the base price.</summary>
        public static readonly MinMax AppraisalRangePercent = new MinMax(60, 160);

        /// <summary>Percent added to the appraisal for each star of the tower above the first.</summary>
        public const double AppraisalStarPercent = 4;

        /// <summary>Units that make a tower worth more to live and work in.</summary>
        public static readonly string[] AppraisalAmenityTypes = new[] { "retail-shop", "fast-food", "restaurant", "cinema", "party-hall", "medical-center" };

        /// <summary>Percent added per amenity unit in the tower, up to the cap.</summary>
        public const double AppraisalAmenityPercentEach = 1;

        public const double AppraisalAmenityPercentCap = 12;

        /// <summary>Percent the occupants' stress score adds to a unit's fair price: `best` at a score of 0, nothing at `neutralAt`, `worst` at 10, in straight lines between.</summary>
        public static readonly FairPriceStressPercentValues FairPriceStressPercent = new FairPriceStressPercentValues { Best = 30, NeutralAt = 3, Worst = -50 };

        /// <summary>Percent off a unit's fair price when one of its people who asks for parking has no space.</summary>
        public const double FairPriceNoParkingPercent = -10;

        /// <summary>Score added to a unit's occupants when a noise source is close by (stress-evaluation 5.4).</summary>
        public const double EvalNoiseScore = 1;

        /// <summary>A unit grades good from this value (fair price over price), fair from the next one.</summary>
        public const double GradeGoodFrom = 1;

        public const double GradeFairFrom = 0.8;

        /// <summary>From 4 stars a unit stays fair down to this value.</summary>
        public const double GradeFairFromFourStars = 0.7;

        /// <summary>Share of the gap to its worst neighbor's lower value that a unit's value loses.</summary>
        public const double NeighborPull = 0.15;

        /// <summary>Tower score when no trip has been filed yet: the neutral point of the fair price.</summary>
        public const double TowerScoreDefault = 3;

        /// <summary>New office and shop contracts can only start from this hour until the other, exclusive.</summary>
        public static readonly FromUntil LeaseWindowHours = new FromUntil(7, 9);

        /// <summary>Weekly rent is always charged at this hour, on the weekday the contract started.</summary>
        public const double LeaseRentHour = 7;

        /// <summary>Minutes between the rolls for office and shop prospects inside the lease window.</summary>
        public const double LeaseProspectRollMinutes = 15;

        /// <summary>Weeks of locked rent paid to the tenant when a rented office or shop is demolished.</summary>
        public const double DemolitionIndemnityWeeks = 1;

        /// <summary>A level of an upgrade costs this share of the unit's price, times the level (service-units 5).</summary>
        public const double UpgradePriceShare = 0.25;

        /// <summary>A lobby is priced per cell, so its upgrades count from what its cells cost (every row of every column), and never from less than this (guess).</summary>
        public const double LobbyUpgradeBasePrice = 200000;

        /// <summary>Each plants level takes this share off the stress a person feels in the lobby (service-units 2.4).</summary>
        public const double LobbyPlantsStressCut = 0.15;

        /// <summary>Each music level takes this share off the noise felt in the lobby.</summary>
        public const double LobbyMusicNoiseCut = 0.2;

        /// <summary>Each lighting level takes this share off the dirt felt in the lobby.</summary>
        public const double LobbyLightingDirtCut = 0.2;

        /// <summary>The calm of a garden, a lounge or a library (service-units 3): the stress felt in the unit's own cells is multiplied by `calm`, and the cells beside it on its level get a share that rises in a straight line back to 1 over `cells` columns (guess).</summary>
        public static readonly JsRecord<ComfortAuraRule> ComfortAura = Records.Of<ComfortAuraRule>(
            ("garden", new ComfortAuraRule { Calm = 0.5, Cells = 8 }),
            ("lounge", new ComfortAuraRule { Calm = 0.5, Cells = 6 }),
            ("library", new ComfortAuraRule { Calm = 0.5, Cells = 6 }),
            ("terrace", new ComfortAuraRule { Calm = 0.5, Cells = 8 })
        );

        /// <summary>Each game minute a library keeps this share of the noise in its own cells, rising back to 1 over the same columns as its calm (guess).</summary>
        public const double LibraryNoiseKeep = 0.7;

        public static readonly SynergyRule[] Synergies = {
            new SynergyRule { Source = "gym", Targets = new List<string> { "condo" }, Levels = 2, Cells = 30, FairPricePercent = 10 },
            new SynergyRule { Source = "daycare", Targets = new List<string> { "condo" }, Levels = 3, Cells = 40, FairPricePercent = 8 },
            new SynergyRule { Source = "spa", Targets = new List<string> { "suite", "double-room" }, Levels = 2, Cells = 30, FairPricePercent = 10 },
            new SynergyRule { Source = "coworking", Targets = new List<string> { "office" }, Levels = 1, Cells = 20, FairPricePercent = 6 },
            new SynergyRule { Source = "terrace", Targets = new List<string> { "condo", "suite" }, Levels = 2, Cells = 20, FairPricePercent = 5 },
            new SynergyRule { Source = "rooftop-pool", Targets = new List<string> { "suite", "double-room", "condo" }, Levels = 3, Cells = 40, FairPricePercent = 10 },
        };

        /// <summary>A viewpoint earns this much a day for each person in the tower...</summary>
        public const double ViewpointPerPerson = 2;

        /// <summary>...up to this much a day.</summary>
        public const double ViewpointMaxDaily = 20000;

        /// <summary>Hotel and business reputation a helipad adds each day.</summary>
        public const double HelipadDailyReputation = 1;

        /// <summary>What a data center earns at 00:00 for the day that ended.</summary>
        public const double DataCenterDailyIncome = 25000;

        /// <summary>The upgrades a unit of each type can buy, level by level.</summary>
        public static readonly JsRecord<UpgradeDefinition[]> UpgradeCatalog = Records.Of<UpgradeDefinition[]>(
            ("security", new[]
                {
                    new UpgradeDefinition { Id = "cameras", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "guards", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "fireSystem", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "accessControl", MaxLevel = 2 },
            }),
            ("obrador", new[]
                {
                    new UpgradeDefinition { Id = "tools", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "storage", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "quietEquipment", MaxLevel = 3 },
            }),
            ("cleaning-room", new[]
                {
                    new UpgradeDefinition { Id = "collectionSpeed", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "staff", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "materials", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "tools", MaxLevel = 3 },
            }),
            ("lobby", new[]
                {
                    new UpgradeDefinition { Id = "plants", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "music", MaxLevel = 3 },
                    new UpgradeDefinition { Id = "lighting", MaxLevel = 3 },
            })
        );

        public static IReadOnlyList<UpgradeDefinition> UpgradesOf(string type) =>
            UpgradeCatalog.TryGetValue(type, out var upgrades) ? upgrades : NoUpgrades;

        /// <summary>The price of the next level of a lobby upgrade, for a lobby of `cells` cells, given the level it has now.</summary>
        public static double LobbyUpgradePrice(double cells, double level)
        {
            var lobby = UnitCatalog["lobby"].Cost;
            var perCell = lobby is PerCellCost perCellCost ? perCellCost.Amount : 0;
            var baseAmount = JsMath.Max(LobbyUpgradeBasePrice, perCell * cells);
            return JsMath.Round(baseAmount * UpgradePriceShare * (level + 1));
        }

        /// <summary>The price of the next level of an upgrade, given the level the unit has now.</summary>
        public static double UpgradePrice(string type, double level)
        {
            var cost = UnitCatalog[type].Cost;
            var baseAmount = cost is PerUnitCost perUnit ? perUnit.Amount : LobbyUpgradeBasePrice;
            return JsMath.Round(baseAmount * UpgradePriceShare * (level + 1));
        }

        private static readonly UpgradeDefinition[] NoUpgrades = new UpgradeDefinition[0];

        private static JsRecord<UnitDefinition> BuildUnitCatalog()
        {
            var catalog = new JsRecord<UnitDefinition>();
            catalog.Set("floor", new UnitDefinition
            {
                Type = "floor",
                Name = "Piso",
                Category = "structure",
                Width = 1,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerCell(500),
                Capacity = null,
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("lobby", new UnitDefinition
            {
                Type = "lobby",
                Name = "Lobby",
                Category = "structure",
                Width = 1,
                Height = UnitHeight.Choice(1, 2, 3),
                Cost = UnitCost.PerCell(5000),
                Capacity = null,
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "lobby-floors" },
                LimitGroup = null,
            });
            catalog.Set("stairs", new UnitDefinition
            {
                Type = "stairs",
                Name = "Escalera",
                Category = "transport",
                Width = 4,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(5000),
                Capacity = null,
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "stairs-and-escalators",
            });
            catalog.Set("escalator", new UnitDefinition
            {
                Type = "escalator",
                Name = "Escalera mec\u00e1nica",
                Category = "transport",
                Width = 8,
                Height = UnitHeight.Fixed(2),
                Cost = UnitCost.PerUnit(20000),
                Capacity = null,
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "stairs-and-escalators",
            });
            catalog.Set("standard-elevator", new UnitDefinition
            {
                Type = "standard-elevator",
                Name = "Ascensor est\u00e1ndar",
                Category = "transport",
                Width = 4,
                Height = UnitHeight.Shaft(30),
                Cost = UnitCost.Shaft(200000, 80000),
                Capacity = new UnitCapacity { Role = "passengers-per-car", People = 21 },
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any", ElevatorStops = "any-floor", MaxCarsPerShaft = 8, MustBeSeparatedFromOtherShafts = true },
                LimitGroup = "elevator-shafts",
            });
            catalog.Set("office", new UnitDefinition
            {
                Type = "office",
                Name = "Oficina",
                Category = "offices-and-housing",
                Width = 9,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(40000),
                Capacity = new UnitCapacity { Role = "office-workers", People = 6 },
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("condo", new UnitDefinition
            {
                Type = "condo",
                Name = "Departamento",
                Category = "offices-and-housing",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(80000),
                Capacity = new UnitCapacity { Role = "residents", People = 3 },
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("fast-food", new UnitDefinition
            {
                Type = "fast-food",
                Name = "Comida r\u00e1pida",
                Category = "commerce-and-entertainment",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(100000),
                Capacity = new UnitCapacity { Role = "customers", People = null },
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "commercial",
            });
            catalog.Set("single-room", new UnitDefinition
            {
                Type = "single-room",
                Name = "Habitaci\u00f3n simple",
                Category = "hotel",
                Width = 4,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(20000),
                Capacity = new UnitCapacity { Role = "hotel-guests", People = 1 },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("double-room", new UnitDefinition
            {
                Type = "double-room",
                Name = "Habitaci\u00f3n doble",
                Category = "hotel",
                Width = 6,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(50000),
                Capacity = new UnitCapacity { Role = "hotel-guests", People = 2 },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("suite", new UnitDefinition
            {
                Type = "suite",
                Name = "Suite",
                Category = "hotel",
                Width = 10,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(150000),
                Capacity = new UnitCapacity { Role = "hotel-guests", People = 2 },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("housekeeping", new UnitDefinition
            {
                Type = "housekeeping",
                Name = "Limpieza",
                Category = "hotel",
                Width = 15,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(50000),
                Capacity = new UnitCapacity { Role = "maids", People = 6 },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("security", new UnitDefinition
            {
                Type = "security",
                Name = "Seguridad",
                Category = "services",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(100000),
                Capacity = new UnitCapacity { Role = "guards", People = SecurityShifts * SecuritySpots },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("service-elevator", new UnitDefinition
            {
                Type = "service-elevator",
                Name = "Ascensor de servicio",
                Category = "transport",
                Width = 4,
                Height = UnitHeight.Shaft(30),
                Cost = UnitCost.Shaft(100000, 50000),
                Capacity = new UnitCapacity { Role = "passengers-per-car", People = 21 },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any", ElevatorStops = "any-floor", MaxCarsPerShaft = 8, MustBeSeparatedFromOtherShafts = true, StaffOnly = true },
                LimitGroup = "elevator-shafts",
            });
            catalog.Set("restaurant", new UnitDefinition
            {
                Type = "restaurant",
                Name = "Restaurante",
                Category = "commerce-and-entertainment",
                Width = 24,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(200000),
                Capacity = new UnitCapacity { Role = "customers", People = null },
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "commercial",
            });
            catalog.Set("retail-shop", new UnitDefinition
            {
                Type = "retail-shop",
                Name = "Local comercial",
                Category = "commerce-and-entertainment",
                Width = 12,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(100000),
                Capacity = new UnitCapacity { Role = "customers", People = null },
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "commercial",
            });
            catalog.Set("cinema", new UnitDefinition
            {
                Type = "cinema",
                Name = "Cine",
                Category = "commerce-and-entertainment",
                Width = 31,
                Height = UnitHeight.Fixed(2),
                Cost = UnitCost.PerUnit(500000),
                Capacity = new UnitCapacity { Role = "audience", People = 120 },
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "entertainment",
            });
            catalog.Set("party-hall", new UnitDefinition
            {
                Type = "party-hall",
                Name = "Sal\u00f3n de fiestas",
                Category = "commerce-and-entertainment",
                Width = 24,
                Height = UnitHeight.Fixed(2),
                Cost = UnitCost.PerUnit(100000),
                Capacity = new UnitCapacity { Role = "party-guests", People = 50 },
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "entertainment",
            });
            catalog.Set("express-elevator", new UnitDefinition
            {
                Type = "express-elevator",
                Name = "Ascensor expreso",
                Category = "transport",
                Width = 6,
                Height = UnitHeight.Shaft(null),
                Cost = UnitCost.Shaft(600000, 250000),
                Capacity = new UnitCapacity { Role = "passengers-per-car", People = 42 },
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any", ElevatorStops = "basements-main-and-sky-lobbies", MaxCarsPerShaft = 8, MustBeSeparatedFromOtherShafts = true },
                LimitGroup = "elevator-shafts",
            });
            catalog.Set("medical-center", new UnitDefinition
            {
                Type = "medical-center",
                Name = "Centro m\u00e9dico",
                Category = "services",
                Width = 26,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(500000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = "medical",
            });
            catalog.Set("parking-ramp", new UnitDefinition
            {
                Type = "parking-ramp",
                Name = "Rampa de estacionamiento",
                Category = "services",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(50000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "basement" },
                LimitGroup = null,
            });
            catalog.Set("parking-space", new UnitDefinition
            {
                Type = "parking-space",
                Name = "Cochera",
                Category = "services",
                Width = 4,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(3000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "basement" },
                LimitGroup = "parking",
            });
            catalog.Set("recycling-center", new UnitDefinition
            {
                Type = "recycling-center",
                Name = "Centro de reciclaje",
                Category = "services",
                Width = 25,
                Height = UnitHeight.Fixed(2),
                Cost = UnitCost.PerUnit(500000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "basement", MustTouchExistingSameUnit = true },
                LimitGroup = null,
            });
            catalog.Set("subway-station", new UnitDefinition
            {
                Type = "subway-station",
                Name = "Estaci\u00f3n de subte",
                Category = "services",
                Width = 30,
                Height = UnitHeight.Fixed(3),
                Cost = UnitCost.PerUnit(3000000),
                Capacity = null,
                UnlockStars = 4,
                Placement = new PlacementFlags { Zone = "lowest-basement" },
                LimitGroup = "subway",
            });
            catalog.Set("cathedral", new UnitDefinition
            {
                Type = "cathedral",
                Name = "Catedral",
                Category = "services",
                Width = 28,
                Height = UnitHeight.Fixed(4),
                Cost = UnitCost.PerUnit(35000000),
                Capacity = new UnitCapacity { Role = "wedding-guests", People = 40 },
                UnlockStars = 5,
                Placement = new PlacementFlags { Zone = "above-top-floor" },
                LimitGroup = "cathedral",
            });
            catalog.Set("obrador", new UnitDefinition
            {
                Type = "obrador",
                Name = "Obrador",
                Category = "services",
                Width = 15,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(80000),
                Capacity = new UnitCapacity { Role = "builders", People = PeopleSchedules.BuilderCrewSize },
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("cleaning-room", new UnitDefinition
            {
                Type = "cleaning-room",
                Name = "Cuarto de limpieza",
                Category = "services",
                Width = 15,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(60000),
                Capacity = new UnitCapacity { Role = "cleaners", People = PeopleSchedules.CleanerCrewSize },
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("garden", new UnitDefinition
            {
                Type = "garden",
                Name = "Jard\u00edn",
                Category = "services",
                Width = 12,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(60000),
                Capacity = null,
                UnlockStars = 1,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("lounge", new UnitDefinition
            {
                Type = "lounge",
                Name = "Sala de estar",
                Category = "services",
                Width = 10,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(80000),
                Capacity = null,
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("library", new UnitDefinition
            {
                Type = "library",
                Name = "Biblioteca",
                Category = "services",
                Width = 15,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(150000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("gym", new UnitDefinition
            {
                Type = "gym",
                Name = "Gimnasio",
                Category = "services",
                Width = 15,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(150000),
                Capacity = null,
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("daycare", new UnitDefinition
            {
                Type = "daycare",
                Name = "Guarder\u00eda",
                Category = "services",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(200000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("spa", new UnitDefinition
            {
                Type = "spa",
                Name = "Spa",
                Category = "services",
                Width = 10,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(300000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "above-ground" },
                LimitGroup = null,
            });
            catalog.Set("coworking", new UnitDefinition
            {
                Type = "coworking",
                Name = "Coworking",
                Category = "services",
                Width = 12,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(120000),
                Capacity = null,
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "any" },
                LimitGroup = null,
            });
            catalog.Set("data-center", new UnitDefinition
            {
                Type = "data-center",
                Name = "Centro de datos",
                Category = "services",
                Width = 26,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(800000),
                Capacity = null,
                UnlockStars = 4,
                Placement = new PlacementFlags { Zone = "basement" },
                LimitGroup = null,
            });
            catalog.Set("terrace", new UnitDefinition
            {
                Type = "terrace",
                Name = "Terraza",
                Category = "services",
                Width = 12,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(80000),
                Capacity = null,
                UnlockStars = 2,
                Placement = new PlacementFlags { Zone = "rooftop" },
                LimitGroup = null,
            });
            catalog.Set("viewpoint", new UnitDefinition
            {
                Type = "viewpoint",
                Name = "Mirador",
                Category = "services",
                Width = 10,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(250000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "rooftop" },
                LimitGroup = null,
            });
            catalog.Set("rooftop-pool", new UnitDefinition
            {
                Type = "rooftop-pool",
                Name = "Pileta",
                Category = "services",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(400000),
                Capacity = null,
                UnlockStars = 3,
                Placement = new PlacementFlags { Zone = "rooftop" },
                LimitGroup = null,
            });
            catalog.Set("helipad", new UnitDefinition
            {
                Type = "helipad",
                Name = "Helipuerto",
                Category = "services",
                Width = 16,
                Height = UnitHeight.Fixed(1),
                Cost = UnitCost.PerUnit(1200000),
                Capacity = null,
                UnlockStars = 4,
                Placement = new PlacementFlags { Zone = "rooftop" },
                LimitGroup = null,
            });
            return catalog;
        }
    }
}
