#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using System.Security.Cryptography;
using NUnit.Framework;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
 public sealed class PortableRuntimeV2Phase124EpochTests
 {
  static MethodInfo Compute=typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod("ComputeFarSourceEpoch",BindingFlags.NonPublic|BindingFlags.Static);
  [TestCase(0)][TestCase(1)][TestCase(65535)][TestCase(65536)][TestCase(65537)][TestCase(200000)]
  public void WorkerEpochPreservesExactOptionsPathLengthAndAllBytes(int length)
  {
   string root=Path.Combine(Path.GetTempPath(),"prv2-p124-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
   try
   {
    string[] files={Path.Combine(root,"A.bin"),Path.Combine(root,"Z.bin")};var bytes=new byte[length];for(int i=0;i<length;i++)bytes[i]=(byte)(i*31);File.WriteAllBytes(files[0],bytes);File.WriteAllBytes(files[1],new byte[]{0,255,1});byte[] options=Encoding.UTF8.GetBytes("PRV2.RmbPreparation.SourceEpoch.v1|guid|True|False|True|Linear");string expected;
    using(var memory=new MemoryStream()){memory.Write(options,0,options.Length);foreach(string file in files){var data=File.ReadAllBytes(file);var id=Encoding.UTF8.GetBytes(file+"|"+data.Length+"|");memory.Write(id,0,id.Length);memory.Write(data,0,data.Length);}using(var hash=SHA256.Create())expected=BitConverter.ToString(hash.ComputeHash(memory.ToArray())).Replace("-","");}
    int checkpoints=0;var actual=(string)Compute.Invoke(null,new object[]{files,options,new Action<int>(i=>checkpoints++)});Assert.AreEqual(expected,actual);Assert.GreaterOrEqual(checkpoints,5);
    File.Delete(files[1]);Assert.IsInstanceOf<FileNotFoundException>(Assert.Throws<TargetInvocationException>(()=>Compute.Invoke(null,new object[]{files,options,null})).InnerException);
   }finally{Directory.Delete(root,true);}
  }
  [TestCase(false)][TestCase(true)]public void SourceByteWorkerAcknowledgesPauseAndDrainsOnResumeOrCancel(bool cancel)
  {
   var c=typeof(PortableRuntimeV2RuntimeCookerPoc);const BindingFlags i=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
   var go=new GameObject("Phase124 source lifecycle");go.SetActive(false);var host=go.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();var worker=Activator.CreateInstance(c.GetNestedType("FarWorkerControl",BindingFlags.NonPublic),i,null,new object[]{host},null);
   string file=Path.GetTempFileName();File.WriteAllBytes(file,new byte[131073]);Task<object> task=null;
   try
   {
    c.GetField("pauseRequested",i).SetValue(host,true);worker.GetType().GetMethod("RequestPause").Invoke(worker,null);
    task=Task.Factory.StartNew(()=>Compute.Invoke(null,new object[]{new[]{file},new byte[]{1,2},new Action<int>(index=>worker.GetType().GetMethod("Report").Invoke(worker,new object[]{"checking resume source bytes",index,1}))}),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    Assert.IsTrue(SpinWait.SpinUntil(()=>(bool)c.GetField("paused",i).GetValue(host),5000));Assert.IsFalse(task.IsCompleted);
    c.GetField("pauseRequested",i).SetValue(host,false);
    if(cancel){c.GetField("cancelRequested",i).SetValue(host,true);worker.GetType().GetMethod("Cancel").Invoke(worker,null);}else worker.GetType().GetMethod("Resume").Invoke(worker,null);
    Assert.IsTrue(SpinWait.SpinUntil(()=>task.IsCompleted,5000));if(cancel){Exception error=task.Exception;while(error.InnerException!=null)error=error.InnerException;Assert.IsInstanceOf<OperationCanceledException>(error);}else Assert.IsNotNull(task.GetAwaiter().GetResult());
   }
   finally{worker.GetType().GetMethod("Cancel").Invoke(worker,null);if(task!=null)Assert.IsTrue(SpinWait.SpinUntil(()=>task.IsCompleted,5000));((IDisposable)worker).Dispose();UnityEngine.Object.DestroyImmediate(go);File.Delete(file);}
  }
  [Test]public void CancellationStopsBeforeOpeningMissingFileAndPublishesNoEpoch()
  {
   var error=Assert.Throws<TargetInvocationException>(()=>Compute.Invoke(null,new object[]{new[]{"missing-do-not-open"},new byte[]{1},new Action<int>(i=>{throw new OperationCanceledException();})}));Assert.IsInstanceOf<OperationCanceledException>(error.InnerException);
  }
 }
}
#endif
