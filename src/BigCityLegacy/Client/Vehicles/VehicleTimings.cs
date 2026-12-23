using System;
using System.Diagnostics;

namespace BigCityLegacy.Api
{
    /// <summary>Recent main-thread timings from asset loading and vehicle initialization.</summary>
    public static class VehicleTimings
    {
        public readonly struct Sample
        {
            public readonly string Vehicle, Stage;
            public readonly int Frame, Instance, Depth, Trace;
            public readonly long StartedAt;
            public readonly double Milliseconds;

            internal Sample(string vehicle, string stage, int frame, int instance, int depth, int trace, long startedAt, double milliseconds)
            {
                Vehicle = vehicle;
                Stage = stage;
                Frame = frame;
                Instance = instance;
                Depth = depth;
                Trace = trace;
                StartedAt = startedAt;
                Milliseconds = milliseconds;
            }
        }

        private static readonly Sample[] Samples = new Sample[8192];
        private static int next, count, trace;
        public static bool RecordRuntime { get; set; }
        public static int NewTrace() => ++trace;

        public static void Record(string model, string stage, int frame, long start, int instance, int depth, int operation)
        {
            double elapsed = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
            Samples[next] = new Sample(model, stage, frame, instance, depth, operation, start, elapsed);
            next = (next + 1) % Samples.Length;
            count = Math.Min(count + 1, Samples.Length);
        }

        public static Sample[] Snapshot()
        {
            var result = new Sample[count];
            int first = (next - count + Samples.Length) % Samples.Length;
            int length = Math.Min(count, Samples.Length - first);
            Array.Copy(Samples, first, result, 0, length);
            Array.Copy(Samples, 0, result, length, count - length);
            return result;
        }

        public static void Clear() => count = next = 0;
    }
}
