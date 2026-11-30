#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2Phase121CpuTests
    {
        private const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        private const BindingFlags I=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc);
        private GameObject go;
        private object host,worker;
        [SetUp] public void Setup(){go=new GameObject("Phase121 test");go.SetActive(false);host=go.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,true);worker=Activator.CreateInstance(C.GetNestedType("FarWorkerControl",BindingFlags.NonPublic),I,null,new[]{host},null);}
        [TearDown] public void Teardown(){((IDisposable)worker).Dispose();Object.DestroyImmediate(go);C.GetField("editorFarSilhouetteMode",S).SetValue(null,4);C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,false);Assert.AreEqual(0,C.GetField("editorFarSourceChildren",S).GetValue(null));}
        private static object Data(bool invalid=false)
        {
            var value=Activator.CreateInstance(C.GetNestedType("MeshCpuData",BindingFlags.NonPublic),true);
            Vector3[] v={new Vector3(-1,-1,-1),new Vector3(1,-1,-1),new Vector3(1,1,-1),new Vector3(-1,1,-1),new Vector3(-1,-1,1),new Vector3(1,-1,1),new Vector3(1,1,1),new Vector3(-1,1,1)};
            int[] ix={0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,1,2,6,1,6,5,0,4,7,0,7,3};
            var normals=new Vector3[v.Length];var colors=new Color32[v.Length];for(int j=0;j<v.Length;j++){normals[j]=v[j].normalized;colors[j]=new Color32(255,255,255,255);}
            value.GetType().GetField("Normals").SetValue(value,normals);value.GetType().GetField("Colors").SetValue(value,colors);
            value.GetType().GetField("Vertices").SetValue(value,v);value.GetType().GetField("Indices").SetValue(value,invalid?new[]{99,0,1}:ix);value.GetType().GetField("Bounds").SetValue(value,new Bounds(Vector3.zero,Vector3.one*2));return value;
        }
        [Test]
        public void MeasurementSinkIsOptInAndBounded()
        {
            var rows=(System.Collections.Generic.List<string>)C.GetField("editorFarCpuMeasurements",S).GetValue(null);rows.Clear();
            MethodInfo record=C.GetMethod("RecordEditorFarCpuMeasurement",S);
            C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,false);record.Invoke(null,new object[]{"inactive"});Assert.AreEqual(0,rows.Count);
            C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,true);
            for(int i=0;i<4100;i++)record.Invoke(null,new object[]{"bounded"});Assert.AreEqual(4096,rows.Count);rows.Clear();
        }
        [TestCase(0)][TestCase(4)]
        public void DiagnosticSamplingIsBoundedIndependentlyOfStageTransitions(int mode)
        {
            C.GetField("editorFarSilhouetteMode",S).SetValue(null,mode);
            MethodInfo report=worker.GetType().GetMethod("Report");
            for(int i=0;i<100;i++)report.Invoke(worker,new object[]{"transition-"+(i%2),1,2});
            int first=(int)worker.GetType().GetField("editorDiagnosticSamples",I).GetValue(worker);
            if(mode==0)Assert.AreEqual(100,first);else Assert.AreEqual(1,first);
            Thread.Sleep(220);report.Invoke(worker,new object[]{"later",1,2});
            Assert.AreEqual(first+1,worker.GetType().GetField("editorDiagnosticSamples",I).GetValue(worker));
            Assert.AreEqual("later",C.GetField("currentStage",I).GetValue(host));
        }
        [TestCase(1,false)][TestCase(2,false)][TestCase(1,true)][TestCase(2,true)]
        public void CachedMasksPreserveReferenceQualityAndRefusal(int mode,bool invalid)
        {
            object source=Data(),candidate=Data(invalid);
            object[] expected={source,candidate,0.0,null,null};bool reference=(bool)C.GetMethod("TryCompareOrthographicSilhouettesData",S).Invoke(null,expected);
            var cache=(IDisposable)Activator.CreateInstance(C.GetNestedType("FarSourceSilhouettes",BindingFlags.NonPublic),I,null,new[]{source,worker,(object)mode,"cube"},null);
            try
            {
                for(int repeat=0;repeat<3;repeat++)
                {
                    object[] actual={candidate,0.0,null,null};
                    Assert.AreEqual(reference,cache.GetType().GetMethod("Compare").Invoke(cache,actual));
                    Assert.AreEqual(expected[2],actual[1]);Assert.AreEqual(expected[3],actual[2]);
                }
                if(!invalid)Assert.AreEqual(3,cache.GetType().GetField("sourceRasterizations",I).GetValue(cache));
            }
            finally{cache.Dispose();}
        }
        [TestCase(false,2)][TestCase(true,2)][TestCase(false,3)][TestCase(true,3)][TestCase(false,5)][TestCase(true,5)]
        public void PauseAcknowledgesBothLanesAndCancelJoinsChild(bool cancel,int mode)
        {
            object data=Data();C.GetField("editorFarSilhouetteMode",S).SetValue(null,mode);
            C.GetField("pauseRequested",I).SetValue(host,true);worker.GetType().GetMethod("RequestPause").Invoke(worker,null);
            Task<object> task=Task.Factory.StartNew(()=>C.GetMethod("RunFarCpuSearch",S).Invoke(null,new[]{data,(object)new Bounds(Vector3.zero,Vector3.one*2),12,new float[]{0.9f},"paused-cube",worker}),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            try
            {
                Assert.IsTrue(SpinWait.SpinUntil(()=>(bool)C.GetField("paused",I).GetValue(host),5000),"Both workers failed to acknowledge Pause");
                Assert.IsFalse(task.IsCompleted);
                Assert.AreEqual(1,C.GetField("editorFarSourceChildren",S).GetValue(null));
                C.GetField("pauseRequested",I).SetValue(host,false);
                if(cancel){C.GetField("cancelRequested",I).SetValue(host,true);worker.GetType().GetMethod("Cancel").Invoke(worker,null);}
                else worker.GetType().GetMethod("Resume").Invoke(worker,null);
                Assert.IsTrue(SpinWait.SpinUntil(()=>task.IsCompleted,10000),"Worker failed to drain");
                object result=task.GetAwaiter().GetResult();Assert.AreEqual(cancel,result.GetType().GetField("Cancelled").GetValue(result));
                Assert.AreEqual(0,C.GetField("editorFarSourceChildren",S).GetValue(null));
            }
            finally{C.GetField("pauseRequested",I).SetValue(host,false);worker.GetType().GetMethod("Cancel").Invoke(worker,null);SpinWait.SpinUntil(()=>task.IsCompleted,10000);}
        }
    }
}
#endif
