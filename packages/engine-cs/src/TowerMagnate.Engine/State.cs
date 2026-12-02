using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of state.ts.</summary>
    public static class State
    {
        /// <summary>
        /// The C# save format's version. TS is at 52 and migrates older saves; the C# engine reads only
        /// its own version 1 (plan, Global Constraints), so a new tower starts there.
        /// </summary>
        public const double SchemaVersion = Serialization.SchemaVersion;

        public static TowerState CreateTower(double seed)
        {
            if (Math.Floor(seed) != seed || double.IsInfinity(seed))
            {
                throw new ArgumentOutOfRangeException(nameof(seed), "Tower seed must be an integer, got " + JsNumber.ToJsString(seed));
            }
            return new TowerState
            {
                SchemaVersion = SchemaVersion,
                Step = 0,
                Rng = Rng.CreateRng(seed),
                NextId = 1,
                Money = Balance.StartingMoney,
                Stars = 1,
                Units = new JsRecord<Unit>(),
                Sites = new JsRecord<ConstructionSite>(),
                Transports = new JsRecord<Transport>(),
                Shafts = new JsRecord<Shaft>(),
                Grid = Grid.CreateGrid(),
                People = People.CreatePersonPool(),
                TripLedger = new JsRecord<System.Collections.Generic.List<double>>(),
                UnitLedger = new JsRecord<System.Collections.Generic.List<double>>(),
                Ledger = Money.CreateLedger(),
                ActiveEvents = new System.Collections.Generic.List<ActiveEvent>(),
                ClosedDecisions = new System.Collections.Generic.List<string>(),
                Notices = new System.Collections.Generic.List<Notice>(),
                NewsSent = new JsRecord<double>(),
                TreasureLevels = new System.Collections.Generic.List<double>(),
                VipApproved = false,
                VipVisit = null,
                VipDryDays = 0,
                LastMedicalFailureStep = null,
                LastParkingFailureStep = null,
                MedicalDay = new MedicalDay { Day = 0 },
                Parking = new ParkingState { Price = Balance.ParkingHourlyPrice, NoticeDay = 0 },
                Wedding = null,
                LastWeddingDay = null,
            };
        }

        /// <summary>A deep copy of the tower that a command can change freely.</summary>
        public static TowerState CloneState(TowerState state) => state.Clone();
    }
}
