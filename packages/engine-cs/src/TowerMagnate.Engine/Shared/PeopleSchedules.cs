using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of people-schedules.ts: daily time windows and crews, in minutes since midnight.</summary>
    public static class PeopleSchedules
    {
        private static double Minutes(double hours, double minute = 0) => hours * 60 + minute;

        /// <summary>Office workers, weekdays only (people spec 6.1).</summary>
        public static readonly WindowPart[] OfficeWorkerArrival =
        {
            new WindowPart((7 * 60 + 30), (8 * 60), 20),
            new WindowPart((8 * 60), (9 * 60), 60),
            new WindowPart((9 * 60), (9 * 60 + 30), 20),
        };

        public static readonly WindowPart[] OfficeWorkerLunchDeparture =
        {
            new WindowPart((12 * 60), (12 * 60 + 30), 50),
            new WindowPart((12 * 60 + 30), (13 * 60), 35),
            new WindowPart((13 * 60), (13 * 60 + 30), 15),
        };

        public static readonly WindowPart[] OfficeWorkerLeave =
        {
            new WindowPart((17 * 60), (17 * 60 + 30), 40),
            new WindowPart((17 * 60 + 30), (18 * 60), 30),
            new WindowPart((18 * 60), (18 * 60 + 30), 20),
            new WindowPart((18 * 60 + 30), (19 * 60), 10),
        };

        public const double OfficeWorkerLunchChance = 0.8;

        public const double FastFoodLunchMinutes = 30;

        /// <summary>Venues the engine can send a person to, with opening hours in minutes since midnight.</summary>
        public static readonly VenueHours FastFoodHours = new VenueHours { Open = 480, Close = 1200 };

        /// <summary>People inside a fast food at once; a venue is full at this count (people spec 11.2).</summary>
        public const double FastFoodCapacity = 40;

        /// <summary>Candidates drawn when a person picks a venue (people spec 5).</summary>
        public const double VenueCandidatesDrawn = 3;

        /// <summary>A required trip with no route is tried again after this many steps (people spec 4).</summary>
        public const double RouteRetrySteps = 720;

        /// <summary>Venue crews: how many staff each commercial unit needs, how many black garbage bags its closing leaves, and its opening hours in minutes since midnight.</summary>
        public static readonly JsRecord<VenueStaffEntry> VenueStaff = Records.Of<VenueStaffEntry>(
            ("retail-shop", new VenueStaffEntry(3, 0, 600, 1200)),
            ("fast-food", new VenueStaffEntry(4, 3, 480, 1200)),
            ("restaurant", new VenueStaffEntry(6, 5, 1020, 1380)),
            ("cinema", new VenueStaffEntry(5, 10, 840, 1260)),
            ("party-hall", new VenueStaffEntry(4, 4, 780, 1020))
        );

        /// <summary>What a new fast food uses until the player sets other hours.</summary>
        public static readonly VenueHours DefaultFastFoodHours = new VenueHours { Open = 8, Close = 20 };

        /// <summary>Whole hours a fast food can open or close at, `close` after `open`.</summary>
        public static bool IsValidVenueHours(VenueHours hours) =>
            IsInteger(hours.Open) &&
            IsInteger(hours.Close) &&
            hours.Open >= 0 &&
            hours.Close <= 24 &&
            hours.Close > hours.Open;

        private static bool IsInteger(double value) => !double.IsInfinity(value) && Math.Floor(value) == value;

        /// <summary>
        /// Opening and closing minute of the day of a staffed venue. A fast food uses the hours the
        /// player set; every other venue uses its listed hours.
        /// </summary>
        public static VenueHours VenueHoursOf(string type, VenueHours? hours)
        {
            if (type == "fast-food" && hours != null)
            {
                return new VenueHours { Open = Minutes(hours.Open), Close = Minutes(hours.Close) };
            }
            var listed = VenueStaff[type];
            return new VenueHours { Open = listed.Open, Close = listed.Close };
        }

        /// <summary>A fast food closes up to this many minutes before or after its listed closing time.</summary>
        public const double FastFoodClosingMarginMinutes = 5;

        /// <summary>
        /// The minute of the day a venue closes on a given day. Fast foods close a few minutes early or
        /// late, a different amount for each unit and day, worked out from the unit id and the day number
        /// so it needs no stored state. Other venues close at their listed time.
        /// </summary>
        public static double ClosingMinute(string type, double listedClose, string unitId, double day)
        {
            if (type != "fast-food") return listedClose;
            uint hash = 2166136261;
            var text = unitId + ":" + JsNumber.ToJsString(day);
            for (var i = 0; i < text.Length; i++)
            {
                // JS iterates a string by code point and reads the first UTF-16 unit of each.
                var code = text[i];
                if (char.IsHighSurrogate(code) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
                hash = unchecked((uint)JsMath.Imul((int)(hash ^ code), 16777619));
            }
            var span = 2 * FastFoodClosingMarginMinutes + 1;
            var closing = listedClose + ((hash >> 8) % span) - FastFoodClosingMarginMinutes;
            return JsMath.Min(closing, 24 * 60);
        }

        /// <summary>No new customer comes in during the last minutes before closing; the ones inside stay until their visit ends.</summary>
        public const double CustomerLastEntryMinutes = 15;

        /// <summary>Staff reach their venue between this many minutes before it opens.</summary>
        public static readonly FromTo StaffEarlyArrival = new FromTo(30, 60);

        /// <summary>Where the garbage pile stands, as a fraction of the venue's width from its left edge.</summary>
        public const double GarbagePilePosition = 0.75;

        /// <summary>Residents (people spec 7), shares as fractions.</summary>
        public const double ResidentWorkdayChance = 0.7;

        public static readonly WindowPart[] ResidentLeave =
        {
            new WindowPart((6 * 60 + 30), (7 * 60 + 30), 30),
            new WindowPart((7 * 60 + 30), (8 * 60 + 30), 50),
            new WindowPart((8 * 60 + 30), (9 * 60), 20),
        };

        public static readonly WindowPart[] ResidentReturn =
        {
            new WindowPart((17 * 60), (18 * 60), 30),
            new WindowPart((18 * 60), (19 * 60), 35),
            new WindowPart((19 * 60), (20 * 60), 25),
            new WindowPart((20 * 60), (21 * 60), 10),
        };

        /// <summary>Sleep of residents (sleep cycle design).</summary>
        public static readonly WindowPart[] ResidentBed =
        {
            new WindowPart((22 * 60), (24 * 60 + 30), 100),
        };

        public static readonly WindowPart[] ResidentWeekendBed =
        {
            new WindowPart((22 * 60), (26 * 60 + 30), 100),
        };

        /// <summary>Wake time as a minute of the day; the weekend window is the mornings of Saturday and Sunday.</summary>
        public static readonly WindowPart[] ResidentWake =
        {
            new WindowPart((5 * 60 + 30), (7 * 60 + 30), 100),
        };

        public static readonly WindowPart[] ResidentWeekendWake =
        {
            new WindowPart((5 * 60 + 30), (9 * 60 + 30), 100),
        };

        /// <summary>After waking, nothing starts for a uniform number of minutes in this range.</summary>
        public static readonly MinMax WakeDelayMinutes = new MinMax(20, 40);

        /// <summary>A resident works on Saturday with this chance, using the weekday leave and return windows.</summary>
        public const double ResidentSaturdayWorkdayChance = 0.3;

        /// <summary>Before this minute of the day a bed time still belongs to the night that began the day before.</summary>
        public const double NightPivotMinute = (4 * 60);

        public const double ResidentWeekdayShoppingChance = 0.6;

        public static readonly WindowPart[] ResidentWeekdayShopping =
        {
            new WindowPart((10 * 60), (13 * 60), 40),
            new WindowPart((13 * 60), (17 * 60), 60),
        };

        public const double ResidentWeekdayDinnerChance = 0.15;

        public static readonly WindowPart[] ResidentWeekdayDinner =
        {
            new WindowPart((19 * 60 + 30), (21 * 60), 100),
        };

        public const double ResidentWeekendMorningChance = 0.6;

        public static readonly WindowPart[] ResidentWeekendMorning =
        {
            new WindowPart((10 * 60), (11 * 60), 40),
            new WindowPart((11 * 60), (12 * 60), 60),
        };

        public const double ResidentWeekendAfternoonChance = 0.6;

        public static readonly WindowPart[] ResidentWeekendAfternoon =
        {
            new WindowPart((14 * 60), (16 * 60), 50),
            new WindowPart((16 * 60), (18 * 60), 50),
        };

        public const double ResidentWeekendDinnerChance = 0.25;

        public static readonly WindowPart[] ResidentWeekendDinner =
        {
            new WindowPart((19 * 60), (21 * 60), 100),
        };

        /// <summary>A shopping or snack trip goes to a retail shop with this chance, otherwise to a fast food.</summary>
        public const double ResidentRetailTripChance = 0.6;

        public static readonly JsRecord<double> VenueVisitMinutes = Records.Of<double>(
            ("fast-food", 45),
            ("restaurant", 60),
            ("retail-shop", 45)
        );

        public static readonly JsRecord<double> VenueCapacity = Records.Of<double>(
            ("fast-food", 40),
            ("restaurant", 40),
            ("retail-shop", 25)
        );

        public static readonly JsRecord<VenueHours> VenueHours = Records.Of<VenueHours>(
            ("fast-food", new VenueHours { Open = 480, Close = 1200 }),
            ("restaurant", new VenueHours { Open = 1020, Close = 1380 }),
            ("retail-shop", new VenueHours { Open = 600, Close = 1200 })
        );

        /// <summary>When outside customers appear at each kind of venue (people spec 11.1).</summary>
        public static readonly JsRecord<WindowPart[]> CustomerArrival = Records.Of<WindowPart[]>(
            ("fast-food", new[]
                {
                    new WindowPart(480, 660, 20),
                    new WindowPart(660, 840, 50),
                    new WindowPart(840, 1020, 15),
                    new WindowPart(1020, 1170, 15),
            }),
            ("restaurant", new[]
                {
                    new WindowPart(1020, 1140, 35),
                    new WindowPart(1140, 1260, 50),
                    new WindowPart(1260, 1350, 15),
            }),
            ("retail-shop", new[]
                {
                    new WindowPart(600, 720, 20),
                    new WindowPart(720, 900, 30),
                    new WindowPart(900, 1170, 50),
            })
        );

        /// <summary>How long an outside customer stays inside the venue (people spec 11.2).</summary>
        public static readonly JsRecord<double> CustomerStayMinutes = Records.Of<double>(
            ("fast-food", 30),
            ("restaurant", 60),
            ("retail-shop", 45)
        );

        /// <summary>Minutes around a cinema show start at which its audience appears (people spec 12), negative = before.</summary>
        public static readonly WindowPart[] CinemaAudienceArrival =
        {
            new WindowPart(-60, -30, 40),
            new WindowPart(-30, 0, 60),
        };

        /// <summary>Someone who reaches the cinema up to this many minutes after the show starts still goes in.</summary>
        public const double CinemaLateEntryMinutes = 15;

        /// <summary>When the guests of the party hall appear (people spec 13).</summary>
        public static readonly WindowPart[] PartyGuestArrival =
        {
            new WindowPart((12 * 60), (12 * 60 + 30), 30),
            new WindowPart((12 * 60 + 30), (13 * 60), 50),
            new WindowPart((13 * 60), (13 * 60 + 30), 20),
        };

        /// <summary>A guest who reaches the party hall at this minute of the day or later does not go in.</summary>
        public const double PartyHallEntryCloses = (15 * 60);

        /// <summary>Outside customers a day before the other factors (people spec 11.3).</summary>
        public static readonly JsRecord<WeekdayWeekend> OutsideCustomerBase = Records.Of<WeekdayWeekend>(
            ("fast-food", new WeekdayWeekend(20, 30)),
            ("restaurant", new WeekdayWeekend(20, 30)),
            ("retail-shop", new WeekdayWeekend(20, 25))
        );

        /// <summary>Price factor of a retail shop's outside customers; food venues always use 1.</summary>
        public static readonly JsRecord<double> RetailPriceCustomerFactor = Records.Of<double>(
            ("high", 0.7),
            ("normal", 1),
            ("low", 1.2),
            ("minimum", 1.4)
        );

        /// <summary>Outside visitors are multiplied by this when the tower has a subway station.</summary>
        public const double SubwayVisitorFactor = 1.2;

        /// <summary>Chance that an outside trip uses the subway entrance when the tower has a station (people spec 3).</summary>
        public const double SubwayEntranceChance = 0.25;

        /// <summary>Weight of a retail shop when a person draws venue candidates (people spec 5).</summary>
        public static readonly JsRecord<double> RetailPriceAttraction = Records.Of<double>(
            ("high", 0.5),
            ("normal", 1),
            ("low", 1.5),
            ("minimum", 2)
        );

        /// <summary>Hours of the day (whole hours, inclusive) at which vacant units roll for a prospect.</summary>
        public static readonly FirstLast ProspectRollHours = new FirstLast(8, 18);

        /// <summary>Chance per roll that a vacant unit gets a prospect, by price level (people spec 18).</summary>
        public static readonly JsRecord<double> ProspectChance = Records.Of<double>(
            ("high", 0.1),
            ("normal", 0.2),
            ("low", 0.3),
            ("minimum", 0.4)
        );

        /// <summary>Guests of one wedding attempt, the cathedral's capacity (people spec 2).</summary>
        public const double WeddingGuests = 40;

        /// <summary>When wedding guests appear at the street entrance on an attempt day (people spec 15).</summary>
        public static readonly WindowPart[] WeddingGuestArrival =
        {
            new WindowPart((8 * 60), (9 * 60), 40),
            new WindowPart((9 * 60), (10 * 60), 40),
            new WindowPart((10 * 60), (10 * 60 + 30), 20),
        };

        /// <summary>The last guest must be inside the cathedral before this minute of the day (stars spec 7.2).</summary>
        public const double WeddingDeadlineMinute = (12 * 60 + 30);

        /// <summary>Every wedding guest leaves the tower at this minute of the day (people spec 15).</summary>
        public const double WeddingGuestsLeaveMinute = (15 * 60);

        /// <summary>Every room that can take a booking rolls once at this minute of the day.</summary>
        public const double HotelBookingRollMinute = (12 * 60);

        /// <summary>A room that becomes clean before this minute rolls for a booking at once.</summary>
        public const double HotelLateRollBeforeMinute = (21 * 60);

        /// <summary>Arrival of a party booked by the 12:00 roll.</summary>
        public static readonly WindowPart[] HotelNoonArrival =
        {
            new WindowPart((13 * 60), (17 * 60), 25),
            new WindowPart((17 * 60), (21 * 60), 55),
            new WindowPart((21 * 60), (22 * 60), 20),
        };

        /// <summary>No party arrives before this minute, whatever time it was booked.</summary>
        public const double HotelFirstArrivalMinute = (13 * 60);

        /// <summary>A party booked after 12:00 arrives at least this long after the roll.</summary>
        public const double HotelLateArrivalDelayMinutes = 30;

        /// <summary>No party arrives at or after this minute.</summary>
        public const double HotelLastArrivalMinute = (22 * 60);

        /// <summary>A party with nobody in the room at this minute gives up.</summary>
        public const double HotelGiveUpMinute = (23 * 60);

        /// <summary>Evening outing on the check-in day: a uniform minute from check-in plus the delay to the end.</summary>
        public const double HotelCheckInOutingChance = 0.4;

        public const double HotelCheckInOutingDelayMinutes = 30;

        public const double HotelOutingEndMinute = (21 * 60 + 30);

        /// <summary>Between 10:00 and 13:00 every room is empty so that the maids can work, so every guest whose stay goes on is out of the room for the day.</summary>
        public const double HotelDayOutChance = 1;

        public static readonly WindowPart[] HotelDayOutLeave =
        {
            new WindowPart((7 * 60 + 30), (10 * 60), 100),
        };

        public static readonly WindowPart[] HotelDayOutReturn =
        {
            new WindowPart((13 * 60), (20 * 60), 100),
        };

        public const double HotelEveningOutingChance = 0.4;

        public static readonly WindowPart[] HotelEveningOuting =
        {
            new WindowPart((19 * 60), HotelOutingEndMinute, 100),
        };

        /// <summary>Minutes before its check-out time that a guest on the last day leaves the room.</summary>
        public const double HotelCheckOutLeaveBeforeMinutes = 10;

        /// <summary>Hotel guests go to bed and wake in these windows every day of the week.</summary>
        public static readonly WindowPart[] HotelBed =
        {
            new WindowPart((22 * 60), (24 * 60), 100),
        };

        /// <summary>Early enough that a guest is up before the earliest check-out time, 07:00.</summary>
        public static readonly WindowPart[] HotelWake =
        {
            new WindowPart((5 * 60), (6 * 60 + 30), 100),
        };

        /// <summary>A guest never goes to bed sooner than this after arriving.</summary>
        public const double HotelBedAfterArrivalMinutes = 30;

        /// <summary>The VIP (people spec 9).</summary>
        public static readonly WindowPart[] VipArrival =
        {
            new WindowPart((17 * 60), (19 * 60), 50),
            new WindowPart((19 * 60), (21 * 60), 50),
        };

        public static readonly WindowPart[] VipLeave =
        {
            new WindowPart((8 * 60), (9 * 60), 50),
            new WindowPart((9 * 60), (10 * 60), 50),
        };

        /// <summary>Where a guest goes on an outing, in percent, highest first.</summary>
        public static readonly VenueWeight[] HotelOutingVenues = {
            new VenueWeight("restaurant", 50),
            new VenueWeight("fast-food", 25),
            new VenueWeight("retail-shop", 25),
        };

        /// <summary>The maids of every housekeeping unit come in from the street at this minute of the day.</summary>
        public const double MaidAppearMinute = (6 * 60);

        /// <summary>The shift ends at this minute: the maids change back in the room and walk out to the street.</summary>
        public const double MaidLeaveMinute = (17 * 60);

        /// <summary>A maid may ask for a room from this minute of the day.</summary>
        public const double CleaningStartFromMinute = (6 * 60);

        /// <summary>A cleaning starts only before this minute. One that started before it is finished even past the end of the shift.</summary>
        public const double CleaningStartBeforeMinute = (17 * 60);

        /// <summary>Changing between civilian clothes and the uniform takes this many steps, inside the unit.</summary>
        public const double ChangeClothesSteps = 2;

        /// <summary>One cleaning, for single rooms, double rooms and suites alike.</summary>
        public const double CleaningMinutes = 30;

        /// <summary>An idle maid asks again at every multiple of this many minutes.</summary>
        public const double MaidRetryMinutes = 5;

        /// <summary>Infestation (hotel spec 7). The daily check runs at 00:00.</summary>
        public const double InfestationCheckMinute = (0 * 60);

        /// <summary>Daily checks that find a room dirty before it becomes infested: more than 3 days in a row.</summary>
        public const double InfestationDirtyChecks = 4;

        /// <summary>Construction crews (construction spec). Builders work Monday to Saturday between these minutes.</summary>
        public const double BuilderWorkStartMinute = (8 * 60);

        public const double BuilderWorkEndMinute = (17 * 60);

        /// <summary>A crew does not come for a site placed less than this long before the work day ends.</summary>
        public const double BuilderLastStartMinutes = 60;

        /// <summary>Builders in one crew.</summary>
        public const double BuilderCrewSize = 5;

        /// <summary>Minutes an obrador's builder stands in the obrador to change, on the way in and on the way out (service-units 2.5).</summary>
        public const double BuilderChangeMinutes = 5;

        /// <summary>Each level of an obrador's tools upgrade adds this share of a point a minute per builder (service-units 2.1).</summary>
        public const double BuilderToolsBonus = 0.2;

        /// <summary>Each level of an obrador's quiet equipment takes this share off the noise of its crew's site.</summary>
        public const double BuilderQuietShare = 0.2;

        /// <summary>Cleaners a cleaning room sends out each day before any staff upgrade (service-units 2.2).</summary>
        public const double CleanerCrewSize = 3;

        /// <summary>Each level of a cleaning room's staff upgrade adds this many cleaners.</summary>
        public const double CleanerStaffBonus = 2;

        /// <summary>Minute of the day the first cleaners' shift starts, every day of the week.</summary>
        public const double CleanerShiftStartMinute = 6 * 60;

        /// <summary>Length of one cleaners' shift; at its end the crew walks back to change and leaves.</summary>
        public const double CleanerShiftMinutes = 8 * 60;

        /// <summary>No crew comes in for a shift this many minutes or less before the shift ends.</summary>
        public const double CleanerLastStartMinutes = 60;

        /// <summary>Minutes a cleaner stands in the cleaning room to change, on the way in and on the way out.</summary>
        public const double CleanerChangeMinutes = 5;

        /// <summary>Dirt a cleaner takes off each cell it cleans in a game minute, before upgrades.</summary>
        public const double CleanerDirtMinute = 1;

        /// <summary>Each level of collection speed adds this share to the dirt a cleaner takes off a minute.</summary>
        public const double CleanerSpeedShare = 0.25;

        /// <summary>A cell with less dirt than this is not worth walking to, and a cleaner stops cleaning there.</summary>
        public const double CleanerMinDirt = 0.5;

        /// <summary>A cleaner ranks a dirty cell by its dirt divided by 1 plus these weights times its distance from the cleaning room: levels away and columns away.</summary>
        public const double CleanerLevelWeight = 0.1;

        public const double CleanerColumnWeight = 0.005;

        /// <summary>A cleaner stays at most this many minutes on one spot before choosing again.</summary>
        public const double CleanerSpotMinutes = 30;

        /// <summary>Minutes a cleaner with nothing to clean waits in the room before looking again.</summary>
        public const double CleanerIdleMinutes = 10;

        /// <summary>Doctors of a medical center (service-units 2.8): two 12-hour shifts of four.</summary>
        public const double DoctorShifts = 2;

        public const double DoctorShiftHours = 12;

        public const double DoctorsPerShift = 4;

        /// <summary>The day shift starts at this hour; the night shift starts 12 hours later.</summary>
        public const double DoctorDayShiftHour = 8;

        /// <summary>A doctor walks in from the street this long before the shift starts.</summary>
        public const double DoctorArrivalLeadMinutes = 60;

        /// <summary>A doctor whose relief has not arrived goes home anyway this long after the shift ends.</summary>
        public const double DoctorReliefGraceMinutes = 120;

        /// <summary>Minutes a doctor stands in the medical center to change, on the way in and on the way out.</summary>
        public const double DoctorChangeMinutes = 5;
    }
}
