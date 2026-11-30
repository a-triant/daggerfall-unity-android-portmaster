#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase136ManagerTests
    {
        const BindingFlags I=BindingFlags.Instance|BindingFlags.NonPublic,S=BindingFlags.Static|BindingFlags.NonPublic;
        static readonly Type M=typeof(PortableRuntimeV2OptimizationManager),Page=M.GetNestedType("Page",BindingFlags.NonPublic);
        GameObject host;PortableRuntimeV2OptimizationManager manager;
        [SetUp]public void SetUp(){host=new GameObject("Phase136 manager contract");host.SetActive(false);manager=host.AddComponent<PortableRuntimeV2OptimizationManager>();}
        [TearDown]public void End(){Object.DestroyImmediate(host);}
        void Set(string n,object v)=>M.GetField(n,I).SetValue(manager,v);
        object Get(string n)=>M.GetField(n,I).GetValue(manager);
        object Call(string n,params object[] args)=>M.GetMethod(n,I).Invoke(manager,args);
        void State(string page,int selected){Set("page",Enum.Parse(Page,page));Set("selectedRow",selected);}
        [Test]public void RemovedExperimentIsAbsentWhileNormalFarActionsRemain()
        {
            CollectionAssert.DoesNotContain(Enum.GetNames(Page),"FarArchitectureExperiment");
            string[] rows=(string[])M.GetMethod("GetActionRows",S).Invoke(null,new object[]{true});CollectionAssert.Contains(rows,"Prepare All FAR / Resume");CollectionAssert.Contains(rows,"Fresh-cache rebuild");foreach(string s in rows)StringAssert.DoesNotContain("experiment",s.ToLowerInvariant());
            Assert.IsNull(typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod("TryStartFarArchitectureExperiment",BindingFlags.Public|BindingFlags.Static));
        }
        [Test]public void ArrayFreshRequiresExplicitConfirmationWithBackInitiallySelected()
        {
            string[] rows=(string[])M.GetMethod("GetActionRows",S).Invoke(null,new object[]{false});CollectionAssert.AreEqual(new[]{"Array Prepare / Resume","Array Verify","Array Reload","Fresh Array Generation...","Back"},rows);
            State("ArrayActions",3);Call("ActivateSelected");Assert.AreEqual("ArrayFreshActions",Get("page").ToString());Assert.AreEqual(2,Get("selectedRow"));Set("selectedRow",0);Call("ActivateSelected");Assert.AreEqual("ConfirmFreshArray",Get("page").ToString());Assert.AreEqual(1,Get("selectedRow"));Call("ActivateSelected");Assert.AreEqual("ArrayFreshActions",Get("page").ToString());
        }
        [Test]public void ArrayPagesUseSpatialFocusAndBackReturnsToTheirActualParents()
        {
            State("ArrayFreshActions",0);Call("ApplyNavigationDirection",1);Assert.AreEqual(1,Get("selectedRow"));Call("ApplyNavigationDirection",2);Assert.AreEqual(1,Get("selectedRow"));Call("GoBack");Assert.AreEqual("ArrayActions",Get("page").ToString());Assert.AreEqual(3,Get("selectedRow"));
            State("ConfirmFreshArray",0);Call("GoBack");Assert.AreEqual("ArrayFreshActions",Get("page").ToString());Assert.AreEqual(2,Get("selectedRow"));
        }
    }
}
#endif
