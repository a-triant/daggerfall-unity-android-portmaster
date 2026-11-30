#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase136ArrayTests
    {
        const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
        string root,previous;
        [SetUp]public void Setup(){root=Path.Combine(Path.GetTempPath(),"dfu-phase136-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);previous=(string)Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{root});PortableRuntimeV2ArrayPackStore.InvalidateReadCache();}
        [TearDown]public void End(){PortableRuntimeV2ArrayPackStore.TestBoundary=null;Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{previous});PortableRuntimeV2ArrayPackStore.InvalidateReadCache();if(Directory.Exists(root))Directory.Delete(root,true);}
        static bool Accept(string j,string k,ulong h,byte[] b,out string e){e=null;return b.Length>0;}
        static byte[] Bytes(int n)=>Encoding.ASCII.GetBytes("opaque-Array-envelope-"+n);
        static object Invoke(Type t,string n,params object[] a)=>t.GetMethod(n,S).Invoke(null,a);
        void Commit(int value,string key="key") {using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,false,false)){b.Append("array",key,1,Bytes(value));b.Commit(1,Accept,1);}}
        byte[] Read(string job="array",string key="key",ulong input=1){byte[] bytes;string error;Assert.IsTrue(PortableRuntimeV2ArrayPackStore.TryRead(root,job,key,input,out bytes,out error),error);return bytes;}
        string Pair(string name){var stats=PortableRuntimeV2ArrayPackStore.GetStatistics(root);return Path.Combine(root,"array-v2","g_"+stats.Generation,name);}
        [Test]public void ThreeCategoriesHaveTwoCanonicalFilesAndDeterministicEncoding()
        {
            string other=Path.Combine(root,"other");
            for(int pass=0;pass<2;pass++)using(var b=new PortableRuntimeV2ArrayPackStore.Builder(pass==0?root:other,false,false)){
                string[] jobs=pass==0?new[]{"array","rdbarray","actionarray"}:new[]{"actionarray","rdbarray","array"};
                foreach(string j in jobs)b.Append(j,"same_key",42,Encoding.UTF8.GetBytes(j));var s=b.Commit(3,Accept,2);Assert.AreEqual(3,s.LogicalRecords);Assert.AreEqual(2,s.CanonicalDataFiles);
            }
            foreach(string j in new[]{"array","rdbarray","actionarray"})CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(j),Read(j,"same_key",42));
            string id=PortableRuntimeV2ArrayPackStore.GetStatistics(other).Generation;
            foreach(string n in new[]{PortableRuntimeV2ArrayPackStore.PackName,PortableRuntimeV2ArrayPackStore.IndexName})CollectionAssert.AreEqual(File.ReadAllBytes(Pair(n)),File.ReadAllBytes(Path.Combine(other,"array-v2","g_"+id,n)));
        }
        [TestCase("pack-corrupt")][TestCase("index-corrupt")][TestCase("pack-truncated")][TestCase("index-truncated")][TestCase("missing-pack")][TestCase("generation-mismatch")]
        public void CorruptOrPartialCommittedPairsAreRefused(string mode)
        {
            Commit(1);string file=Pair(mode.StartsWith("index")?PortableRuntimeV2ArrayPackStore.IndexName:PortableRuntimeV2ArrayPackStore.PackName);byte[] bytes=File.ReadAllBytes(file);
            if(mode=="missing-pack")File.Delete(file);
            else if(mode.EndsWith("truncated")){using(var f=File.OpenWrite(file))f.SetLength(bytes.Length-1);}
            else {bytes[mode=="generation-mismatch"?12:bytes.Length-1]^=1;File.WriteAllBytes(file,bytes);}
            PortableRuntimeV2ArrayPackStore.InvalidateReadCache();byte[] data;string error;Assert.IsFalse(PortableRuntimeV2ArrayPackStore.TryRead(root,"array","key",1,out data,out error));Assert.IsNull(data);
        }
        [Test]public void InvalidCurrentGenerationFallsBackToCompletePreviousPair()
        {Commit(1);Commit(2);File.Delete(Pair(PortableRuntimeV2ArrayPackStore.PackName));PortableRuntimeV2ArrayPackStore.InvalidateReadCache();CollectionAssert.AreEqual(Bytes(1),Read());}
        [TestCase("pack-record-durable")][TestCase("index-record-durable")]
        public void InterruptedAppendKeepsOldGenerationAndRecoversDurablePrefix(string point)
        {
            Commit(0);using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,false)){
                b.Append("array","first",1,Bytes(1));b.SaveState("paused",3.5);PortableRuntimeV2ArrayPackStore.TestBoundary=n=>{if(n==point)throw new IOException("injected append interruption");};Assert.Throws<IOException>(()=>b.Append("array","second",1,Bytes(2)));}
            PortableRuntimeV2ArrayPackStore.TestBoundary=null;CollectionAssert.AreEqual(Bytes(0),Read());
            using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,true)){Assert.AreEqual(3.5,b.PriorActiveSeconds);byte[] data;Assert.IsTrue(b.TryRead("array","first",1,out data));b.Append("array","first",1,Bytes(1));b.Append("array","second",1,Bytes(2));b.Commit(2,Accept,4);}
            CollectionAssert.AreEqual(Bytes(2),Read("array","second",1));
        }
        [TestCase("sealed-pack-durable")][TestCase("sealed-index-durable")][TestCase("before-promotion")]
        public void InterruptedPromotionNeverSelectsPartialPair(string point)
        {
            Commit(1);using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,false)){b.Append("array","key",1,Bytes(2));PortableRuntimeV2ArrayPackStore.TestBoundary=n=>{if(n==point)throw new IOException("injected promotion interruption");};Assert.Throws<IOException>(()=>b.Commit(1,Accept,2));}
            PortableRuntimeV2ArrayPackStore.TestBoundary=null;PortableRuntimeV2ArrayPackStore.InvalidateReadCache();CollectionAssert.AreEqual(Bytes(1),Read());
        }
        [Test]public void PostCommitMetadataFailureRetainsCanonicalAcknowledgement()
        {
            Commit(1);using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,false)){b.Append("array","key",1,Bytes(2));PortableRuntimeV2ArrayPackStore.TestBoundary=n=>{if(n=="after-promotion")throw new IOException("postcommit metadata");};var stats=b.Commit(1,Accept,2);Assert.AreEqual(1,stats.LogicalRecords);StringAssert.Contains("Committed",stats.Error);}
            PortableRuntimeV2ArrayPackStore.TestBoundary=null;CollectionAssert.AreEqual(Bytes(2),Read());
        }
        [Test]public void CancellingOrDisposingSealingRetainsOldSelectionAndResumeData()
        {
            Commit(0);using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,false)){
                b.Append("array","one",1,Bytes(1));b.Append("array","two",1,Bytes(2));b.SaveState("cancelled",5);
                using(var steps=b.Seal(2,Accept,6)){Assert.IsTrue(steps.MoveNext());}CollectionAssert.AreEqual(Bytes(0),Read());
                Assert.Throws<OperationCanceledException>(()=>b.Commit(2,Accept,6,()=>true));}
            using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,true)){byte[] bytes;Assert.IsTrue(b.TryRead("array","one",1,out bytes));Assert.IsTrue(b.TryRead("array","two",1,out bytes));}
        }
        [Test]public void IncompleteAndUnsafeIdentitiesCannotCommit()
        {
            using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,true,false)){Assert.Throws<System.IO.InvalidDataException>(()=>b.Append("far","key",1,Bytes(1)));Assert.Throws<System.IO.InvalidDataException>(()=>b.Append("array","../bad",1,Bytes(1)));b.Append("array","key",1,Bytes(1));Assert.Throws<System.IO.InvalidDataException>(()=>b.Commit(2,Accept,1));}Assert.AreEqual(0,PortableRuntimeV2ArrayPackStore.GetStatistics(root).LogicalRecords);
        }
        [Test]public void LookupLoadsOneIndexAndNeverScansPackForEveryRecord()
        {
            using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,false,false)){for(int i=0;i<100;i++)b.Append("array","k"+i,1,Bytes(i));b.Commit(100,Accept,1);}
            PortableRuntimeV2ArrayPackStore.InvalidateReadCache();long before=PortableRuntimeV2ArrayPackStore.IndexLoads;
            for(int i=0;i<100;i++)Read("array","k"+i,1);Assert.AreEqual(before+1,PortableRuntimeV2ArrayPackStore.IndexLoads);
        }
        [Test]public void PromotionInvalidatesCachedSelectorEvenAtSameFilesystemTimestamp()
        {
            Commit(1);CollectionAssert.AreEqual(Bytes(1),Read());string pointer=Path.Combine(root,"array-v2/current.txt");var timestamp=File.GetLastWriteTimeUtc(pointer);Commit(2);File.SetLastWriteTimeUtc(pointer,timestamp);CollectionAssert.AreEqual(Bytes(2),Read());
        }
        [Test]public void PhysicalCountIncludesRetainedMalformedLegacyAndRootMetadata()
        {
            File.WriteAllText(Path.Combine(root,"array_v2_broken_0000000000000001.bin"),"isolated invalid legacy");
            File.WriteAllText(Path.Combine(root,"array-resume-state.txt"),"state");File.WriteAllText(Path.Combine(root,"latest-array-summary.txt"),"summary");
            StringAssert.Contains("total physical Array files=3",(string)Invoke(Cache,"ArrayPhysicalDetails"));
        }
        [Test]public void MalformedEnvelopeStringLengthIsBoundedBeforeAllocation()
        {
            byte[] envelope;using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write(Encoding.ASCII.GetBytes("PRV2RCP"));w.Write(2);w.Write(new byte[]{255,255,255,255,7});w.Flush();envelope=m.ToArray();}
            object[] args={envelope,"array","key",1UL,null,null};Assert.IsFalse((bool)Invoke(Cache,"TryDecodeArrayEnvelope",args));StringAssert.Contains("bound",((string)args[5]).ToLowerInvariant());
        }
        [TestCase("array","TryReadDeviceArraySlice")][TestCase("rdbarray","TryReadDeviceRdbArraySlice")][TestCase("actionarray","TryReadDeviceActionArraySlice")]
        public void ActualConsumerReadsCompactAndLegacyWithExactMipsAndMaterial(string kind,string readerName)
        {
            var mips=new[]{new[]{new Color32(10,20,30,255),new Color32(20,30,40,255),new Color32(30,40,50,255),new Color32(40,50,60,255)},new[]{new Color32(25,35,45,255)}};
            var record=Activator.CreateInstance(C.GetNestedType("SliceRecord",BindingFlags.NonPublic),true);foreach(var v in new Dictionary<string,object>{{"Width",2},{"Height",2},{"SourceMipHash",42UL},{"PaddedMipHash",PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(2,2,mips)},{"Mips",mips}})record.GetType().GetField(v.Key,I).SetValue(record,v.Value);
            byte[] payload=(byte[])Invoke(C,"SerializeSlice",record);byte[] envelope=(byte[])Invoke(Cache,"EncodeArrayEnvelope",kind,"consumer",123UL,payload);
            using(var b=new PortableRuntimeV2ArrayPackStore.Builder(root,false,false)){b.Append(kind,"consumer",123,envelope);b.Commit(1,(string j,string k,ulong h,byte[] bytes,out string error)=>{object[] a={j,k,h,bytes,null};bool ok=(bool)Invoke(Cache,"ValidateArrayEnvelope",a);error=(string)a[4];return ok;},1);}
            var page=new PortableRuntimeV2CombinedModelsAtlasCatalog.Page{ArrayWidth=2,ArrayHeight=2,SliceCount=1,MipCount=2,IsSrgb=true,RuntimeArrayFormat=TextureFormat.RGBA32,RuntimeArrayShader=Shader.Find(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName),AnisoLevel=1};
            object[] args={"consumer",123UL,page,42UL,null,false,null,false};Assert.IsTrue((bool)Invoke(C,readerName,args),(string)args[6]);object decoded=args[4];CollectionAssert.AreEqual(mips[0],((Color32[][])decoded.GetType().GetField("Mips",I).GetValue(decoded))[0]);
            var list=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(record.GetType()));list.Add(decoded);object[] build={page,list,null,null,null};Assert.IsTrue((bool)Invoke(C,"TryBuildArrayCandidate",build),(string)build[4]);var texture=(Texture2DArray)build[2];var material=(Material)build[3];
            try{Assert.AreEqual(2,texture.mipmapCount);Assert.IsTrue(texture.isDataSRGB);CollectionAssert.AreEqual(mips[0],texture.GetPixels32(0,0));CollectionAssert.AreEqual(mips[1],texture.GetPixels32(0,1));Assert.AreSame(texture,material.GetTexture("_AtlasArray"));}finally{Object.DestroyImmediate(material);Object.DestroyImmediate(texture);}
            // A broken preferred pack must still admit the same legacy record.
            string legacy=Path.Combine(root,kind+"_v2_consumer_000000000000007B.bin");File.WriteAllBytes(legacy,envelope);File.Delete(Pair(PortableRuntimeV2ArrayPackStore.PackName));PortableRuntimeV2ArrayPackStore.InvalidateReadCache();args=new object[]{"consumer",123UL,page,42UL,null,false,null,false};Assert.IsTrue((bool)Invoke(C,readerName,args),(string)args[6]);Assert.IsTrue(File.Exists(legacy));
            args=new object[]{"consumer",123UL,page,43UL,null,false,null,true};Assert.IsFalse((bool)Invoke(C,readerName,args));Assert.IsTrue(File.Exists(legacy),"Malformed/source-mismatched legacy is retained for rollback");
        }
    }
}
#endif
