using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of driving.test.ts. Both tests run the whole tower with office workers coming in and parking,
    /// which needs the office routine and parking (Task 12) in the tower systems.
    /// </summary>
    public class DrivingTests
    {
        private const string NeedsRoutines = "needs Task 12: office-routine and parking (hasVehicle, spacePlace) in the tower systems";

        [Fact(DisplayName = "gets out next to the car, parks while at work and leaves with it", Skip = NeedsRoutines)]
        public void ParksWhileAtWork()
        {
        }

        [Fact(DisplayName = "comes in by the street with extra stress when the only space is taken", Skip = NeedsRoutines)]
        public void ComesInByStreetWhenSpaceTaken()
        {
        }
    }
}
