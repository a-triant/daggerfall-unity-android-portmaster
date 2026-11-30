#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2Phase126PipelineTests
    {
        private const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        private const BindingFlags I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
        private static object New(string n){return Activator.CreateInstance(C.GetNestedType(n,BindingFlags.NonPublic),true);}
        private static void Set(object o,string n,object v){o.GetType().GetField(n,I).SetValue(o,v);}
        private static object Get(object o,string n){return o.GetType().GetField(n,I).GetValue(o);}
        private static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,I).Invoke(o,args);}
        private static void Hook(Action<string,int> action){C.GetField("editorPhase126StageCheckpoint",S).SetValue(null,action);}
        private static bool Budget(string root,long bytes,out string error){error=null;return true;}
        private static void Wait(Func<bool> ready){Assert.IsTrue(SpinWait.SpinUntil(ready,5000),"bounded pipeline acknowledgement timed out");}
        [TearDown] public void Reset()
        {Hook(null);C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,null);C.GetField("editorPhase126AsyncPublication",S).SetValue(null,false);C.GetField("editorPhase126Capacity",S).SetValue(null,0);}

        private sealed class Fixture:IDisposable
        {
            public readonly string Root,Shared;
            public readonly object Host;
            public readonly List<object> Acknowledged=new List<object>();
            private readonly GameObject gameObject;
            private readonly string previous;
            public Fixture()
            {
                Root=Path.GetFullPath("reports/Phase126/unit-"+Guid.NewGuid().ToString("N")+"/cache");Shared=Path.Combine(Root,"far-shared-v1");Directory.CreateDirectory(Root);
                previous=(string)Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{Root});
                C.GetField("editorPhase126AsyncPublication",S).SetValue(null,true);
                gameObject=new GameObject("Phase126 isolated pipeline contract");gameObject.SetActive(false);Host=gameObject.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
                Set(Host,"farPrepareAllActive",true);Set(Host,"farPrepareAllTracked",true);Set(Host,"farPrepareAllBatchSize",1);Set(Host,"totalItems",60);
                Set(Host,"farPrepareAllPlanHash","0123456789ABCDEF");Set(Host,"farPrepareAllInventoryHash","FEDCBA9876543210");Set(Host,"farPreparationSourceEpoch",new string('A',64));Set(Host,"farPrepareAllInventoryCount",876);
                var conditions=(IList)Activator.CreateInstance(Host.GetType().GetField("farPrepareAllConditions",I).FieldType);
                for(int i=0;i<60;i++)conditions.Add(null);Set(Host,"farPrepareAllConditions",conditions);
                Call(Get(Host,"activeClock"),"Start",0.0);
                var preparation=New("FarPreparationContext");var geometry=Geometry();
                Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeGeometry(geometry,out byte[] bytes,out string error),error);
                Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(Shared,PortableRuntimeV2FarPackStore.GeometryPayloadKind,bytes,Budget,out string id,out _,out _,out error),error);
                Set(preparation,"GeometryPayloadId",id);Set(preparation,"Geometry",geometry);Set(Host,"farPreparation",preparation);
            }
            public object Pool(int workers)
            {
                var resultType=C.GetNestedType("ConditionResult",BindingFlags.NonPublic);var parameter=Expression.Parameter(resultType);
                Action<object> acknowledge=result=>
                {
                    Acknowledged.Add(result);
                    if((bool)Get(result,"DurablePublished"))
                    {
                        var publication=Get(Get(result,"Input"),"Publication");var checkpoint=Get(publication,"Checkpoint");
                        foreach(var pair in new[]{new[]{"farPrepareAllCompleted","Completed"},new[]{"farPrepareAllSucceeded","Succeeded"},new[]{"farPrepareAllConditionIndex","ConditionIndex"},new[]{"farPrepareAllBatchStart","BatchStart"}})Set(Host,pair[0],Get(checkpoint,pair[1]));
                        Set(Host,"completedItems",Get(publication,"ItemCompleted"));
                    }
                };
                var callback=Expression.Lambda(typeof(Action<>).MakeGenericType(resultType),Expression.Call(Expression.Constant(acknowledge),typeof(Action<object>).GetMethod("Invoke"),Expression.Convert(parameter,typeof(object))),parameter).Compile();
                return Activator.CreateInstance(C.GetNestedType("ConditionPipeline",BindingFlags.NonPublic),I,null,new object[]{Host,workers,callback},null);
            }
            public object Input(int ordinal)
            {
                var geometry=Geometry();var context=New("FarSharedContext");Set(context,"CacheRoot",Shared);Set(context,"GeometryIdentity",geometry.GeometryIdentity);Set(context,"SourceFingerprint",geometry.GeometrySourceFingerprint);Set(context,"PolicyFingerprint",geometry.PolicyFingerprint);Set(context,"Climate",ordinal);
                var input=New("ConditionSnapshot");Set(input,"Block","fixture");Set(input,"Context",context);Set(input,"Geometry",geometry);Set(input,"Vertices",geometry.Vertices);Set(input,"Normals",geometry.Normals);Set(input,"Indices",geometry.Indices);Set(input,"Slots",new[]{new[]{0,1,2}});Set(input,"MaterialColors",new[]{new Color32((byte)(50+ordinal),100,150,255)});return input;
            }
            public PortableRuntimeV2FarPackStore.Statistics Stats(){Assert.IsTrue(PortableRuntimeV2FarPackStore.TryGetStatistics(Shared,out var statistics,out string error),error);return statistics;}
            public string Checkpoint{get{return Path.Combine(Root,"far-prepare-all-state.txt");}}
            public void Dispose()
            {Hook(null);C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,null);Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{previous});UnityEngine.Object.DestroyImmediate(gameObject);}
        }
        private static PortableRuntimeV2FarSharedGeometryPayload Geometry()
        {return (PortableRuntimeV2FarSharedGeometryPayload)typeof(Tests.PortableRuntimeV2FarSharedResourceContractTests).GetMethod("MakeGeometry",S).Invoke(null,null);}

        [Test]
        public void ProductionPipelineHasAnExactSerialOptOut()
        {
            var policy=C.GetMethod("ProductionFarPipelineEnabled",S);
            Assert.IsFalse((bool)policy.Invoke(null,new object[]{"1"}));
            foreach(string value in new string[]{null,"0","true",""})Assert.IsTrue((bool)policy.Invoke(null,new object[]{value}));
        }
        [Test]
        public void BackgroundAdmissionCannotReachUnityStorageQueries()
        {
            using(var fixture=new Fixture())
            {
                var pool=fixture.Pool(1);object input=fixture.Input(0);
                try
                {
                    var task=System.Threading.Tasks.Task.Factory.StartNew(()=>
                    {
                        try{pool.GetType().GetMethod("TryEnqueue").Invoke(pool,new object[]{input,null});return (Exception)null;}
                        catch(TargetInvocationException ex){return ex.InnerException;}
                    });
                    Assert.IsTrue(task.Wait(5000));Assert.IsInstanceOf<InvalidOperationException>(task.Result);StringAssert.Contains("Unity thread",task.Result.Message);
                    Assert.AreEqual(0,pool.GetType().GetProperty("Outstanding").GetValue(pool));Assert.AreEqual(0,fixture.Stats().ConditionMappingCount);
                }
                finally{((IDisposable)pool).Dispose();}
            }
        }

        [Test]
        public void CapturedBudgetRejectsAnotherRootNegativeAndExcessiveCharges()
        {
            var type=C.GetNestedType("PublicationWriteBudget",BindingFlags.NonPublic);
            var budget=Activator.CreateInstance(type,I,null,new object[]{"captured-root",100L},null);
            object[] charge={"other-root",1L,null};Assert.IsFalse((bool)type.GetMethod("Check").Invoke(budget,charge));
            charge=new object[]{"captured-root",-1L,null};Assert.IsFalse((bool)type.GetMethod("Check").Invoke(budget,charge));
            charge=new object[]{"captured-root",60L,null};Assert.IsTrue((bool)type.GetMethod("Check").Invoke(budget,charge));
            charge=new object[]{"captured-root",41L,null};Assert.IsFalse((bool)type.GetMethod("Check").Invoke(budget,charge));
            charge=new object[]{"captured-root",40L,null};Assert.IsTrue((bool)type.GetMethod("Check").Invoke(budget,charge));
            charge=new object[]{"captured-root",1L,null};Assert.IsFalse((bool)type.GetMethod("Check").Invoke(budget,charge));
        }
        [Test]
        public void RefusedStorageReservationStartsNoWorkAndChangesNoCommittedFile()
        {
            using(var fixture=new Fixture())
            {
                var exchange=Cache.GetMethod("ExchangeEditorAvailableBytesForContractTesting",S);
                var old=exchange.Invoke(null,new object[]{new Func<string,long>(path=>0)});var pool=fixture.Pool(1);
                byte[] pack=File.ReadAllBytes(Path.Combine(fixture.Shared,"pack-0000.pak")),index=File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx"));
                try
                {
                    object[] args={fixture.Input(0),null};Assert.IsFalse((bool)pool.GetType().GetMethod("TryEnqueue").Invoke(pool,args));StringAssert.Contains("reserve",(string)args[1]);
                    Assert.AreEqual(0,pool.GetType().GetProperty("Outstanding").GetValue(pool));Assert.AreEqual(0,((IList)Get(pool,"workers")).Count);Assert.IsFalse(File.Exists(fixture.Checkpoint));
                    CollectionAssert.AreEqual(pack,File.ReadAllBytes(Path.Combine(fixture.Shared,"pack-0000.pak")));CollectionAssert.AreEqual(index,File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx")));
                }
                finally{((IDisposable)pool).Dispose();exchange.Invoke(null,new[]{old});}
            }
        }
        [Test]
        public void WriterUsesCapturedPathsAndNeverCallsTheMainThreadStorageProvider()
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new ManualResetEventSlim(false))
            {
                int main=Thread.CurrentThread.ManagedThreadId,calls=0;string poison=fixture.Root+"_not_the_captured_root";
                var exchange=Cache.GetMethod("ExchangeEditorAvailableBytesForContractTesting",S);
                var old=exchange.Invoke(null,new object[]{new Func<string,long>(path=>{Assert.AreEqual(main,Thread.CurrentThread.ManagedThreadId);calls++;return new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;})});
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="pending-publication"){entered.Set();release.Wait(5000);}});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Assert.IsTrue(entered.Wait(5000));Assert.AreEqual(1,calls);
                    Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{poison});release.Set();Wait(()=>(int)Get(pool,"writerJobs")==1);Call(pool,"DrainAcknowledgements");
                    Assert.AreEqual(1,calls);Assert.IsFalse(Directory.Exists(poison));Assert.AreEqual(1,fixture.Stats().ConditionMappingCount);Assert.AreEqual(1,fixture.Acknowledged.Count);Assert.IsNull(Get(fixture.Acknowledged[0],"Error"));
                    StringAssert.Contains("completed=1\n",File.ReadAllText(fixture.Checkpoint));StringAssert.Contains("completed=1\n",File.ReadAllText(Path.Combine(fixture.Root,"resume-state.txt")));
                }
                finally{release.Set();((IDisposable)pool).Dispose();exchange.Invoke(null,new[]{old});}
            }
        }

        [Test]
        public void FourInFlightResultsCanUseOnlyTwoComputeWorkers()
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new CountdownEvent(2))
            {
                C.GetField("editorPhase126Capacity",S).SetValue(null,4);var pool=fixture.Pool(2);
                C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(i=>{if(i<2){entered.Signal();release.Wait(5000);}}));
                try
                {
                    for(int i=0;i<4;i++)Call(pool,"Enqueue",fixture.Input(i));Assert.IsTrue(entered.Wait(5000));Assert.AreEqual(2,Get(pool,"PeakActive"));Assert.AreEqual(4,Get(pool,"PeakOutstanding"));
                    Assert.Throws<TargetInvocationException>(()=>Call(pool,"Enqueue",fixture.Input(4)));release.Set();Wait(()=>(int)Get(pool,"writerJobs")==4);Call(pool,"DrainAcknowledgements");Assert.AreEqual(4,fixture.Acknowledged.Count);Assert.AreEqual(4,fixture.Stats().ConditionMappingCount);
                }
                finally{release.Set();((IDisposable)pool).Dispose();}
            }
        }

        [TestCase(2)][TestCase(3)]
        public void LaterComputationCannotPublishOrAdvanceCursorBeforeItsPredecessor(int workers)
        {
            using(var fixture=new Fixture())using(var first=new ManualResetEventSlim(false))using(var later=new ManualResetEventSlim(false))
            {
                var pool=fixture.Pool(workers);
                C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(i=>{if(i==0)first.Wait(5000);else later.Set();}));
                try
                {
                    for(int i=0;i<3;i++)Call(pool,"Enqueue",fixture.Input(i));Assert.IsTrue(later.Wait(5000));Wait(()=>(int)Get(pool,"Finished")>=1);
                    Assert.AreEqual(0,fixture.Stats().ConditionMappingCount);Assert.IsFalse(File.Exists(fixture.Checkpoint));Assert.AreEqual(0,fixture.Acknowledged.Count);
                    first.Set();Wait(()=>(int)Get(pool,"writerJobs")==3);Call(pool,"DrainAcknowledgements");
                    Assert.AreEqual(3,fixture.Acknowledged.Count);Assert.AreEqual(3,fixture.Stats().ConditionMappingCount);StringAssert.Contains("completed=3\n",File.ReadAllText(fixture.Checkpoint));
                    for(int i=0;i<3;i++){var result=fixture.Acknowledged[i];Assert.IsNull(Get(result,"Error"));Assert.IsTrue((bool)Get(result,"DurablePublished"));Assert.AreEqual(i,Get(Get(Get(result,"Input"),"Context"),"Climate"));}
                }
                finally{first.Set();((IDisposable)pool).Dispose();}
            }
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void AllRetentionIncludingUnacknowledgedWriterResultsIsBounded(int workers)
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new CountdownEvent(workers))
            {
                var pool=fixture.Pool(workers);C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(i=>{if(i<workers){entered.Signal();release.Wait(5000);}}));
                try
                {
                    for(int i=0;i<workers+1;i++)Call(pool,"Enqueue",fixture.Input(i));Assert.IsTrue(entered.Wait(5000));
                    Assert.AreEqual(workers+1,pool.GetType().GetProperty("Outstanding").GetValue(pool));Assert.Throws<TargetInvocationException>(()=>Call(pool,"Enqueue",fixture.Input(7)));
                    Call(pool,"Cancel");release.Set();((IDisposable)pool).Dispose();Assert.AreEqual(0,fixture.Stats().ConditionMappingCount);Assert.IsFalse(File.Exists(fixture.Checkpoint));Assert.AreEqual(0,Get(pool,"active"));
                }
                finally{release.Set();((IDisposable)pool).Dispose();}
            }
        }
        [TestCase("compute")][TestCase("validated")][TestCase("pending-publication")]
        public void CancelDiscardsUnpublishedWorkAtEachWorkerBoundary(string stage)
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new ManualResetEventSlim(false))
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name==stage){entered.Set();release.Wait(5000);}});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Assert.IsTrue(entered.Wait(5000));Call(pool,"Cancel");release.Set();((IDisposable)pool).Dispose();
                    Assert.AreEqual(0,fixture.Stats().ConditionMappingCount);Assert.IsFalse(File.Exists(fixture.Checkpoint));Assert.AreEqual(0,fixture.Acknowledged.Count);
                }
                finally{release.Set();((IDisposable)pool).Dispose();}
            }
        }
        [Test]
        public void PauseQuiescesBeforeAcknowledgementAndResumeUsesTheSameResult()
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new ManualResetEventSlim(false))
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="validated"){entered.Set();release.Wait(5000);}});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Assert.IsTrue(entered.Wait(5000));Call(pool,"RequestPause");release.Set();Wait(()=>(bool)pool.GetType().GetProperty("IsQuiescent").GetValue(pool));
                    var clock=Get(fixture.Host,"activeClock");Call(clock,"Pause");double seconds=(double)clock.GetType().GetProperty("Seconds").GetValue(clock);Thread.Sleep(100);
                    Assert.AreEqual(seconds,(double)clock.GetType().GetProperty("Seconds").GetValue(clock),0.005);Assert.AreEqual(0,fixture.Stats().ConditionMappingCount);
                    Call(clock,"Resume");Call(pool,"Resume");Wait(()=>(int)Get(pool,"writerJobs")==1);Call(pool,"DrainAcknowledgements");Assert.AreEqual(1,fixture.Acknowledged.Count);Assert.AreEqual(1,fixture.Stats().ConditionMappingCount);
                }
                finally{release.Set();((IDisposable)pool).Dispose();}
            }
        }
        [Test]
        public void CancelDuringAtomicPublicationAcknowledgesItsCommittedPrefixOnly()
        {
            using(var fixture=new Fixture())using(var release=new ManualResetEventSlim(false))using(var entered=new ManualResetEventSlim(false))
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="checkpoint-durable"){entered.Set();release.Wait(5000);}});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Call(pool,"Enqueue",fixture.Input(1));Assert.IsTrue(entered.Wait(5000));
                    StringAssert.Contains("completed=1\n",File.ReadAllText(fixture.Checkpoint));Assert.AreEqual(0,fixture.Acknowledged.Count);
                    bool foregroundRan=false;Call(pool,"ForegroundResume",new Action(()=>foregroundRan=true));Assert.IsFalse(foregroundRan,"foreground resume must not race a writer's temporary file");
                    Call(pool,"Cancel");release.Set();((IDisposable)pool).Dispose();Assert.AreEqual(1,fixture.Stats().ConditionMappingCount);Assert.AreEqual(1,fixture.Acknowledged.Count);Assert.IsTrue((bool)Get(fixture.Acknowledged[0],"DurablePublished"));
                    StringAssert.Contains("completed=1\n",File.ReadAllText(fixture.Checkpoint));StringAssert.Contains("completed=1\n",File.ReadAllText(Path.Combine(fixture.Root,"resume-state.txt")));
                }
                finally{release.Set();((IDisposable)pool).Dispose();}
            }
        }
        [Test]
        public void FaultAfterMappingLeavesCursorBehindAndRetryDoesNotDuplicateMapping()
        {
            using(var fixture=new Fixture())
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="mapping-durable")throw new IOException("injected mapping/cursor interruption");});
                try{Call(pool,"Enqueue",fixture.Input(0));Wait(()=>(int)Get(pool,"writerJobs")==1);Call(pool,"DrainAcknowledgements");Assert.AreEqual(1,fixture.Stats().ConditionMappingCount);Assert.IsFalse(File.Exists(fixture.Checkpoint));Assert.IsFalse((bool)Get(fixture.Acknowledged[0],"DurablePublished"));}
                finally{((IDisposable)pool).Dispose();}
                byte[] pack=File.ReadAllBytes(Path.Combine(fixture.Shared,"pack-0000.pak")),index=File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx"));Hook(null);pool=fixture.Pool(1);
                try{Call(pool,"Enqueue",fixture.Input(0));Wait(()=>(int)Get(pool,"writerJobs")==1);Call(pool,"DrainAcknowledgements");Assert.AreEqual(1,fixture.Stats().ConditionMappingCount);StringAssert.Contains("completed=1\n",File.ReadAllText(fixture.Checkpoint));CollectionAssert.AreEqual(pack,File.ReadAllBytes(Path.Combine(fixture.Shared,"pack-0000.pak")));CollectionAssert.AreEqual(index,File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx")));}
                finally{((IDisposable)pool).Dispose();}
            }
        }
        [Test]
        public void StoppedPublisherRefusesProducerAdmissionWithoutAnUnwindException()
        {
            using(var fixture=new Fixture())
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="mapping-durable")throw new IOException("injected asynchronous publication failure");});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Wait(()=>(int)Get(pool,"writerJobs")==1);
                    byte[] index=File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx"));object[] args={fixture.Input(1),null};
                    Assert.IsFalse((bool)pool.GetType().GetMethod("TryEnqueue").Invoke(pool,args));StringAssert.Contains("stopping",(string)args[1]);
                    Call(pool,"DrainAcknowledgements");Assert.AreEqual(1,fixture.Acknowledged.Count);Assert.IsNotNull(Get(fixture.Acknowledged[0],"Error"));
                    CollectionAssert.AreEqual(index,File.ReadAllBytes(Path.Combine(fixture.Shared,"index-00.idx")));Assert.IsFalse(File.Exists(fixture.Checkpoint));
                }
                finally{((IDisposable)pool).Dispose();}
            }
        }
        [Test]
        public void FaultAfterDurableCursorCannotRetractTheCommittedAcknowledgement()
        {
            using(var fixture=new Fixture())
            {
                var pool=fixture.Pool(1);Hook((name,i)=>{if(name=="checkpoint-durable")throw new IOException("injected acknowledgement interruption");});
                try
                {
                    Call(pool,"Enqueue",fixture.Input(0));Wait(()=>(int)Get(pool,"writerJobs")==1);Call(pool,"DrainAcknowledgements");
                    Assert.AreEqual(1,fixture.Acknowledged.Count);Assert.IsTrue((bool)Get(fixture.Acknowledged[0],"DurablePublished"));Assert.IsTrue((bool)Get(fixture.Acknowledged[0],"StopAfterAcknowledgement"));Assert.IsNull(Get(fixture.Acknowledged[0],"Error"));StringAssert.Contains("completed=1\n",File.ReadAllText(fixture.Checkpoint));
                }
                finally{((IDisposable)pool).Dispose();}
            }
        }
    }
}
#endif
