using NUnit.Framework;

namespace Angkot3D.Tests
{
    public sealed class EngineNoteTests
    {
        static EngineNote Run(EngineNote e, float seconds, float kmh, float gas, bool running = true)
        {
            for (float t = 0f; t < seconds; t += 0.02f) e.Step(0.02f, kmh, gas, running);
            return e;
        }

        [Test]
        public void IdlesQuietlyAndSmokesALittle()
        {
            EngineNote e = Run(new EngineNote(), 2f, 0f, 0f);
            Assert.That(e.Rpm, Is.EqualTo(EngineNote.Idle).Within(1f));
            Assert.That(e.Load, Is.Zero);
            Assert.That(e.Smoke, Is.InRange(0.05f, 0.2f));
        }

        [Test]
        public void TheGasPedalMakesItRoarAndSmoke()
        {
            EngineNote e = Run(new EngineNote(), 2f, 0f, 0f);
            float quiet = e.Smoke;
            Run(e, 0.4f, 1f, 1f);
            Assert.That(e.Rpm, Is.GreaterThan(1.8f * EngineNote.Idle));
            Assert.That(e.Load, Is.GreaterThan(0.9f));
            Assert.That(e.Smoke, Is.GreaterThan(quiet + 0.5f), "the first push throws out a cloud");
            float first = e.Smoke;
            Run(e, 3f, 25f, 1f);
            Assert.That(e.Smoke, Is.LessThan(first), "then it settles");
        }

        [Test]
        public void ShiftsUpOnTheWayAndDownAgain()
        {
            var e = new EngineNote();
            float highest = 0f;
            for (float kmh = 0f; kmh < 55f; kmh += 0.12f)
            {
                e.Step(0.02f, kmh, 1f, true);
                if (e.Rpm > highest) highest = e.Rpm;
            }
            Assert.That(e.Gear, Is.EqualTo(3).Or.EqualTo(4));
            Assert.That(highest, Is.LessThan(4300f));
            Run(e, 3f, 3f, 0f);
            Assert.That(e.Gear, Is.EqualTo(1));
            Assert.That(e.Rpm, Is.EqualTo(EngineNote.Idle).Within(1f));
        }

        [Test]
        public void IsSilentWithTheEngineOff()
        {
            EngineNote e = Run(new EngineNote(), 2f, 20f, 1f);
            Run(e, 3f, 0f, 1f, false);
            Assert.That(e.Rpm + e.Load + e.Smoke, Is.Zero);
        }
    }
}
