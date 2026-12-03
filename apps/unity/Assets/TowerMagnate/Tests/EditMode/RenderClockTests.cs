using System;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class RenderClockTests
    {
        const double Dt = 1.0 / 60;

        [Test]
        public void RenderStepNeverGoesBackwards()
        {
            var random = new Random(1234);
            var clock = new RenderClock();
            int[] multipliers = { 0, 1, 2, 5, 10, 20 };
            var step = 1000.0;
            var fromStep = 999.0;
            var nominal = 1000.0;
            var speed = 1;
            var previous = double.NegativeInfinity;
            for (var frame = 0; frame < 10_000; frame++)
            {
                if (random.NextDouble() < 0.01) speed = multipliers[random.Next(multipliers.Length)];
                var stepsPerSecond = 6.0 * speed;
                var dt = 0.001 + random.NextDouble() * 0.1;
                // The nominal step wanders around the simulation's step: ahead, behind, and at times far off.
                nominal += stepsPerSecond * dt + (random.NextDouble() - 0.5) * 2;
                if (random.NextDouble() < 0.005) nominal += random.Next(-200, 400);
                if (random.NextDouble() < 0.3)
                {
                    // A publish: the simulation moved on by a few steps, or by many after a stall.
                    fromStep = step;
                    step += random.NextDouble() < 0.02 ? random.Next(10, 300) : random.Next(0, 6);
                }
                clock.Update(0, nominal, stepsPerSecond, fromStep, step, dt, speed);
                Assert.GreaterOrEqual(clock.RenderStep, previous, "frame " + frame);
                Assert.That(clock.T, Is.InRange(0f, 1f), "frame " + frame);
                previous = clock.RenderStep;
            }
        }

        [Test]
        public void TRunsZeroToOneBetweenPublishes()
        {
            var clock = new RenderClock();
            // The simulation publishes every step at speed 1; the frame it gives covers the step before.
            var seconds = 0.0;
            var lastT = -1f;
            var rising = 0;
            var lastStep = -1.0;
            var highest = 0f;
            for (var frame = 0; frame < 600; frame++)
            {
                seconds += Dt;
                var nominal = 100 + seconds * 6;
                var step = Math.Floor(nominal);
                clock.Update(0, nominal, 6, step - 1, step, Dt, 1);
                if (frame < 60) continue;
                if (step != lastStep)
                {
                    // A new publish starts near 0.
                    Assert.Less(clock.T, 0.2f, "frame " + frame + " starts a publish");
                    lastStep = step;
                }
                else
                {
                    Assert.Greater(clock.T, lastT, "frame " + frame + " moves on");
                    rising++;
                    highest = Math.Max(highest, clock.T);
                }
                lastT = clock.T;
            }
            Assert.Greater(rising, 400);
            Assert.Greater(highest, 0.85f, "a publish runs nearly to 1 before the next");
        }

        [Test]
        public void StallSnapsPastSixStepsTimesSpeed()
        {
            var clock = new RenderClock();
            clock.Update(0, 100, 6, 99, 100, Dt, 1);
            // Six steps at speed 1 still eases.
            clock.Update(0, 106, 6, 100, 106, Dt, 1);
            Assert.Less(clock.RenderStep, 106);
            Assert.Less(clock.T, 1f);
            // Seven snaps.
            clock.Update(0, 113, 6, 106, 113, Dt, 1);
            Assert.AreEqual(113, clock.RenderStep);
            Assert.AreEqual(1f, clock.T);

            // At x5 the limit is 30 steps.
            var fast = new RenderClock();
            fast.Update(0, 100, 30, 99, 100, Dt, 5);
            fast.Update(0, 130, 30, 100, 130, Dt, 5);
            Assert.Less(fast.RenderStep, 130);
            fast.Update(0, 161, 30, 130, 161, Dt, 5);
            Assert.AreEqual(161, fast.RenderStep);
            Assert.AreEqual(1f, fast.T);
        }

        [Test]
        public void EaseLimitsTheCatchUpRate()
        {
            var clock = new RenderClock();
            clock.Update(0, 100, 6, 99, 100, Dt, 1);
            var start = clock.RenderStep;
            // A publish of 5 steps while the nominal step is far ahead: the render step moves at
            // most twice the nominal rate a frame.
            for (var frame = 0; frame < 10; frame++)
            {
                var before = clock.RenderStep;
                clock.Update(0, 200, 6, 100, 105, Dt, 1);
                Assert.LessOrEqual(clock.RenderStep - before, 2 * 6 * Dt + 1e-9, "frame " + frame);
                Assert.Greater(clock.RenderStep, before, "frame " + frame);
            }
            Assert.Greater(clock.RenderStep, start);
            Assert.Less(clock.RenderStep, 105);
        }

        [Test]
        public void PausedFinishesTheCurrentPublish()
        {
            var clock = new RenderClock();
            for (var frame = 0; frame < 30; frame++)
            {
                var nominal = 100 + frame * Dt * 6;
                clock.Update(0, nominal, 6, Math.Floor(nominal) - 1, Math.Floor(nominal), Dt, 1);
            }
            var step = Math.Floor(100 + 29 * Dt * 6);
            Assert.Less(clock.T, 1f, "mid-publish before the pause");

            clock.Update(0, step + 0.3, 0, step - 1, step, Dt, 0);
            Assert.AreEqual(step, clock.RenderStep);
            Assert.AreEqual(1f, clock.T);
            for (var frame = 0; frame < 20; frame++)
            {
                clock.Update(0, step + 0.3, 0, step - 1, step, Dt, 0);
                Assert.AreEqual(step, clock.RenderStep);
                Assert.AreEqual(1f, clock.T);
            }
        }

        [Test]
        public void ReplaceResetsTheRenderStep()
        {
            var clock = new RenderClock();
            for (var frame = 0; frame < 30; frame++)
            {
                var nominal = 5000 + frame * Dt * 6;
                clock.Update(0, nominal, 6, Math.Floor(nominal) - 1, Math.Floor(nominal), Dt, 1);
            }
            Assert.Greater(clock.RenderStep, 4990);

            // A new tower at a lower step.
            clock.Update(1, 300, 6, 299, 300, Dt, 1);
            Assert.AreEqual(300, clock.RenderStep);
            Assert.AreEqual(1f, clock.T);

            // Later frames of the new tower ease on from there.
            var previous = clock.RenderStep;
            for (var frame = 1; frame < 60; frame++)
            {
                var nominal = 300 + frame * Dt * 6;
                clock.Update(1, nominal, 6, Math.Floor(nominal) - 1, Math.Floor(nominal), Dt, 1);
                Assert.GreaterOrEqual(clock.RenderStep, previous);
                Assert.Less(clock.RenderStep, 320);
                previous = clock.RenderStep;
            }
        }
    }
}
