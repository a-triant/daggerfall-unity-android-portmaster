#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
 public sealed class PortableRuntimeV2Phase128ArchitectureTests
 {
  const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,I=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc);
  static object New(string n){return Activator.CreateInstance(C.GetNestedType(n,BindingFlags.NonPublic),true);}
  static void Set(object o,string n,object v){o.GetType().GetField(n,I).SetValue(o,v);}
  static object Get(object o,string n){return o.GetType().GetField(n,I).GetValue(o);}
  static PortableRuntimeV2FarSharedGeometryPayload Geometry(){return(PortableRuntimeV2FarSharedGeometryPayload)typeof(Tests.PortableRuntimeV2FarSharedResourceContractTests).GetMethod("MakeGeometry",S).Invoke(null,null);}
  static object Input(PortableRuntimeV2FarSharedGeometryPayload g,int[][] slots,int ordinal,Color32 color)
  {
   var c=New("FarSharedContext");Set(c,"GeometryIdentity",g.GeometryIdentity);Set(c,"SourceFingerprint",g.GeometrySourceFingerprint);Set(c,"PolicyFingerprint",g.PolicyFingerprint);
   Set(c,"Climate",ordinal/15);Set(c,"Season",ordinal/5%3);Set(c,"WindowStyle",ordinal%5);
   var s=New("ConditionSnapshot");Set(s,"Block","fixture");Set(s,"Context",c);Set(s,"Geometry",g);Set(s,"Vertices",g.Vertices);Set(s,"Normals",g.Normals);Set(s,"Indices",g.Indices);Set(s,"Slots",slots);Set(s,"MaterialColors",new[]{color});return s;
  }
  static object Run(object input,object memo=null,Action checkpoint=null)
  {
   var r=New("ConditionResult");Set(r,"Input",input);checkpoint=checkpoint??(()=>{});
   if(memo==null)C.GetMethod("ComputeCondition",S).Invoke(null,new object[]{r,checkpoint});
   else C.GetMethod("ComputeConditionWithReuse",S).Invoke(null,new object[]{r,checkpoint,memo});return r;
  }
  static void Equal(object expected,object actual)
  {
   foreach(string name in new[]{"CandidateHash","ColorFingerprint"})Assert.AreEqual(Get(expected,name),Get(actual,name),name);
   CollectionAssert.AreEqual((byte[])Get(expected,"ColorBytes"),(byte[])Get(actual,"ColorBytes"));
   var a=Get(Get(expected,"Input"),"Context");var b=Get(Get(actual,"Input"),"Context");
   foreach(string name in new[]{"InputMeshHash","InputColorFingerprint","MappingId"})Assert.AreEqual(Get(a,name),Get(b,name),name);
  }
  [SetUp] public void Reset(){foreach(string n in new[]{"editorPhase128MemoHits","editorPhase128MemoMisses","editorPhase128MemoBytes"})C.GetField(n,S).SetValue(null,0L);}
  [Test] public void AllSixtyExactConditionsMatchUncachedComputation()
  {
   var g=Geometry();var slots=new[]{new[]{0,1,2}};var memo=New("ConditionMemoStore");
   for(int i=0;i<60;i++){var color=new Color32((byte)(40+i%7),80,120,255);Equal(Run(Input(g,slots,i,color)),Run(Input(g,slots,i,color),memo));}
   Assert.AreEqual(53L,C.GetField("editorPhase128MemoHits",S).GetValue(null));Assert.AreEqual(7L,C.GetField("editorPhase128MemoMisses",S).GetValue(null));
  }
  [Test] public void ExactMaterialChangeGeometryAndSlotOwnershipInvalidateReuse()
  {
   var g=Geometry();var slots=new[]{new[]{0,1,2}};var memo=New("ConditionMemoStore");var color=new Color32(40,80,120,255);
   Run(Input(g,slots,0,color),memo);Run(Input(g,slots,1,new Color32(41,80,120,255)),memo);Run(Input(Geometry(),slots,2,color),memo);Run(Input(g,new[]{new[]{0,1,2}},3,color),memo);
   Assert.AreEqual(0L,C.GetField("editorPhase128MemoHits",S).GetValue(null));Assert.AreEqual(4L,C.GetField("editorPhase128MemoMisses",S).GetValue(null));
  }
  [Test] public void ReuseCannotSuppressCancellationCheckpoint()
  {
   var g=Geometry();var slots=new[]{new[]{0,1,2}};var memo=New("ConditionMemoStore");var color=new Color32(40,80,120,255);Run(Input(g,slots,0,color),memo);
   var ex=Assert.Throws<TargetInvocationException>(()=>Run(Input(g,slots,1,color),memo,()=>{throw new OperationCanceledException();}));Assert.IsInstanceOf<OperationCanceledException>(ex.InnerException);
  }
  [Test] public void InvalidGeometryIsNeverInserted()
  {
   var g=Geometry();g.ColorSourceIndices[0]=int.MaxValue;var memo=New("ConditionMemoStore");Assert.Throws<TargetInvocationException>(()=>Run(Input(g,new[]{new[]{0,1,2}},0,new Color32(40,80,120,255)),memo));
   Assert.AreEqual(0,((System.Collections.IList)Get(memo,"entries")).Count);
  }
  [Test] public void CacheHasAtMostEightEntriesAndHalfMiBSerializedData()
  {
   var g=Geometry();var slots=new[]{new[]{0,1,2}};var memo=New("ConditionMemoStore");for(int i=0;i<30;i++)Run(Input(g,slots,i%60,new Color32((byte)i,80,120,255)),memo);
   Assert.AreEqual(8,((System.Collections.IList)Get(memo,"entries")).Count);Assert.LessOrEqual((long)Get(memo,"bytes"),512*1024);
  }
  [Test] public void MemoBudgetIncludesRetainedGeometryArrays()
  {
   var g=Geometry();g.Vertices=new Vector3[50000];var memo=New("ConditionMemoStore");var result=New("ConditionResult");Set(result,"Input",Input(g,new[]{new[]{0,1,2}},0,new Color32(40,80,120,255)));Set(result,"ColorBytes",new byte[4]);
   memo.GetType().GetMethod("Add",I).Invoke(memo,new[]{result});Assert.AreEqual(0,((System.Collections.IList)Get(memo,"entries")).Count);Assert.AreEqual(0L,Get(memo,"bytes"));
  }
  [Test] public void ThreeConcurrentLanesRemainExactWithoutSharingMutableResults()
  {
   var g=Geometry();var slots=new[]{new[]{0,1,2}};var memo=New("ConditionMemoStore");var tasks=new Task[3];
   for(int lane=0;lane<3;lane++)tasks[lane]=Task.Run(()=>{for(int i=0;i<60;i++){var color=new Color32((byte)(40+i%7),80,120,255);Equal(Run(Input(g,slots,i,color)),Run(Input(g,slots,i,color),memo));}});
   Assert.IsTrue(Task.WaitAll(tasks,5000));
  }
  static void Remember(object preparation,PortableRuntimeV2FarSharedGeometryPayload data,string id)
  {Set(preparation,"Geometry",data);Set(preparation,"ValidatedIdentity",data.GeometryIdentity);Set(preparation,"GeometryPayloadId",id);preparation.GetType().GetMethod("RememberPhase128Geometry",I).Invoke(preparation,null);}
  [Test] public void ReturningPolicyUsesOnlyItsOwnValidatedImmutableGeometry()
  {
   var p=New("FarPreparationContext");var a=Geometry();var b=Geometry();b.GeometryIdentity=new string('B',64);
   Remember(p,a,new string('1',64));Remember(p,b,new string('2',64));
   object[] args={a.GeometryIdentity,null,null};Assert.IsTrue((bool)p.GetType().GetMethod("TryGetPhase128Geometry",I).Invoke(p,args));Assert.AreSame(a,args[1]);Assert.AreEqual(new string('1',64),args[2]);
   args=new object[]{new string('C',64),null,null};Assert.IsFalse((bool)p.GetType().GetMethod("TryGetPhase128Geometry",I).Invoke(p,args));
  }
  [Test] public void VariantRetentionRequiresValidationMarkerAndIsBounded()
  {
   var p=New("FarPreparationContext");var a=Geometry();Set(p,"Geometry",a);Set(p,"GeometryPayloadId",new string('1',64));p.GetType().GetMethod("RememberPhase128Geometry",I).Invoke(p,null);Assert.IsNull(Get(p,"phase128Geometries"));
   for(int i=0;i<3;i++){var g=Geometry();g.GeometryIdentity=new string((char)('A'+i),64);Remember(p,g,new string((char)('1'+i),64));}
   Assert.AreEqual(2,((System.Collections.IList)Get(p,"phase128Geometries")).Count);Assert.LessOrEqual((long)Get(p,"phase128GeometryBytes"),512*1024);
  }
  [Test] public void ReplacingProxyOrDisposingOwnerReleasesAllVariantReferences()
  {
   var p=New("FarPreparationContext");var a=Geometry();Remember(p,a,new string('1',64));
   var mesh=new Mesh{vertices=a.Vertices,normals=a.Normals,colors32=new[]{new Color32(1,2,3,255),new Color32(1,2,3,255),new Color32(1,2,3,255)},triangles=a.Indices};
   try{p.GetType().GetMethod("KeepProxy",I).Invoke(p,new object[]{mesh,mesh});Assert.IsNull(Get(p,"phase128Geometries"));Remember(p,a,new string('1',64));((IDisposable)p).Dispose();Assert.IsNull(Get(p,"phase128Geometries"));}
   finally{if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);}
  }
  [Test] public void GroupedFileIdentityRechecksAtEndAndDoesNotCrossConditions()
  {
   string root=System.IO.Path.GetFullPath("reports/Phase128/unit-identity-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(root);string path=System.IO.Path.Combine(root,"texture");System.IO.File.WriteAllText(path,"first");var cache=New("FarTextureAverageCache");var t=cache.GetType();
   t.GetMethod("BeginConditionIdentity",I).Invoke(cache,null);var a=t.GetMethod("IdentifyForCondition",I).Invoke(cache,new object[]{path});var b=t.GetMethod("IdentifyForCondition",I).Invoke(cache,new object[]{path});Assert.AreEqual(a,b);object[] end={null};Assert.IsTrue((bool)t.GetMethod("EndConditionIdentity",I).Invoke(cache,end));
   System.IO.File.AppendAllText(path," changed");t.GetMethod("BeginConditionIdentity",I).Invoke(cache,null);var c=t.GetMethod("IdentifyForCondition",I).Invoke(cache,new object[]{path});Assert.AreNotEqual(a,c);end=new object[]{null};Assert.IsTrue((bool)t.GetMethod("EndConditionIdentity",I).Invoke(cache,end));
  }
  [Test] public void MidExtractionFileChangeRefusesAndReleasesIdentityScope()
  {
   string root=System.IO.Path.GetFullPath("reports/Phase128/unit-identity-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(root);string path=System.IO.Path.Combine(root,"palette");System.IO.File.WriteAllText(path,"first");var cache=New("FarTextureAverageCache");var t=cache.GetType();
   t.GetMethod("BeginConditionIdentity",I).Invoke(cache,null);t.GetMethod("IdentifyForCondition",I).Invoke(cache,new object[]{path});System.IO.File.AppendAllText(path," changed");object[] end={null};Assert.IsFalse((bool)t.GetMethod("EndConditionIdentity",I).Invoke(cache,end));StringAssert.Contains("changed",(string)end[0]);Assert.IsNull(Get(cache,"conditionIdentities"));
   Assert.DoesNotThrow(()=>t.GetMethod("BeginConditionIdentity",I).Invoke(cache,null));t.GetMethod("AbandonConditionIdentity",I).Invoke(cache,null);Assert.IsNull(Get(cache,"conditionIdentities"));
  }
  static readonly Type Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
  static string PublicationRoot(){string root=System.IO.Path.GetFullPath("reports/Phase126/Phase128/unit-publication-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(root);return root;}
  static object Cursor(int completed)
  {
   var c=New("FarPrepareAllCheckpointState");foreach(var pair in new[]{new[]{"SourceEpoch",new string('A',64)},new[]{"PlanHash","0123456789ABCDEF"},new[]{"InventoryHash","FEDCBA9876543210"},new[]{"State","running"}})Set(c,pair[0],pair[1]);
   Set(c,"Schema",2);Set(c,"InventoryCount",876);Set(c,"BatchSize",1);Set(c,"ConditionIndex",completed);Set(c,"Completed",completed);Set(c,"Succeeded",completed);return c;
  }
  static bool WriteCursor(string root,int completed)
  {object[] a={Cursor(completed),root,null};return(bool)Cache.GetMethod("TryWriteFarPrepareAllCheckpointAtRoot",S).Invoke(null,a);}
  static int ReadCursor(string root)
  {
   var exchange=Cache.GetMethod("ExchangeEditorRootForContractTesting",S);var previous=exchange.Invoke(null,new object[]{root});
   try{object[] args={null,null,false,null};Assert.IsTrue((bool)Cache.GetMethod("TryReadFarPrepareAllCheckpointScoped",S).Invoke(null,args),(string)args[3]);Assert.IsTrue((bool)args[2]);return(int)Get(args[1],"Completed");}
   finally{exchange.Invoke(null,new[]{previous});}
  }
  [TearDown] public void ResetPublication(){C.GetField("editorPhase128CanonicalStep",S).SetValue(null,null);C.GetField("editorPhase128BackupPublication",S).SetValue(null,false);C.GetField("editorPhase128BackupStep",S).SetValue(null,null);}
  [Test] public void ExistingBackupReplacementKeepsExactSchemaAndAcknowledgedCursor()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));Assert.IsTrue(WriteCursor(root,2));Assert.AreEqual(2,ReadCursor(root));
   string path=System.IO.Path.Combine(root,"far-prepare-all-state.txt");StringAssert.StartsWith("schema=2\ntraversal=rmb-major\n",System.IO.File.ReadAllText(path));Assert.IsFalse(System.IO.File.Exists(path+".bak"));Assert.IsFalse(System.IO.File.Exists(path+".tmp"));
  }
  [Test] public void FailedInstallRestoresTheLastAcknowledgedCursor()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));string path=System.IO.Path.Combine(root,"far-prepare-all-state.txt");byte[] before=System.IO.File.ReadAllBytes(path);
   C.GetField("editorPhase128BackupStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage=="backed-up")throw new System.IO.IOException("isolated before-install fault");}));
   Assert.IsFalse(WriteCursor(root,2));CollectionAssert.AreEqual(before,System.IO.File.ReadAllBytes(path));Assert.AreEqual(1,ReadCursor(root));
  }
  [Test] public void ReaderRecoversBackupWithPartialTemporaryAndPrefersValidNewCanonical()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));string path=System.IO.Path.Combine(root,"far-prepare-all-state.txt");byte[] first=System.IO.File.ReadAllBytes(path);Assert.IsTrue(WriteCursor(root,2));byte[] second=System.IO.File.ReadAllBytes(path);
   System.IO.File.WriteAllBytes(path+".bak",first);System.IO.File.Delete(path);System.IO.File.WriteAllText(path+".tmp","schema=2\npartial");Assert.AreEqual(1,ReadCursor(root));
   System.IO.File.WriteAllBytes(path,second);Assert.AreEqual(2,ReadCursor(root));CollectionAssert.AreEqual(first,System.IO.File.ReadAllBytes(path+".bak"));
  }
  [Test] public void PostInstallFailureLeavesARecoverableAdvancedDurablePrefix()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));
   C.GetField("editorPhase128BackupStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage=="installed")throw new System.IO.IOException("isolated after-install fault");}));Assert.IsFalse(WriteCursor(root,2));Assert.AreEqual(2,ReadCursor(root));
  }
  [Test] public void CanonicalCommitIsReportedDespitePostInstallFailure()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));
   C.GetField("editorPhase128BackupStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage=="installed")throw new System.IO.IOException("after commit");}));
   object[] a={Cursor(2),root,false,null};Assert.IsFalse((bool)Cache.GetMethod("TryPublishFarPrepareAllCheckpointAtRoot",S).Invoke(null,a));Assert.IsTrue((bool)a[2]);Assert.AreEqual(2,ReadCursor(root));
  }
  [Test] public void ReaderCannotObserveTheBackupRenameGap()
  {
   C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);string root=PublicationRoot();Assert.IsTrue(WriteCursor(root,1));
   using(var entered=new System.Threading.ManualResetEventSlim())using(var release=new System.Threading.ManualResetEventSlim())
   {
    C.GetField("editorPhase128BackupStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage=="backed-up"){entered.Set();if(!release.Wait(5000))throw new TimeoutException();}}));
    var writer=Task.Run(()=>WriteCursor(root,2));Task<int> reader=null;
    try{Assert.IsTrue(entered.Wait(5000));reader=Task.Run(()=>ReadCursor(root));Assert.IsFalse(reader.Wait(50));}
    finally{release.Set();Assert.IsTrue(writer.Wait(5000));}
    Assert.IsTrue(writer.Result);Assert.IsTrue(reader.Wait(5000));Assert.AreEqual(2,reader.Result);
   }
  }
  [TestCase("far-prepare-all-state.txt")][TestCase("resume-state.txt")]
  public void PublicationCleanupFailureAcknowledgesDurableCursorAndStops(string filename)
  {
   var fixtureType=typeof(PortableRuntimeV2Phase126PipelineTests).GetNestedType("Fixture",BindingFlags.NonPublic);
   using(var fixture=(IDisposable)Activator.CreateInstance(fixtureType,true))
   {
    C.GetField("editorPhase128BackupPublication",S).SetValue(null,true);
    C.GetField("editorPhase128BackupStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage=="installed"&&System.IO.Path.GetFileName(p)==filename)throw new System.IO.IOException("isolated post-install failure");}));
    using(var pool=(IDisposable)fixtureType.GetMethod("Pool",I).Invoke(fixture,new object[]{1}))
    {
     var pt=pool.GetType();pt.GetMethod("Enqueue",I).Invoke(pool,new[]{fixtureType.GetMethod("Input",I).Invoke(fixture,new object[]{0})});
     Assert.IsTrue(System.Threading.SpinWait.SpinUntil(()=>(int)Get(pool,"writerJobs")==1,5000));pt.GetMethod("DrainAcknowledgements",I).Invoke(pool,null);
     var list=(System.Collections.IList)Get(fixture,"Acknowledged");Assert.AreEqual(1,list.Count);var result=list[0];Assert.IsTrue((bool)Get(result,"DurablePublished"));Assert.IsTrue((bool)Get(result,"StopAfterAcknowledgement"));Assert.IsNull(Get(result,"Error"));Assert.IsNotNull(Get(result,"PublicationWarning"));
    }
   }
   C.GetField("editorPhase126AsyncPublication",S).SetValue(null,false);
  }
  [TestCase("far-prepare-all-state.txt","before-install",false)]
  [TestCase("far-prepare-all-state.txt","installed",true)]
  [TestCase("resume-state.txt","before-install",true)]
  [TestCase("resume-state.txt","installed",true)]
  public void ProductionReplacementFaultPreservesTheDurableAcknowledgementBoundary(string filename,string boundary,bool durable)
  {
   var fixtureType=typeof(PortableRuntimeV2Phase126PipelineTests).GetNestedType("Fixture",BindingFlags.NonPublic);
   using(var fixture=(IDisposable)Activator.CreateInstance(fixtureType,true))
   {
    string root=(string)Get(fixture,"Root");Assert.IsTrue(WriteCursor(root,0));System.IO.File.WriteAllText(System.IO.Path.Combine(root,"resume-state.txt"),"schema=1\ncompleted=0\n");
    C.GetField("editorPhase128BackupPublication",S).SetValue(null,false);
    C.GetField("editorPhase128CanonicalStep",S).SetValue(null,new Action<string,string>((p,stage)=>{if(stage==boundary&&System.IO.Path.GetFileName(p)==filename)throw new System.IO.IOException("isolated actual canonical publication fault");}));
    using(var pool=(IDisposable)fixtureType.GetMethod("Pool",I).Invoke(fixture,new object[]{1}))
    {
     var pt=pool.GetType();pt.GetMethod("Enqueue",I).Invoke(pool,new[]{fixtureType.GetMethod("Input",I).Invoke(fixture,new object[]{0})});Assert.IsTrue(System.Threading.SpinWait.SpinUntil(()=>(int)Get(pool,"writerJobs")==1,5000));pt.GetMethod("DrainAcknowledgements",I).Invoke(pool,null);
     var list=(System.Collections.IList)Get(fixture,"Acknowledged");Assert.AreEqual(1,list.Count);var result=list[0];Assert.AreEqual(durable,(bool)Get(result,"DurablePublished"));
     if(durable){Assert.IsTrue((bool)Get(result,"StopAfterAcknowledgement"));Assert.IsNull(Get(result,"Error"));Assert.IsNotNull(Get(result,"PublicationWarning"));}else Assert.IsNotNull(Get(result,"Error"));
    }
   }
   C.GetField("editorPhase126AsyncPublication",S).SetValue(null,false);
  }
  [Test] public void ExtendedQueueAccountsForEveryOutstandingCondition()
  {
   var f=C.GetMethod("Phase128CapacityFits",S);Func<int,int,bool> fits=(v,q)=>(bool)f.Invoke(null,new object[]{v,q});
   Assert.IsTrue(fits(10922,8));Assert.IsFalse(fits(10923,8));Assert.IsFalse(fits(int.MaxValue,8));Assert.IsFalse(fits(10,9));Assert.IsFalse(fits(0,4));Assert.IsTrue(fits(12288,4));
  }
 }
}
#endif
