using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class CarDoorWatchTests
    {
        static RenderFrame Frame(int epoch, params (uint key, uint doors)[] cars)
        {
            var frame = new RenderFrame { TowerEpoch = epoch, Cars = new CarRecord[cars.Length], CarCount = cars.Length };
            for (var i = 0; i < cars.Length; i++) frame.Cars[i] = new CarRecord { carKey = cars[i].key, doorBits = cars[i].doors };
            return frame;
        }

        [Test]
        public void FirstFrameNeverDings()
        {
            Assert.IsFalse(new CarDoorWatch().Opened(Frame(1, (16u, CarRecord.OpenAtTo))));
        }

        [Test]
        public void ClosedToOpenDings()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, 0u), (17u, 0u)));
            Assert.IsTrue(watch.Opened(Frame(1, (16u, 0u), (17u, CarRecord.OpenAtFrom))));
        }

        [Test]
        public void OpenAtToDings()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, 0u)));
            Assert.IsTrue(watch.Opened(Frame(1, (16u, CarRecord.OpenAtTo))));
        }

        [Test]
        public void OpenStaysOpenDoesNotDing()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, CarRecord.OpenAtTo)));
            Assert.IsFalse(watch.Opened(Frame(1, (16u, CarRecord.OpenAtTo))));
            Assert.IsFalse(watch.Opened(Frame(1, (16u, CarRecord.OpenAtFrom))));
        }

        [Test]
        public void OpenToClosedDoesNotDing()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, CarRecord.OpenAtTo)));
            Assert.IsFalse(watch.Opened(Frame(1, (16u, 0u))));
        }

        [Test]
        public void NewCarWithOpenDoorsDoesNotDing()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, 0u)));
            Assert.IsFalse(watch.Opened(Frame(1, (16u, 0u), (32u, CarRecord.OpenAtTo))));
        }

        [Test]
        public void NewEpochDoesNotDing()
        {
            var watch = new CarDoorWatch();
            watch.Opened(Frame(1, (16u, 0u)));
            Assert.IsFalse(watch.Opened(Frame(2, (16u, CarRecord.OpenAtTo))));
            Assert.IsFalse(watch.Opened(Frame(2, (16u, CarRecord.OpenAtTo))));
        }

        [Test]
        public void GrowsPastItsFirstBuffer()
        {
            var watch = new CarDoorWatch();
            var cars = new (uint, uint)[40];
            for (var i = 0; i < cars.Length; i++) cars[i] = ((uint)(i * 16), 0u);
            watch.Opened(Frame(1, cars));
            cars[39] = (39u * 16, CarRecord.OpenAtTo);
            Assert.IsTrue(watch.Opened(Frame(1, cars)));
        }
    }
}
