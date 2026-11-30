#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase119CoroutineTests
    {
        private const BindingFlags I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc);
        private string oldRoot, root;
        private GameObject host;
        private PortableRuntimeV2RuntimeCookerPoc driver;
        [SetUp] public void Setup(){root=Path.Combine(Path.GetTempPath(),"prv2-phase119-nested-"+Guid.NewGuid().ToString("N"));oldRoot=(string)C.GetNestedType("PocCache",BindingFlags.NonPublic).GetMethod("ExchangeEditorRootForContractTesting",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Invoke(null,new object[]{root});host=new GameObject("Phase119 nested FAR contracts");host.SetActive(false);driver=host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();}
        [TearDown] public void Teardown(){UnityEngine.Object.DestroyImmediate(host);C.GetNestedType("PocCache",BindingFlags.NonPublic).GetMethod("ExchangeEditorRootForContractTesting",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Invoke(null,new object[]{oldRoot});if(Directory.Exists(root))Directory.Delete(root,true);}
        private IEnumerator Guard(IEnumerator body,out object result)
        {result=Activator.CreateInstance(C.GetNestedType("FarTargetResult",BindingFlags.NonPublic),true);return (IEnumerator)C.GetMethod("GuardTargetRoutine",I).Invoke(driver,new[]{(object)body,result});}
        private static object Value(object o,string field)=>o.GetType().GetField(field,I).GetValue(o);
        private static IEnumerator Empty(){yield break;}
        private static IEnumerator Children(int count){for(int i=0;i<count;i++)yield return Empty();}
        private static IEnumerator Leaves(object marker){yield return Children(8);yield return null;yield return marker;yield return Children(8);}
        private static IEnumerator Failing(List<string> retired,bool cancel)
        {try{yield return Empty();if(cancel)throw new OperationCanceledException("controlled cancel");throw new InvalidOperationException("nested failure");}finally{retired.Add("child");}}
        private static IEnumerator Parent(List<string> retired,bool cancel)
        {try{yield return Failing(retired,cancel);}finally{retired.Add("parent");}}
        private static IEnumerator Depth(int count){if(count>0)yield return Depth(count-1);else yield return null;}

        [Test] public void EmptyNestedCheckpointsAreNotExposedAsFrameWaits()
        {var routine=Guard(Children(32),out object result);Assert.IsFalse(routine.MoveNext());Assert.IsFalse((bool)Value(result,"Cancelled"));}
        [Test] public void ExplicitWorkerWaitAndOtherYieldInstructionsKeepOrder()
        {object marker=new object();var routine=Guard(Leaves(marker),out _);Assert.IsTrue(routine.MoveNext());Assert.IsNull(routine.Current);Assert.IsTrue(routine.MoveNext());Assert.AreSame(marker,routine.Current);Assert.IsFalse(routine.MoveNext());}
        [TestCase(false)] [TestCase(true)] public void NestedFailureOrCancellationIsContainedAndDisposesAllOwnedIterators(bool cancel)
        {var retired=new List<string>();var routine=Guard(Parent(retired,cancel),out object result);Assert.IsFalse(routine.MoveNext());Assert.AreEqual(cancel,Value(result,"Cancelled"));StringAssert.Contains(cancel?"controlled cancel":"nested failure",(string)Value(result,"Detail"));CollectionAssert.AreEqual(new[]{"child","parent"},retired);}
        [Test] public void StoppingGuardedRoutineDisposesTheEntireLiveChain()
        {var retired=new List<string>();IEnumerator Child(){try{yield return null;}finally{retired.Add("child");}}IEnumerator Root(){try{yield return Child();}finally{retired.Add("parent");}}var routine=Guard(Root(),out _);Assert.IsTrue(routine.MoveNext());((IDisposable)routine).Dispose();CollectionAssert.AreEqual(new[]{"child","parent"},retired);}
        [Test] public void PathologicalEmptyChainHasABoundedAdvanceLimit()
        {var routine=Guard(Children(10000),out _);Assert.IsTrue(routine.MoveNext());Assert.IsNull(routine.Current);((IDisposable)routine).Dispose();}
        [Test] public void ExcessiveNestingFailsClosed()
        {var routine=Guard(Depth(65),out object result);Assert.IsFalse(routine.MoveNext());StringAssert.Contains("nesting exceeds 64",(string)Value(result,"Detail"));}
        [Test] public void CheapRealSafeCheckpointsCompleteWithinTheSameSlice()
        {C.GetField("activeJobKind",I).SetValue(driver,"far");object budget=C.GetField("checkpointBudget",I).GetValue(driver);IEnumerator Body(){for(int i=0;i<32;i++){budget.GetType().GetMethod("Resume").Invoke(budget,new object[]{System.Diagnostics.Stopwatch.GetTimestamp()});yield return (IEnumerator)C.GetMethod("SafeCheckpoint",I).Invoke(driver,null);}}var routine=Guard(Body(),out _);Assert.IsFalse(routine.MoveNext());Assert.AreEqual(0L,C.GetField("checkpointYieldCount",I).GetValue(driver));}
        [Test] public void PauseStillYieldsAndCancelReleasesThePauseLoop()
        {C.GetField("activeJobKind",I).SetValue(driver,"far");C.GetField("pauseRequested",I).SetValue(driver,true);var routine=Guard((IEnumerator)C.GetMethod("SafeCheckpoint",I).Invoke(driver,null),out _);Assert.IsTrue(routine.MoveNext());Assert.IsNull(routine.Current);Assert.IsTrue(routine.MoveNext());Assert.IsTrue((bool)C.GetField("paused",I).GetValue(driver));C.GetField("cancelRequested",I).SetValue(driver,true);Assert.IsFalse(routine.MoveNext());Assert.IsFalse((bool)C.GetField("paused",I).GetValue(driver));}
    }
}
#endif
