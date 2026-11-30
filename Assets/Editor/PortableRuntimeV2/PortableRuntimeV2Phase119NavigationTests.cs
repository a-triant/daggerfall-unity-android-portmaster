#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase119NavigationTests
    {
        private const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type M = typeof(PortableRuntimeV2OptimizationManager), C = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private GameObject host;
        private PortableRuntimeV2OptimizationManager manager;
        private PortableRuntimeV2RuntimeCookerPoc driver;
        private object oldOwner;
        private string oldRoot, root;
        private static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, I).Invoke(o, args);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, I).SetValue(o, value);
        private static object Get(object o, string name) => o.GetType().GetField(name, I).GetValue(o);
        private int Selection => (int)Get(manager, "selectedRow");
        private void Page(string name, int selected = 0)
        { Set(manager, "page", Enum.Parse(Get(manager, "page").GetType(), name)); Set(manager, "selectedRow", selected); }
        private void Move(int direction) => Call(manager, "HandleControllerNavigation", direction, false, false, 10f);
        private void Running(bool paused = false)
        { Set(driver,"busy",true); Set(driver,"activeJobKind","far"); Set(driver,"paused",paused); Set(driver,"pauseRequested",paused); }

        [SetUp] public void Setup()
        {
            root=Path.Combine(Path.GetTempPath(),"prv2-phase119-"+Guid.NewGuid().ToString("N"));
            var cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
            oldRoot=(string)cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{root});
            oldOwner=C.GetField("owner",S).GetValue(null);
            host=new GameObject("Phase119 controller contract"); host.SetActive(false);
            manager=host.AddComponent<PortableRuntimeV2OptimizationManager>(); driver=host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            C.GetField("owner",S).SetValue(null,driver);
        }
        [TearDown] public void Teardown()
        {
            Set(driver,"busy",false); C.GetField("owner",S).SetValue(null,oldOwner);
            C.GetNestedType("PocCache",BindingFlags.NonPublic).GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{oldRoot});
            UnityEngine.Object.DestroyImmediate(host);
            if(Directory.Exists(root)) Directory.Delete(root,true);
        }

        [TestCase(false)] [TestCase(true)]
        public void PhysicalButtonDirectionsTraverseOnlyHorizontalJobControls(bool paused)
        {
            Running(paused); Page("JobStatus");
            // This is the real managed decoder of the loader's joystick 16..19,
            // passed to the same held-controller handler as Update, not key events.
            Func<bool,bool,bool,bool,int> decode=(u,d,l,r)=>(int)M.GetMethod("ResolveDpadKeyDirection",S).Invoke(null,new object[]{u,d,l,r});
            Move(decode(false,false,false,true)); Assert.AreEqual(1,Selection);
            Move(decode(true,false,false,false)); Assert.AreEqual(1,Selection);
            Move(decode(false,true,false,false)); Assert.AreEqual(1,Selection);
            Move(decode(false,false,false,true)); Assert.AreEqual(2,Selection);
            Move(decode(false,false,true,false)); Assert.AreEqual(1,Selection);
            Assert.IsFalse((bool)Get(driver,"cancelRequested")); Assert.AreEqual(paused,Get(driver,"pauseRequested"));
        }

        [TestCase("Main",4)] [TestCase("ArrayActions",4)]
        [TestCase("ArrayFreshActions",2)]
        [TestCase("ConfirmFreshArray",1)] [TestCase("FarActions",6)]
        [TestCase("FarRangeActions",8)] [TestCase("OptimizationSettings",5)]
        [TestCase("FreshActions",2)] [TestCase("ConfirmFreshRebuild",1)]
        public void VerticalPagesDoNotMoveSidewaysOrExecuteCommands(string page,int last)
        {
            Page(page); Move(2); Assert.AreEqual(0,Selection); Move(1); Assert.AreEqual(1,Selection);
            Move(-2); Assert.AreEqual(1,Selection); Move(-1); Assert.AreEqual(0,Selection);
            Assert.IsFalse((bool)Get(driver,"busy")); Assert.IsFalse((bool)Get(driver,"cancelRequested"));
            // Repeated vertical navigation clamps at the actual last control.
            for(int i=0;i<last+3;i++) Call(manager,"ApplyNavigationDirection",1);
            Assert.AreEqual(last,Selection);
        }

        [Test] public void HeldRepeatIsImmediateThenBoundedAndReleaseOrDirectionChangeRestarts()
        {
            Func<int,float,bool> repeat=(d,t)=>(bool)Call(manager,"ShouldRepeatNavigation",d,t);
            Assert.IsTrue(repeat(2,1f)); Assert.IsFalse(repeat(2,1.1f)); Assert.IsTrue(repeat(2,1.23f));
            Assert.IsFalse(repeat(2,1.24f)); Assert.IsTrue(repeat(-2,1.25f));
            Assert.IsFalse(repeat(0,1.26f)); Assert.IsTrue(repeat(-2,1.27f));
        }

        [Test] public void DpadCannotFocusScrollOrFollowJournalAndCannotAccidentallyCancel()
        {
            Running(); Page("JobStatus"); Set(manager,"detailScroll",new Vector2(0,120)); Set(manager,"followJournal",false);
            Set(manager,"journalMaximum",1000f);
            foreach(int direction in new[]{2,1,-1,-2,1,2})
                Call(manager,"HandleControllerNavigation",direction,true,false,Time.unscaledTime+10f);
            Assert.AreEqual(120,((Vector2)Get(manager,"detailScroll")).y); Assert.IsFalse((bool)Get(manager,"followJournal"));
            Assert.IsNull(M.GetField("journalFocused",I)); Assert.IsFalse((bool)Get(driver,"cancelRequested")); Assert.IsFalse((bool)Get(driver,"pauseRequested"));
        }

        [Test] public void DisabledPendingCommandsAreSkippedAndCannotActivate()
        {
            Running(); Page("JobStatus",1); Set(driver,"cancelRequested",true);
            Call(manager,"ActivateSelected"); Assert.IsFalse((bool)Get(driver,"pauseRequested"));
            Move(-2); Assert.AreEqual(1,Selection,"No enabled control to the left"); Move(2); Assert.AreEqual(2,Selection);
            Set(driver,"cancelRequested",false); Set(driver,"pauseRequested",true); Page("JobStatus",0);
            Call(manager,"ActivateSelected"); Assert.IsFalse((bool)Get(driver,"paused"));
            Assert.IsFalse((bool)Call(manager,"IsControlEnabled",0,PortableRuntimeV2RuntimeCookerPoc.GetJobStatus()));
            Page("FarRangeActions",6); Assert.IsFalse((bool)Call(manager,"IsControlEnabled",6,PortableRuntimeV2RuntimeCookerPoc.GetJobStatus()));
        }

        [Test] public void AcceptDispatchesPauseResumeAndCancelOnlyOnEnabledFocusedControl()
        {
            Running(); Page("JobStatus"); Call(manager,"HandleControllerNavigation",0,true,false,1f);
            Assert.IsTrue((bool)Get(driver,"pauseRequested")); Set(driver,"paused",true);
            Call(manager,"HandleControllerNavigation",0,true,false,2f); Assert.IsFalse((bool)Get(driver,"pauseRequested"));
            Page("JobStatus",1); Call(manager,"HandleControllerNavigation",0,true,false,3f); Assert.IsTrue((bool)Get(driver,"cancelRequested"));
        }

        [Test] public void BackRetainsContextAndConfirmationDefaultsToBack()
        {
            Page("FarActions",5); Call(manager,"ActivateSelected"); Assert.AreEqual("FreshActions",Get(manager,"page").ToString()); Assert.AreEqual(2,Selection);
            Page("FreshActions",0); Call(manager,"ActivateSelected"); Assert.AreEqual("ConfirmFreshRebuild",Get(manager,"page").ToString()); Assert.AreEqual(1,Selection);
            Move(2); Assert.AreEqual(1,Selection); Move(-1); Assert.AreEqual(0,Selection);
            Call(manager,"HandleControllerNavigation",0,false,true,1f); Assert.AreEqual("FreshActions",Get(manager,"page").ToString()); Assert.AreEqual(2,Selection);
            Set(manager,"jobReturnPage",Enum.Parse(Get(manager,"page").GetType(),"ArrayActions")); Running(); Page("JobStatus",2);
            Call(manager,"HandleControllerNavigation",0,false,true,2f); Assert.AreEqual("ArrayActions",Get(manager,"page").ToString()); Assert.IsTrue((bool)Get(driver,"pauseRequested")); Assert.IsFalse((bool)Get(driver,"cancelRequested"));
        }

        [Test] public void Actual640By480ControlRectsRemainInPanelAndExcludeConsole()
        {
            Running(); Page("JobStatus"); Rect console=new Rect(26,218,588,182);
            for(int row=0;row<3;row++)
            { var rect=(Rect)Call(manager,"GetControlRect",row,3); Assert.IsFalse(rect.Overlaps(console)); Assert.LessOrEqual(rect.xMax,614); Assert.LessOrEqual(rect.yMax,440); Assert.AreEqual(412,rect.y); }
            for(int row=0;row<2;row++)
            { Rect a=(Rect)Call(manager,"GetControlRect",row,3),b=(Rect)Call(manager,"GetControlRect",row+1,3); Assert.Less(a.xMax,b.xMin); }
        }

        [Test] public void OnlyRightStickResolverChangesLogPositionAndAutoFollowThresholdStaysIntact()
        {
            var method=M.GetMethod("ResolveLogScroll",S);
            Assert.AreEqual(120f,method.Invoke(null,new object[]{120f,0f,1f}));
            Assert.Less((float)method.Invoke(null,new object[]{120f,1f,0.1f}),120f);
            Assert.Greater((float)method.Invoke(null,new object[]{120f,-1f,0.1f}),120f);
            Assert.IsTrue((bool)M.GetMethod("IsJournalAtBottom",S).Invoke(null,new object[]{998f,1000f}));
            Assert.IsFalse((bool)M.GetMethod("IsJournalAtBottom",S).Invoke(null,new object[]{997f,1000f}));
        }

        [Test] public void MainDiagnosticMemoryClockSamplesOncePerQuarterSecond()
        {
            var t=C.GetNestedType("MainMemorySampleClock",BindingFlags.NonPublic); var clock=Activator.CreateInstance(t,true);
            var due=t.GetMethod("Due"); long f=System.Diagnostics.Stopwatch.Frequency;
            Assert.IsTrue((bool)due.Invoke(clock,new object[]{0L})); Assert.IsFalse((bool)due.Invoke(clock,new object[]{f/8}));
            Assert.IsTrue((bool)due.Invoke(clock,new object[]{f/4})); Assert.IsFalse((bool)due.Invoke(clock,new object[]{f/4+1}));
            Assert.IsTrue((bool)due.Invoke(clock,new object[]{f}));
        }
    }
}
#endif
