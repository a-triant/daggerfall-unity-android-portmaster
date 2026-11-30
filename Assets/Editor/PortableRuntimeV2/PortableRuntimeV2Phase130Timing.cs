#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public static class PortableRuntimeV2Phase130Timing
    {
        public const string Revision="phase130-timing-2";
        public static string Export(string output)
        {
            string root=Path.GetFullPath(output),allowed=Path.GetFullPath("reports/Phase126/Phase130")+Path.DirectorySeparatorChar;
            if(!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(root,"metrics.json")))throw new InvalidOperationException("Completed isolated Phase130 run required");
            var lines=new List<string>{"id\tthread\tmain\tdepth\tstart\tend\texclusiveTicks\tcpuMs\texclusiveCpuMs"};
            foreach(var v in PortableRuntimeV2FarCostProbe.SnapshotSamples())lines.Add(string.Join("\t",v.Id,v.Thread,v.Main,v.Depth,v.Start,v.End,v.ExclusiveTicks,v.CpuMs.ToString("R",CultureInfo.InvariantCulture),v.ExclusiveCpuMs.ToString("R",CultureInfo.InvariantCulture)));
            File.WriteAllLines(Path.Combine(root,"events.tsv"),lines);
            const BindingFlags s=BindingFlags.Static|BindingFlags.NonPublic,i=BindingFlags.Instance|BindingFlags.Public;
            var traces=(IList)typeof(PortableRuntimeV2RuntimeCookerPoc).GetField("editorConditionTraceRuns",s).GetValue(null);
            lines=new List<string>{"job\tordinal\tclimate\tseason\twindow\tgeometryReuse\tmemoReuse\tgeometryPolicy\tyieldCount\tyieldTicks\ttextureDecodes\ttextureHits"};int job=0;
            foreach(IEnumerable run in traces){foreach(object trace in run)if(trace!=null){var type=trace.GetType();var values=new List<string>{job.ToString()};foreach(string n in new[]{"Ordinal","EditorClimate","EditorSeason","EditorWindow","EditorGeometryReuse","EditorMemoReuse","EditorGeometryPolicy","EditorYieldCount","EditorYieldTicks","EditorTextureDecodes","EditorTextureHits"})values.Add(Convert.ToString(type.GetField(n,i).GetValue(trace),CultureInfo.InvariantCulture));lines.Add(string.Join("\t",values));}job++;}
            File.WriteAllLines(Path.Combine(root,"condition-facts.tsv"),lines);
            File.WriteAllText(Path.Combine(root,"timeline-state.txt"),"revision="+Revision+"\nfrequency="+Stopwatch.Frequency+"\ndropped="+PortableRuntimeV2FarCostProbe.DroppedSamples+"\n");
            return "Exported bounded numeric timeline; dropped="+PortableRuntimeV2FarCostProbe.DroppedSamples;
        }
    }
    public sealed class PortableRuntimeV2Phase130TimingTests
    {
        [TearDown] public void Stop(){PortableRuntimeV2FarCostProbe.Stop();PortableRuntimeV2FarCostProbe.CaptureSamples=false;}
        [Test] public void DefaultDisabledCaptureLeavesNoTimeline()
        {
            PortableRuntimeV2FarCostProbe.CaptureSamples=false;PortableRuntimeV2FarCostProbe.Begin(true);
            using(PortableRuntimeV2FarCostProbe.Enter(40,"probe")){}
            PortableRuntimeV2FarCostProbe.Stop();Assert.That(PortableRuntimeV2FarCostProbe.SnapshotSamples(),Is.Empty);Assert.That(PortableRuntimeV2FarCostProbe.Snapshot()[0].Calls,Is.EqualTo(1));
        }
        [Test] public void NumericScopesRetainNestingAndStopIsDormant()
        {
            PortableRuntimeV2FarCostProbe.CaptureSamples=true;PortableRuntimeV2FarCostProbe.Begin(true);
            using(PortableRuntimeV2FarCostProbe.Enter(40,"outer"))using(PortableRuntimeV2FarCostProbe.Enter(41,"inner")){}
            PortableRuntimeV2FarCostProbe.Stop();using(PortableRuntimeV2FarCostProbe.Enter(42,"disabled")){}
            var a=PortableRuntimeV2FarCostProbe.SnapshotSamples();Assert.That(a.Length,Is.EqualTo(2));Assert.That(a[0].Depth,Is.EqualTo(1));Assert.That(a[1].Depth,Is.Zero);Assert.That(a[1].Start,Is.LessThanOrEqualTo(a[0].Start));Assert.That(a[1].End,Is.GreaterThanOrEqualTo(a[0].End));Assert.That(a[1].ExclusiveTicks,Is.LessThanOrEqualTo(a[1].End-a[1].Start));
        }
        [Test] public void CaptureHasHardBoundAndReportsDroppedSamples()
        {
            PortableRuntimeV2FarCostProbe.CaptureSamples=true;PortableRuntimeV2FarCostProbe.Begin(true);
            for(int n=0;n<PortableRuntimeV2FarCostProbe.MaximumSamplesPerLane+3;n++)using(PortableRuntimeV2FarCostProbe.Enter(44,"bound")){}
            PortableRuntimeV2FarCostProbe.Stop();Assert.That(PortableRuntimeV2FarCostProbe.SnapshotSamples().Length,Is.EqualTo(PortableRuntimeV2FarCostProbe.MaximumSamplesPerLane));Assert.That(PortableRuntimeV2FarCostProbe.DroppedSamples,Is.EqualTo(3));Assert.That(PortableRuntimeV2FarCostProbe.Snapshot()[0].Calls,Is.EqualTo(PortableRuntimeV2FarCostProbe.MaximumSamplesPerLane+3));
            PortableRuntimeV2FarCostProbe.Begin(false);Assert.That(PortableRuntimeV2FarCostProbe.SnapshotSamples(),Is.Empty);Assert.That(PortableRuntimeV2FarCostProbe.DroppedSamples,Is.Zero);
        }
    }
}
#endif
