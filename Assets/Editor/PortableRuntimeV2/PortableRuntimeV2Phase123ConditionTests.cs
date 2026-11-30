#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2Phase123ConditionTests
    {
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc);
        private const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,I=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        private static object New(string name){return Activator.CreateInstance(C.GetNestedType(name,BindingFlags.NonPublic),true);}
        private static void Set(object o,string n,object v){o.GetType().GetField(n,I).SetValue(o,v);}
        private static object Get(object o,string n){return o.GetType().GetField(n,I).GetValue(o);}
        private static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,I).Invoke(o,args);}
        [TearDown] public void Reset(){C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,null);C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,false);C.GetField("editorLegacyMeshHashAllocations",S).SetValue(null,false);}
        [Test] public void MeshFloatHashMatchesExactLegacyBits()
        {
            uint[] bits={0,0x80000000,1,0x7f800000,0xff800000,0x7fc01234,0xdeadbeef,0x3f800000};
            var old=C.GetMethod("HashFloat",S);var next=C.GetMethod("HashMeshFloat",S);
            foreach(uint raw in bits){float v=BitConverter.ToSingle(BitConverter.GetBytes(raw),0);object[] a={14695981039346656037UL,v},b={14695981039346656037UL,v};old.Invoke(null,a);next.Invoke(null,b);Assert.AreEqual(a[0],b[0],raw.ToString("X8"));}
        }
        private static IEnumerator Empty(){yield break;}
        private static IEnumerator Nested(){for(int i=0;i<32;i++)yield return Empty();yield return null;}
        [Test] public void OuterFarStepperEliminatesEmptyChildWaitsAndRetainsExplicitWait()
        {
            var wrap=C.GetMethod("WrapFarJobForScheduling",S);var optimized=(IEnumerator)wrap.Invoke(null,new object[]{"far",Nested()});Assert.IsTrue(optimized.MoveNext());Assert.IsNull(optimized.Current);Assert.IsFalse(optimized.MoveNext());
            C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,true);var legacy=(IEnumerator)wrap.Invoke(null,new object[]{"far",Nested()});int children=0;while(legacy.MoveNext())if(legacy.Current is IEnumerator)children++;Assert.AreEqual(32,children);
            var array=Nested();Assert.AreSame(array,wrap.Invoke(null,new object[]{"array",array}));
        }
        private static object Input(int ordinal)
        {
            var fixture=typeof(DaggerfallWorkshop.PortableRuntimeV2.Tests.PortableRuntimeV2FarSharedResourceContractTests).GetMethod("MakeGeometry",S);
            var geometry=(PortableRuntimeV2FarSharedGeometryPayload)fixture.Invoke(null,null);var context=New("FarSharedContext");
            Set(context,"GeometryIdentity",geometry.GeometryIdentity);Set(context,"SourceFingerprint",geometry.GeometrySourceFingerprint);Set(context,"PolicyFingerprint",geometry.PolicyFingerprint);Set(context,"Climate",ordinal);
            var input=New("ConditionSnapshot");Set(input,"Block","fixture");Set(input,"Context",context);Set(input,"Geometry",geometry);Set(input,"Vertices",geometry.Vertices);Set(input,"Normals",geometry.Normals);Set(input,"Indices",geometry.Indices);Set(input,"Slots",new[]{new[]{0,1,2}});Set(input,"MaterialColors",new[]{new Color32((byte)(ordinal+50),100,150,255)});return input;
        }
        private static object Pool(int workers)
        {return Activator.CreateInstance(C.GetNestedType("ConditionPipeline",BindingFlags.NonPublic),I,null,new object[]{null,workers,null},null);}
        [TestCase(2)][TestCase(3)] public void IndependentConditionsAreConcurrentBoundedAndDrainOnPausedCancel(int workers)
        {
            var entered=new CountdownEvent(workers);var release=new ManualResetEventSlim(false);object pool=Pool(workers);
            C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(ordinal=>{entered.Signal();release.Wait(5000);}));
            try
            {
                for(int i=0;i<workers+1;i++)Call(pool,"Enqueue",Input(i));
                Assert.IsTrue(entered.Wait(5000));Assert.AreEqual(workers,Get(pool,"PeakActive"));Assert.AreEqual(workers+1,Get(pool,"PeakOutstanding"));
                Assert.Throws<TargetInvocationException>(()=>Call(pool,"Enqueue",Input(0)));
                Call(pool,"RequestPause");release.Set();Assert.IsTrue(SpinWait.SpinUntil(()=>(bool)pool.GetType().GetProperty("IsQuiescent").GetValue(pool),5000));
                object[] take={null};Assert.IsFalse((bool)pool.GetType().GetMethod("TryTake").Invoke(pool,take));
                Call(pool,"Cancel");((IDisposable)pool).Dispose();Assert.AreEqual(0,Get(pool,"active"));Assert.AreEqual(0,pool.GetType().GetProperty("Outstanding").GetValue(pool));
            }
            finally{release.Set();((IDisposable)pool).Dispose();release.Dispose();entered.Dispose();}
        }
        [TestCase(2)][TestCase(3)] public void OutOfOrderResultsRemainOrderedAndMatchReferenceColors(int workers)
        {
            object pool=Pool(workers);var first=new ManualResetEventSlim(false);var later=new ManualResetEventSlim(false);
            C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(ordinal=>{if(ordinal==0)first.Wait(5000);else later.Set();}));
            try
            {
                for(int i=0;i<3;i++)Call(pool,"Enqueue",Input(i));Assert.IsTrue(later.Wait(5000));Assert.IsTrue(SpinWait.SpinUntil(()=>(int)Get(pool,"Finished")>=1,5000));
                object[] take={null};Assert.IsFalse((bool)pool.GetType().GetMethod("TryTake").Invoke(pool,take));first.Set();
                for(int i=0;i<3;i++)
                {
                    take=new object[]{null};Assert.IsTrue(SpinWait.SpinUntil(()=>(bool)pool.GetType().GetMethod("TryTake").Invoke(pool,take),5000));object result=take[0];Assert.IsNull(Get(result,"Error"));var input=Get(result,"Input");Assert.AreEqual(i,Get(Get(input,"Context"),"Climate"));
                    var colors=new[]{new Color32((byte)(i+50),100,150,255),new Color32((byte)(i+50),100,150,255),new Color32((byte)(i+50),100,150,255)};
                    Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(colors,out byte[] expected,out string error),error);CollectionAssert.AreEqual(expected,(byte[])Get(result,"ColorBytes"));
                }
            }
            finally{first.Set();((IDisposable)pool).Dispose();first.Dispose();later.Dispose();}
        }
        [Test] public void SnapshotBudgetRefusesUnsafeOrInvalidWork()
        {
            var method=C.GetMethod("ConditionSnapshotsFit",S);
            Assert.IsTrue((bool)method.Invoke(null,new object[]{12288,3}));
            foreach(var pair in new[]{new[]{65535,3},new[]{int.MaxValue,3},new[]{0,2},new[]{12288,4}})
                Assert.IsFalse((bool)method.Invoke(null,new object[]{pair[0],pair[1]}));
        }
        [TestCase(2)][TestCase(3)] public void CancelWithLaterCompletedResultsDisposesBeforeReplacement(int workers)
        {
            for(int cycle=0;cycle<3;cycle++)
            {
                object pool=Pool(workers);var first=new ManualResetEventSlim(false);
                C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(i=>{if(i==0)first.Wait(5000);}));
                try
                {
                    for(int i=0;i<workers;i++)Call(pool,"Enqueue",Input(i));
                    Assert.IsTrue(SpinWait.SpinUntil(()=>(int)Get(pool,"Finished")>=workers-1,5000));
                    object[] take={null};Assert.IsFalse((bool)pool.GetType().GetMethod("TryTake").Invoke(pool,take));
                    Call(pool,"Cancel");first.Set();((IDisposable)pool).Dispose();
                    Assert.AreEqual(0,Get(pool,"active"));Assert.AreEqual(0,pool.GetType().GetProperty("Outstanding").GetValue(pool));
                }
                finally{first.Set();((IDisposable)pool).Dispose();first.Dispose();}
            }
        }
        [Test] public void WorkerFailureIsReturnedWithoutPublicationOrLeak()
        {
            var pool=Pool(2);C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(i=>{throw new InvalidOperationException("injected condition failure");}));
            try{Call(pool,"Enqueue",Input(0));object[] args={null};Assert.IsTrue(SpinWait.SpinUntil(()=>(bool)pool.GetType().GetMethod("TryTake").Invoke(pool,args),5000));StringAssert.Contains("injected condition failure",(string)Get(args[0],"Error"));}
            finally{((IDisposable)pool).Dispose();Assert.AreEqual(0,Get(pool,"active"));}
        }
    }
}
#endif
