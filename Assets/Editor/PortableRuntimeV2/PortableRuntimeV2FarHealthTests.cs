using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    /// <summary>
    /// The FAR health gauge is the honest half of the settings switch: it counts
    /// the Far blocks that actually received a proxy.  A regression here brings
    /// back the "green but stock" failure this gauge exists to prevent, so the
    /// transitions are pinned.
    /// </summary>
    public sealed class PortableRuntimeV2FarHealthTests
    {
        [SetUp]
        public void SetUp()
        {
            PortableRuntimeV2FarHealth.Reset();
        }

        [Test]
        public void FewerThanFourEntriesStaysUnknown()
        {
            for (int i = 0; i < 3; i++)
            {
                PortableRuntimeV2FarHealth.NoteEnter();
                PortableRuntimeV2FarHealth.NoteReady();
            }

            Assert.AreEqual(PortableRuntimeV2FarHealthState.Unknown,
                            PortableRuntimeV2FarHealth.State,
                            "a tiny sample must not claim a verdict");
        }

        [Test]
        public void EnteredWithoutProxiesIsNoData()
        {
            for (int i = 0; i < 6; i++)
            {
                PortableRuntimeV2FarHealth.NoteEnter();
                PortableRuntimeV2FarHealth.NoteFailure("runtime FAR verify path disabled", true);
            }

            Assert.AreEqual(PortableRuntimeV2FarHealthState.NoData,
                            PortableRuntimeV2FarHealth.State);
            Assert.AreEqual("no cache records 0/6", PortableRuntimeV2FarHealth.Summary);
        }

        [Test]
        public void AlmostAllProxiedIsWorking()
        {
            for (int i = 0; i < 10; i++)
            {
                PortableRuntimeV2FarHealth.NoteEnter();
                PortableRuntimeV2FarHealth.NoteReady();
            }

            Assert.AreEqual(PortableRuntimeV2FarHealthState.Ok,
                            PortableRuntimeV2FarHealth.State);
            Assert.IsTrue(PortableRuntimeV2FarHealth.IsMeasuredOk);
            Assert.AreEqual("working 10/10", PortableRuntimeV2FarHealth.Summary);
        }

        [Test]
        public void PartialCoverageIsDegradedNotOk()
        {
            for (int i = 0; i < 10; i++)
            {
                PortableRuntimeV2FarHealth.NoteEnter();
                if (i < 3)
                    PortableRuntimeV2FarHealth.NoteReady();
                else
                    PortableRuntimeV2FarHealth.NoteFailure("no record", true);
            }

            Assert.AreEqual(PortableRuntimeV2FarHealthState.Degraded,
                            PortableRuntimeV2FarHealth.State);
            Assert.IsFalse(PortableRuntimeV2FarHealth.IsMeasuredOk,
                           "a partly served Far set must never read as OK");
        }

        [Test]
        public void LeavingFarRemovesTheBlockFromTheGauge()
        {
            PortableRuntimeV2FarHealth.NoteEnter();
            PortableRuntimeV2FarHealth.NoteEnter();
            PortableRuntimeV2FarHealth.NoteReady();
            PortableRuntimeV2FarHealth.NoteReady();

            PortableRuntimeV2FarHealth.NoteLeave(true, false);

            Assert.AreEqual(1, PortableRuntimeV2FarHealth.Entered);
            Assert.AreEqual(1, PortableRuntimeV2FarHealth.Ready);
        }

        [Test]
        public void RetryAfterFailureConvertsToReady()
        {
            PortableRuntimeV2FarHealth.NoteEnter();
            PortableRuntimeV2FarHealth.NoteFailure("no record", true);
            PortableRuntimeV2FarHealth.NoteReady();

            Assert.AreEqual(0, PortableRuntimeV2FarHealth.Failed);
            Assert.AreEqual(1, PortableRuntimeV2FarHealth.Ready);
        }

        [Test]
        public void LeavingAfterFailureClearsTheFailure()
        {
            PortableRuntimeV2FarHealth.NoteEnter();
            PortableRuntimeV2FarHealth.NoteFailure("no record", true);
            PortableRuntimeV2FarHealth.NoteLeave(false, true);

            Assert.AreEqual(0, PortableRuntimeV2FarHealth.Entered);
            Assert.AreEqual(0, PortableRuntimeV2FarHealth.Failed);
        }
    }
}
