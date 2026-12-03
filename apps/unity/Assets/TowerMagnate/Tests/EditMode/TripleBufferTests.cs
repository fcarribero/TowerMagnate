using System;
using System.Threading;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class TripleBufferTests
    {
        sealed class Frame
        {
            public long Sequence;
            public readonly int[] Data = new int[1024];
        }

        static TripleBuffer<Frame> Make() => new TripleBuffer<Frame>(new Frame(), new Frame(), new Frame());

        [Test]
        public void TakeWithoutPublishReturnsFalse()
        {
            var buffer = Make();
            Assert.IsFalse(buffer.TryTake(out var frame));
            Assert.IsNotNull(frame);
            Assert.AreSame(buffer.Front, frame);
        }

        [Test]
        public void PublishBeforeTakeThrows()
        {
            var buffer = Make();
            buffer.Publish();
            Assert.Throws<InvalidOperationException>(() => buffer.Publish());
            Assert.IsTrue(buffer.TryTake(out _));
            Assert.DoesNotThrow(() => buffer.Publish());
        }

        [Test]
        public void PublishThenTakeGivesTheFilledFrame()
        {
            var buffer = Make();
            var filled = buffer.Back;
            filled.Sequence = 7;
            buffer.Publish();
            Assert.IsTrue(buffer.TryTake(out var frame));
            Assert.AreSame(filled, frame);
            Assert.AreSame(filled, buffer.Front);
            Assert.AreEqual(7, frame.Sequence);
            Assert.IsFalse(buffer.TryTake(out _));
        }

        [Test]
        public void CannotPublishUntilTaken()
        {
            var buffer = Make();
            Assert.IsTrue(buffer.CanPublish);
            buffer.Publish();
            Assert.IsFalse(buffer.CanPublish);
            Assert.IsTrue(buffer.TryTake(out _));
            Assert.IsTrue(buffer.CanPublish);
        }

        [Test]
        public void TwoThreadsNeverSeeATornOrSkippedFrame()
        {
            const int Count = 200000;
            var buffer = Make();
            var stop = false;
            var writer = new Thread(() =>
            {
                for (var n = 1; n <= Count && !Volatile.Read(ref stop); n++)
                {
                    while (!buffer.CanPublish)
                    {
                        if (Volatile.Read(ref stop)) return;
                        Thread.SpinWait(20);
                    }
                    var back = buffer.Back;
                    back.Sequence = n;
                    for (var i = 0; i < back.Data.Length; i++) back.Data[i] = n;
                    buffer.Publish();
                }
            }) { IsBackground = true };

            string? failure = null;
            var reader = new Thread(() =>
            {
                long expected = 1;
                while (expected <= Count && !Volatile.Read(ref stop))
                {
                    if (!buffer.TryTake(out var frame))
                    {
                        Thread.SpinWait(20);
                        continue;
                    }
                    if (frame.Sequence != expected)
                    {
                        failure = "expected sequence " + expected + " but got " + frame.Sequence;
                        return;
                    }
                    var data = frame.Data;
                    for (var i = 0; i < data.Length; i++)
                    {
                        if (data[i] != expected)
                        {
                            failure = "torn frame " + expected + " at index " + i + " value " + data[i];
                            return;
                        }
                    }
                    expected++;
                }
            }) { IsBackground = true };

            writer.Start();
            reader.Start();
            var finished = reader.Join(TimeSpan.FromSeconds(10));
            Volatile.Write(ref stop, true);
            writer.Join(1000);
            Assert.IsTrue(finished, "reader did not receive every frame within 10 s");
            Assert.IsNull(failure);
        }

        [Test]
        public void PreviousFrameIsNeverBack()
        {
            var buffer = Make();
            Frame? last = null;
            for (var n = 1; n <= 1000; n++)
            {
                var published = buffer.Back;
                published.Sequence = n;
                buffer.Publish();
                last = published;
                Assert.AreNotSame(last, buffer.Back);
                Assert.IsTrue(buffer.TryTake(out _));
                Assert.AreNotSame(last, buffer.Back);
            }
        }
    }
}
