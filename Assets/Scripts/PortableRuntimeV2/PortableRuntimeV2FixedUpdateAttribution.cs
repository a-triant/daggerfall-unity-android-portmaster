#if UNITY_EDITOR
using System;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2FixedUpdateOwner : byte
    {
        DaggerfallAudioSource = 0,
        DaggerfallActionCollision = 1,
        EnemyMotor = 2,
        EnemySenses = 3,
        EnemyAttack = 4,
        EnemySounds = 5,
        DaggerfallEntityBehaviour = 6,
        PlayerEntity = 7,
        PlayerMotor = 8,
        PlayerFootsteps = 9,
        GameManager = 10,
        FloatingOrigin = 11,
        iTween = 12,
        Count = 13,
        None = 255,
    }

    public struct PortableRuntimeV2FixedUpdateOwnerSnapshot
    {
        public long Calls;
        public long TotalTicks;
        public long MaximumTicks;

        public double TotalMilliseconds
        {
            get { return PortableRuntimeV2FixedUpdateAttribution.TicksToMilliseconds(TotalTicks); }
        }

        public double MaximumMilliseconds
        {
            get { return PortableRuntimeV2FixedUpdateAttribution.TicksToMilliseconds(MaximumTicks); }
        }
    }

    /// <summary>
    /// Editor-only inclusive timing for individual FixedUpdate owners.
    /// Collection is admitted only inside the measured phase of the existing
    /// bounded Frame Work capture. Method timings can nest and must not be summed.
    /// </summary>
    public static class PortableRuntimeV2FixedUpdateAttribution
    {
        public struct Scope : IDisposable
        {
            private readonly PortableRuntimeV2FixedUpdateOwner owner;
            private readonly long startTicks;
            private readonly bool active;

            internal Scope(
                PortableRuntimeV2FixedUpdateOwner owner,
                long startTicks,
                bool active)
            {
                this.owner = owner;
                this.startTicks = startTicks;
                this.active = active;
            }

            public void Dispose()
            {
                if (active)
                    EndScope(owner, startTicks);
            }
        }

        private struct Aggregate
        {
            internal long Calls;
            internal long TotalTicks;
            internal long MaximumTicks;
        }

        private static readonly Aggregate[] aggregates =
            new Aggregate[(int)PortableRuntimeV2FixedUpdateOwner.Count];
        private static bool collectionEnabled;
        private static PortableRuntimeV2FixedUpdateOwner suppressedOwner =
            PortableRuntimeV2FixedUpdateOwner.None;

        public static void ResetForCapture()
        {
            Array.Clear(aggregates, 0, aggregates.Length);
            suppressedOwner = PortableRuntimeV2FixedUpdateOwner.None;
            collectionEnabled = true;
        }

        public static void StopCapture()
        {
            collectionEnabled = false;
            suppressedOwner = PortableRuntimeV2FixedUpdateOwner.None;
        }

        public static void SetSuppressedOwner(PortableRuntimeV2FixedUpdateOwner owner)
        {
            suppressedOwner = owner;
        }

        public static bool ShouldSuppressMeaningfulWork(PortableRuntimeV2FixedUpdateOwner owner)
        {
            return collectionEnabled &&
                PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring &&
                suppressedOwner == owner;
        }

        public static Scope BeginScope(PortableRuntimeV2FixedUpdateOwner owner)
        {
            if (!collectionEnabled ||
                !PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring ||
                !IsValidOwner(owner))
            {
                return default(Scope);
            }

            int index = (int)owner;
            Aggregate aggregate = aggregates[index];
            aggregate.Calls++;
            aggregates[index] = aggregate;
            return new Scope(owner, Stopwatch.GetTimestamp(), true);
        }

        public static PortableRuntimeV2FixedUpdateOwnerSnapshot GetSnapshot(
            PortableRuntimeV2FixedUpdateOwner owner)
        {
            if (!IsValidOwner(owner))
                return default(PortableRuntimeV2FixedUpdateOwnerSnapshot);

            Aggregate aggregate = aggregates[(int)owner];
            return new PortableRuntimeV2FixedUpdateOwnerSnapshot
            {
                Calls = aggregate.Calls,
                TotalTicks = aggregate.TotalTicks,
                MaximumTicks = aggregate.MaximumTicks,
            };
        }

        public static double TicksToMilliseconds(long ticks)
        {
            return ticks > 0 ? ticks * 1000.0 / Stopwatch.Frequency : 0.0;
        }

        private static void EndScope(
            PortableRuntimeV2FixedUpdateOwner owner,
            long startTicks)
        {
            if (!collectionEnabled || !IsValidOwner(owner))
                return;

            long elapsed = Stopwatch.GetTimestamp() - startTicks;
            if (elapsed < 0)
                elapsed = 0;

            int index = (int)owner;
            Aggregate aggregate = aggregates[index];
            aggregate.TotalTicks += elapsed;
            if (elapsed > aggregate.MaximumTicks)
                aggregate.MaximumTicks = elapsed;
            aggregates[index] = aggregate;
        }

        private static bool IsValidOwner(PortableRuntimeV2FixedUpdateOwner owner)
        {
            return (uint)owner < (uint)PortableRuntimeV2FixedUpdateOwner.Count;
        }
    }
}
#endif
