#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase130InputTests
    {
        internal const string ContractRevision="phase130-polling-2";
        private const BindingFlags I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        private static readonly Type M=typeof(PortableRuntimeV2OptimizationManager),C=typeof(PortableRuntimeV2RuntimeCookerPoc);
        private GameObject host;private PortableRuntimeV2OptimizationManager manager;private PortableRuntimeV2RuntimeCookerPoc driver;
        private object oldOwner,oldManager;private string root,oldRoot;
        private readonly HashSet<KeyCode> held=new HashSet<KeyCode>(),pressed=new HashSet<KeyCode>();
        private readonly Dictionary<string,float> axes=new Dictionary<string,float>();private float now=1f;
        private static void Set(object o,string n,object v)=>o.GetType().GetField(n,I).SetValue(o,v);
        private static object Get(object o,string n)=>o.GetType().GetField(n,I).GetValue(o);
        private static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,I).Invoke(o,args);
        private int Row=>(int)Get(manager,"selectedRow");
        private string PageName=>Get(manager,"page").ToString();
        private void Page(string name,int row=0){Set(manager,"page",Enum.Parse(Get(manager,"page").GetType(),name));Set(manager,"selectedRow",row);}
        private void Backend(string n,object value)=>M.GetField(n,S).SetValue(null,value);
        private void Frame(params KeyCode[] keys)
        {
            pressed.Clear();foreach(var key in keys)if(!held.Contains(key))pressed.Add(key);
            held.Clear();foreach(var key in keys)held.Add(key);
            Call(manager,"Update");now+=0.016f;
        }
        private void Press(KeyCode key){Frame(key);Frame();}
        private void Open(){PortableRuntimeV2OptimizationManager.OpenFromStartupWizard();Frame();Assert.IsFalse((bool)Get(manager,"waitingForInputRelease"));}
        private void Running(bool paused=false){Set(driver,"busy",true);Set(driver,"activeJobKind","far");Set(driver,"paused",paused);Set(driver,"pauseRequested",paused);}
        [SetUp] public void Setup()
        {
            held.Clear();pressed.Clear();axes.Clear();now=1f;
            root=Path.Combine(Path.GetTempPath(),"dfu-phase130-input-"+Guid.NewGuid().ToString("N"));
            oldRoot=(string)C.GetNestedType("PocCache",BindingFlags.NonPublic).GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{root});
            oldOwner=C.GetField("owner",S).GetValue(null);oldManager=M.GetField("instance",S).GetValue(null);
            host=new GameObject("Phase130 raw polling frames");host.SetActive(false);
            manager=host.AddComponent<PortableRuntimeV2OptimizationManager>();driver=host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            C.GetField("owner",S).SetValue(null,driver);M.GetField("instance",S).SetValue(null,manager);Set(manager,"visible",false);
            Backend("editorMenuHeld",new Func<KeyCode,bool>(k=>held.Contains(k)));Backend("editorMenuPressed",new Func<KeyCode,bool>(k=>pressed.Contains(k)));
            Backend("editorMenuAxis",new Func<string,float>(k=>axes.TryGetValue(k,out float v)?v:0f));Backend("editorMenuMouse",new Func<int,bool>(k=>false));
            Backend("editorMenuTime",new Func<float>(()=>now));Backend("editorMenuDelta",new Func<float>(()=>0.1f));
        }
        [TearDown] public void Cleanup()
        {
            foreach(var n in new[]{"editorMenuHeld","editorMenuPressed","editorMenuAxis","editorMenuMouse","editorMenuTime","editorMenuDelta"})Backend(n,null);
            Set(driver,"busy",false);C.GetField("owner",S).SetValue(null,oldOwner);M.GetField("instance",S).SetValue(null,oldManager);
            C.GetNestedType("PocCache",BindingFlags.NonPublic).GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{oldRoot});
            Object.DestroyImmediate(host);if(Directory.Exists(root))Directory.Delete(root,true);
        }
        [Test] public void EntryWaitsForPhysicalReleaseThenAllFourDpadKeysReachSpatialFocus()
        {
            held.Add(KeyCode.JoystickButton17);PortableRuntimeV2OptimizationManager.OpenFromStartupWizard();Frame(KeyCode.JoystickButton17);
            Assert.IsTrue((bool)Get(manager,"waitingForInputRelease"));Assert.AreEqual(0,Row);
            Frame();Assert.IsFalse((bool)Get(manager,"waitingForInputRelease"));Press(KeyCode.JoystickButton17);Assert.AreEqual(1,Row);
            Press(KeyCode.JoystickButton16);Assert.AreEqual(0,Row);
            Running();Page("JobStatus");Press(KeyCode.JoystickButton19);Assert.AreEqual(1,Row);Press(KeyCode.JoystickButton18);Assert.AreEqual(0,Row);
        }
        [Test] public void RepeatedPressReleaseAndHeldRepeatUseUpdatePolling()
        {
            Open();Frame(KeyCode.JoystickButton17);Assert.AreEqual(1,Row);now=1.1f;Frame(KeyCode.JoystickButton17);Assert.AreEqual(1,Row);
            now=1.25f;Frame(KeyCode.JoystickButton17);Assert.AreEqual(2,Row);Frame();Press(KeyCode.JoystickButton17);Assert.AreEqual(3,Row);
        }
        [TestCase(false)] [TestCase(true)] public void FooterPauseResumeCancelAndBackRemainReachable(bool paused)
        {
            Open();Running(paused);Page("JobStatus");Press(KeyCode.JoystickButton19);Assert.AreEqual(1,Row);Press(KeyCode.JoystickButton19);Assert.AreEqual(2,Row);
            Press(KeyCode.JoystickButton16);Press(KeyCode.JoystickButton17);Assert.AreEqual(2,Row);
            Press(KeyCode.JoystickButton18);Press(KeyCode.JoystickButton18);Assert.AreEqual(0,Row);
            Press(KeyCode.JoystickButton0);Assert.AreEqual(!paused,(bool)Get(driver,"pauseRequested"));
            Set(driver,"pauseRequested",false);Press(KeyCode.JoystickButton19);Press(KeyCode.JoystickButton0);Assert.IsTrue((bool)Get(driver,"cancelRequested"));
        }
        [Test] public void DpadNeverScrollsJournalOrActivatesOnSameNavigationEdge()
        {
            Open();Running();Page("JobStatus");Set(manager,"detailScroll",new Vector2(0,120));Set(manager,"journalMaximum",1000f);Set(manager,"followJournal",false);
            foreach(var key in new[]{KeyCode.JoystickButton16,KeyCode.JoystickButton17,KeyCode.JoystickButton18,KeyCode.JoystickButton19}){Frame(key,KeyCode.JoystickButton0);Frame();}
            Assert.AreEqual(120f,((Vector2)Get(manager,"detailScroll")).y);Assert.IsFalse((bool)Get(manager,"followJournal"));Assert.IsFalse((bool)Get(driver,"pauseRequested"));Assert.IsFalse((bool)Get(driver,"cancelRequested"));
            axes["Axis5"]=1f;Frame();Assert.Less(((Vector2)Get(manager,"detailScroll")).y,120f);Assert.AreEqual(1,Row);
        }
        [Test] public void AnalogAndKeyboardUseSameExistingSpatialRouteWithoutJournalFocus()
        {
            Open();axes["Axis2"]=-1;Frame();Assert.AreEqual(1,Row);axes.Clear();Frame();Press(KeyCode.UpArrow);Assert.AreEqual(0,Row);
            Running();Page("JobStatus");Set(manager,"detailScroll",new Vector2(0,120));Set(manager,"journalMaximum",1000f);axes["Axis1"]=1;Frame();Assert.AreEqual(1,Row);Assert.AreEqual(120f,((Vector2)Get(manager,"detailScroll")).y);
        }
        [Test] public void ModalBackAndGameplayReentryRecoverFocusAfterNeutralFrame()
        {
            Open();Page("FreshActions");Press(KeyCode.JoystickButton0);Assert.AreEqual("ConfirmFreshRebuild",PageName);Assert.AreEqual(1,Row);
            Press(KeyCode.JoystickButton1);Assert.AreEqual("FreshActions",PageName);Assert.AreEqual(2,Row);Press(KeyCode.JoystickButton16);Assert.AreEqual(1,Row);
            Set(manager,"visible",false);Frame(KeyCode.JoystickButton6);Frame(KeyCode.JoystickButton6,KeyCode.JoystickButton7);
            Assert.IsTrue((bool)Get(manager,"visible"));Assert.IsTrue((bool)Get(manager,"waitingForInputRelease"));Assert.AreEqual("OptimizationSettings",PageName);
            Frame();Press(KeyCode.JoystickButton17);Assert.AreEqual(1,Row);Assert.IsFalse((bool)Get(driver,"busy"));
        }
    }
}
#endif
