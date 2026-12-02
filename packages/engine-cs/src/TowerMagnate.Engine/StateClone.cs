using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// A deep copy of a tower, written out type by type. It gives the same state as a trip through the
    /// save format (every object copied, nothing shared, records in the same key order, numbers bit for
    /// bit), in a few milliseconds instead of half a second on a 15,000-person tower. A command runs on
    /// such a copy (step.ts `cloneState`). StateCloneTests fails when a state type gains a property this
    /// file does not copy.
    /// </summary>
    internal static class StateClone
    {
        public static TowerState Clone(TowerState s) => new TowerState
        {
            SchemaVersion = s.SchemaVersion,
            Step = s.Step,
            Rng = new RngState { A = s.Rng.A, B = s.Rng.B, C = s.Rng.C, D = s.Rng.D },
            NextId = s.NextId,
            Money = s.Money,
            Stars = s.Stars,
            Units = CopyRecord(s.Units, CopyUnit),
            Sites = CopyRecord(s.Sites, CopySite),
            Transports = CopyRecord(s.Transports, CopyTransport),
            Shafts = CopyRecord(s.Shafts, CopyShaft),
            Grid = CopyGrid(s.Grid),
            People = CopyPool(s.People),
            TripLedger = CopyRecord(s.TripLedger, CopyNumbers),
            Heat = s.Heat == null ? null : new HeatMaps
            {
                Noise = CopyRecord(s.Heat.Noise, CopyNumbers),
                Dirt = CopyRecord(s.Heat.Dirt, CopyNumbers),
                Cars = CopyRecord(s.Heat.Cars, CopyNumbers),
            },
            Lobbies = s.Lobbies == null ? null : CopyRecord(s.Lobbies, CopyLobbyUpgrades),
            UnitLedger = CopyRecord(s.UnitLedger, CopyNumbers),
            Ledger = new Ledger
            {
                CurrentWeek = CopyRecord(s.Ledger.CurrentWeek, CopyTotals),
                PreviousWeek = CopyRecord(s.Ledger.PreviousWeek, CopyTotals),
                Today = s.Ledger.Today == null ? null : CopyTotals(s.Ledger.Today),
                Yesterday = s.Ledger.Yesterday == null ? null : CopyTotals(s.Ledger.Yesterday),
            },
            ActiveEvents = CopyList(s.ActiveEvents, CopyActiveEvent),
            ClosedDecisions = new List<string>(s.ClosedDecisions),
            Notices = CopyList(s.Notices, CopyNotice),
            NewsSent = CopyValues(s.NewsSent),
            TreasureLevels = new List<double>(s.TreasureLevels),
            StarsPending = s.StarsPending,
            VipApproved = s.VipApproved,
            VipVisit = s.VipVisit == null ? null : new VipVisit
            {
                Id = s.VipVisit.Id,
                Day = s.VipVisit.Day,
                StartedAtStars = s.VipVisit.StartedAtStars,
                UnitId = s.VipVisit.UnitId,
                PersonId = s.VipVisit.PersonId,
                Outcome = s.VipVisit.Outcome,
            },
            VipDryDays = s.VipDryDays,
            LastMedicalFailureStep = s.LastMedicalFailureStep,
            LastParkingFailureStep = s.LastParkingFailureStep,
            MedicalDay = new MedicalDay
            {
                Day = s.MedicalDay.Day,
                Visits = CopyValues(s.MedicalDay.Visits),
                Noticed = new List<string>(s.MedicalDay.Noticed),
            },
            Parking = new ParkingState
            {
                Spaces = CopyValues(s.Parking.Spaces),
                ParkedAt = CopyValues(s.Parking.ParkedAt),
                Price = s.Parking.Price,
                NoticeDay = s.Parking.NoticeDay,
                Noticed = new List<string>(s.Parking.Noticed),
            },
            Wedding = s.Wedding == null ? null : new WeddingAttempt
            {
                Day = s.Wedding.Day,
                Cathedral = s.Wedding.Cathedral,
                Arrivals = new List<double>(s.Wedding.Arrivals),
                Inside = s.Wedding.Inside,
                Outcome = s.Wedding.Outcome,
            },
            LastWeddingDay = s.LastWeddingDay,
            Progress = s.Progress == null ? null : CopyProgress(s.Progress),
        };

        // Records and lists

        /// <summary>A new record with a copy of each value, set in the source's key order.</summary>
        private static JsRecord<T> CopyRecord<T>(JsRecord<T> source, Func<T, T> copy) => source.Copy(copy);

        /// <summary>A record of numbers or texts, which need no copy of their own.</summary>
        private static JsRecord<T> CopyValues<T>(JsRecord<T> source) => source.Copy(Same<T>.Value);

        private static class Same<T>
        {
            public static readonly Func<T, T> Value = value => value;
        }

        private static List<T> CopyList<T>(List<T> source, Func<T, T> copy)
        {
            var list = new List<T>(source.Count);
            foreach (var item in source) list.Add(copy(item));
            return list;
        }

        private static List<double> CopyNumbers(List<double> source) => new List<double>(source);

        // Units and sites

        private static Unit CopyUnit(Unit u) => new Unit
        {
            Id = u.Id,
            Type = u.Type,
            X = u.X,
            Level = u.Level,
            Name = u.Name,
            Price = u.Price,
            Appraisal = u.Appraisal,
            Listed = u.Listed,
            Enabled = u.Enabled,
            ActiveToday = u.ActiveToday,
            Hours = u.Hours == null ? null : new VenueHours { Open = u.Hours.Open, Close = u.Hours.Close },
            Paid = u.Paid,
            PlacedAtStep = u.PlacedAtStep,
            Money = u.Money == null ? null : new UnitLedger
            {
                CurrentWeek = CopyRecord(u.Money.CurrentWeek, CopyTotals),
                PreviousWeek = CopyRecord(u.Money.PreviousWeek, CopyTotals),
            },
            Used = u.Used,
            Lease = u.Lease == null ? null : new Lease
            {
                AnchorStep = u.Lease.AnchorStep,
                NextDueStep = u.Lease.NextDueStep,
                WeekVisits = u.Lease.WeekVisits,
                Rent = u.Lease.Rent,
            },
            Hotel = u.Hotel == null ? null : CopyHotelRoom(u.Hotel),
            Sale = u.Sale == null ? null : new CondoSale
            {
                Price = u.Sale.Price,
                AnchorStep = u.Sale.AnchorStep,
                NextEvaluationStep = u.Sale.NextEvaluationStep,
            },
            Evaluation = u.Evaluation,
            Venue = u.Venue == null ? null : CopyVenueDay(u.Venue),
            Upgrades = u.Upgrades == null ? null : CopyValues(u.Upgrades),
            Look = u.Look,
        };

        private static HotelRoom CopyHotelRoom(HotelRoom h)
        {
            var room = new HotelRoom
            {
                State = h.State,
                StayEndStep = h.StayEndStep,
                CheckInStep = h.CheckInStep,
                PaidRatio = h.PaidRatio,
                ArrivalStep = h.ArrivalStep,
                RollDue = h.RollDue,
                DirtyChecks = h.DirtyChecks,
            };
            // A stay rate that was never set stays unset, so it is still left out of the save.
            if (h.StayRateSpecified) room.StayRate = h.StayRate;
            return room;
        }

        private static VenueDay CopyVenueDay(VenueDay v) => new VenueDay
        {
            Visits = v.Visits,
            EveningShowVisits = v.EveningShowVisits,
            Yesterday = v.Yesterday == null ? null : new VenueYesterday { Visits = v.Yesterday.Visits, Result = v.Yesterday.Result },
            CountToday = v.CountToday,
            PreviousDayCount = v.PreviousDayCount,
            StressSum = v.StressSum,
            StressTrips = v.StressTrips,
            Customers = new List<double>(v.Customers),
            FilmChangedAtStep = v.FilmChangedAtStep,
            Garbage = v.Garbage,
            GarbageDay = v.GarbageDay,
            Hourly = v.Hourly == null ? null : new List<double>(v.Hourly),
            PastHourly = v.PastHourly == null ? null : CopyList(v.PastHourly, CopyNumbers),
        };

        private static ConstructionSite CopySite(ConstructionSite c) => new ConstructionSite
        {
            Id = c.Id,
            Type = c.Type,
            X = c.X,
            Level = c.Level,
            Paid = c.Paid,
            PlacedAtStep = c.PlacedAtStep,
            Points = c.Points,
            Listed = c.Listed,
            Price = c.Price,
            Priority = c.Priority,
        };

        private static CategoryTotals CopyTotals(CategoryTotals t) => new CategoryTotals { Income = t.Income, Expense = t.Expense };

        // Transport

        private static Transport CopyTransport(Transport t) => new Transport
        {
            Id = t.Id,
            Type = t.Type,
            X = t.X,
            Level = t.Level,
            Paid = t.Paid,
            PlacedAtStep = t.PlacedAtStep,
        };

        private static Shaft CopyShaft(Shaft s) => new Shaft
        {
            Id = s.Id,
            Type = s.Type,
            X = s.X,
            Bottom = s.Bottom,
            Top = s.Top,
            Cars = CopyList(s.Cars, CopyCar),
            Stops = new List<double>(s.Stops),
            Schedule = new ShaftSchedule { Weekday = CopyList(s.Schedule.Weekday, CopyBand), Weekend = CopyList(s.Schedule.Weekend, CopyBand) },
            Queues = CopyRecord(s.Queues, CopyStopQueues),
            Paid = s.Paid,
            PlacedAtStep = s.PlacedAtStep,
            Disabled = s.Disabled,
        };

        private static ElevatorCar CopyCar(ElevatorCar c) => new ElevatorCar
        {
            HomeLevel = c.HomeLevel,
            Level = c.Level,
            Riders = new List<string>(c.Riders),
            Trips = CopyList(c.Trips, trip => new RiderTrip { Destination = trip.Destination, BoardedStep = trip.BoardedStep, WaitSteps = trip.WaitSteps }),
            Phase = c.Phase,
            Direction = c.Direction,
            PhaseStepsLeft = c.PhaseStepsLeft,
            Assigned = CopyList(c.Assigned, call => new HallCall { Level = call.Level, Direction = call.Direction }),
            Paid = c.Paid,
            PlacedAtStep = c.PlacedAtStep,
        };

        private static ShaftBand CopyBand(ShaftBand b) => new ShaftBand { Mode = b.Mode, DwellSeconds = b.DwellSeconds, ResponseDistance = b.ResponseDistance };

        private static StopQueues CopyStopQueues(StopQueues q) => new StopQueues { Up = CopyList(q.Up, CopyQueueEntry), Down = CopyList(q.Down, CopyQueueEntry) };

        private static QueueEntry CopyQueueEntry(QueueEntry e) => new QueueEntry { Person = e.Person, Destination = e.Destination, JoinedStep = e.JoinedStep };

        // Grid

        private static GridState CopyGrid(GridState g) => new GridState
        {
            Levels = CopyRecord(g.Levels, row => new LevelRow
            {
                Structure = CopyList(row.Structure, span => new StructureSpan { X0 = span.X0, X1 = span.X1, Kind = span.Kind }),
                Occupants = CopyList(row.Occupants, span => new OccupantSpan { X0 = span.X0, X1 = span.X1, Occupant = CopyOccupant(span.Occupant) }),
            }),
            MainLobbyHeight = g.MainLobbyHeight,
            SkyLobbyHeights = CopyValues(g.SkyLobbyHeights),
        };

        private static OccupantRef CopyOccupant(OccupantRef occupant)
        {
            switch (occupant)
            {
                case UnitOccupant unit: return new UnitOccupant { Id = unit.Id };
                case TransportOccupant transport: return new TransportOccupant { Id = transport.Id, Part = transport.Part };
                case ShaftOccupant shaft: return new ShaftOccupant { Id = shaft.Id };
                case RuinsOccupant _: return new RuinsOccupant();
                default: throw new InvalidOperationException("No copy for occupant kind " + occupant.Kind);
            }
        }

        private static LobbyUpgrades CopyLobbyUpgrades(LobbyUpgrades l) => new LobbyUpgrades
        {
            X0 = l.X0,
            X1 = l.X1,
            Level = l.Level,
            Upgrades = CopyValues(l.Upgrades),
        };

        // People

        private static PersonPool CopyPool(PersonPool p) => new PersonPool
        {
            CauseWait = CopyNumbers(p.CauseWait),
            CauseRide = CopyNumbers(p.CauseRide),
            CauseStairs = CopyNumbers(p.CauseStairs),
            CauseQueue = CopyNumbers(p.CauseQueue),
            CauseNoRoute = CopyNumbers(p.CauseNoRoute),
            CauseWalk = CopyNumbers(p.CauseWalk),
            CauseNoise = CopyNumbers(p.CauseNoise),
            CauseDirt = CopyNumbers(p.CauseDirt),
            CauseCalm = CopyNumbers(p.CauseCalm),
            CauseParking = CopyNumbers(p.CauseParking),
            CauseParkingPrice = CopyNumbers(p.CauseParkingPrice),
            NextId = p.NextId,
            Id = CopyNumbers(p.Id),
            Kind = CopyNumbers(p.Kind),
            HomeUnit = CopyNumbers(p.HomeUnit),
            Level = CopyNumbers(p.Level),
            Column = CopyNumbers(p.Column),
            Trip = CopyNumbers(p.Trip),
            DueStep = CopyNumbers(p.DueStep),
            Stress = CopyNumbers(p.Stress),
            TripSum = CopyNumbers(p.TripSum),
            TripSlowFloors = CopyNumbers(p.TripSlowFloors),
            TripPartStep = CopyNumbers(p.TripPartStep),
            TripPartCut = CopyNumbers(p.TripPartCut),
            Trek = CopyNumbers(p.Trek),
            TrekLevel = CopyNumbers(p.TrekLevel),
            TrekColumn = CopyNumbers(p.TrekColumn),
            TrekBudget = CopyNumbers(p.TrekBudget),
            LegVia = CopyNumbers(p.LegVia),
            LegLevel = CopyNumbers(p.LegLevel),
            LegColumn = CopyNumbers(p.LegColumn),
            LegStep = CopyNumbers(p.LegStep),
            TripSwitches = CopyNumbers(p.TripSwitches),
            QueueRechecks = CopyNumbers(p.QueueRechecks),
            LeftShafts = CopyNumbers(p.LeftShafts),
            Facing = CopyNumbers(p.Facing),
            Energy = CopyNumbers(p.Energy),
            NameSeed = CopyNumbers(p.NameSeed),
            Followed = CopyNumbers(p.Followed),
            Names = CopyValues(p.Names),
        };

        // Events, news and progress

        private static Notice CopyNotice(Notice n) => new Notice
        {
            Id = n.Id,
            Step = n.Step,
            Key = n.Key,
            UnitId = n.UnitId,
            Params = new NoticeParams
            {
                Level = n.Params.Level,
                Amount = n.Params.Amount,
                N = n.Params.N,
                M = n.Params.M,
                Option = n.Params.Option,
            },
        };

        private static Decision CopyDecision(Decision d) => new Decision
        {
            OpenStep = d.OpenStep,
            DeadlineStep = d.DeadlineStep,
            Options = new List<string>(d.Options),
            DefaultChoice = d.DefaultChoice,
            Choice = d.Choice,
        };

        private static ActiveEvent CopyActiveEvent(ActiveEvent e)
        {
            switch (e)
            {
                case Shared.BombThreat bomb:
                    return new Shared.BombThreat
                    {
                        Id = bomb.Id,
                        Decision = CopyDecision(bomb.Decision),
                        Ransom = bomb.Ransom,
                        Bomb = new BombCell { X = bomb.Bomb.X, Level = bomb.Bomb.Level },
                        Search = bomb.Search == null ? null : new Shared.BombSearch
                        {
                            BombLevel = bomb.Search.BombLevel,
                            Levels = CopyValues(bomb.Search.Levels),
                            Guards = CopyRecord(bomb.Search.Guards, guard => new SearchingGuard { Level = guard.Level, EndStep = guard.EndStep }),
                            Unreachable = CopyRecord(bomb.Search.Unreachable, CopyNumbers),
                        },
                    };
                case Shared.Fire fire:
                    return new Shared.Fire
                    {
                        Id = fire.Id,
                        Decision = CopyDecision(fire.Decision),
                        StartStep = fire.StartStep,
                        Level = fire.Level,
                        Levels = CopyRecord(fire.Levels, burning => new BurningLevel
                        {
                            IgnitionStep = burning.IgnitionStep,
                            IgnitionColumn = burning.IgnitionColumn,
                            Left = CopyFront(burning.Left),
                            Right = CopyFront(burning.Right),
                        }),
                        Guards = CopyRecord(fire.Guards, guard => new FireGuard { Level = guard.Level, Side = guard.Side, ArrivedStep = guard.ArrivedStep }),
                    };
                default:
                    throw new InvalidOperationException("No copy for event kind " + e.Kind);
            }
        }

        private static FireFront CopyFront(FireFront f) => new FireFront { X = f.X, Progress = f.Progress, Out = f.Out };

        private static ProgressState CopyProgress(ProgressState p) => new ProgressState
        {
            Milestones = CopyValues(p.Milestones),
            Reputation = p.Reputation == null ? null : CopyValues(p.Reputation),
            Contracts = p.Contracts == null ? null : CopyList(p.Contracts, c => new Contract
            {
                Id = c.Id,
                Kind = c.Kind,
                UnitType = c.UnitType,
                Target = c.Target,
                Reward = c.Reward,
                Segment = c.Segment,
                DeadlineStep = c.DeadlineStep,
            }),
            NextContractId = p.NextContractId,
            ContractsDone = p.ContractsDone,
            Month = p.Month == null ? null : new MonthRecord { StartPopulation = p.Month.StartPopulation, Net = p.Month.Net },
            LastAwards = p.LastAwards == null ? null : new AwardsResult
            {
                Year = p.LastAwards.Year,
                Month = p.LastAwards.Month,
                Won = new List<string>(p.LastAwards.Won),
            },
            AwardsWon = p.AwardsWon,
            Loan = p.Loan,
            Requests = p.Requests == null ? null : CopyList(p.Requests, r => new PersonRequest
            {
                Id = r.Id,
                Wants = r.Wants,
                Asker = r.Asker,
                Segment = r.Segment,
                DeadlineStep = r.DeadlineStep,
            }),
            NextRequestId = p.NextRequestId,
            RequestsDone = p.RequestsDone,
            Story = p.Story == null ? null : new Story { Kind = p.Story.Kind, StartStep = p.Story.StartStep, EndStep = p.Story.EndStep },
            StoriesDone = p.StoriesDone,
        };
    }
}
