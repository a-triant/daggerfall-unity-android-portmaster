#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
 public sealed class PortableRuntimeV2Phase124ScratchTests
 {
  static readonly FieldInfo Mode=typeof(PortableRuntimeV2FarMeshSimplifier).GetField("editorPhase124ReuseScratch",BindingFlags.NonPublic|BindingFlags.Static);
  [TearDown]public void Reset(){Mode.SetValue(null,false);}
  [TestCase(5,0)][TestCase(12,0)][TestCase(12,3)][TestCase(25,17)]
  public void AttemptPrivateScratchPreservesEveryOutputAndCheckpoint(int side,int offset)
  {
   var v=new Vector3[side*side];var n=new Vector3[v.Length];var c=new Color32[v.Length];var ix=new List<int>();
   for(int y=0;y<side;y++)for(int x=0;x<side;x++){int i=y*side+x;v[i]=new Vector3(x,0,y);n[i]=Vector3.up;c[i]=new Color32((byte)i,(byte)(i*31),7,255);if(x+1<side&&y+1<side){ix.AddRange(new[]{i,i+side,i+1,i+1,i+side,i+side+1});}}
   var trace=new List<string>();Action<string,int,int> check=(s,a,b)=>trace.Add(s+"|"+a+"|"+b);
   PortableRuntimeV2FarMeshSimplificationResult a=null,b=null;string errorA=null,errorB=null;Mode.SetValue(null,false);try{a=PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(v,n,c,ix.ToArray(),new Bounds(new Vector3(side/2f,0,side/2f),new Vector3(side,0,side)),0.85f,1f,0,24,check,offset);}catch(InvalidOperationException e){errorA=e.Message;}var expected=trace.ToArray();trace.Clear();
   Mode.SetValue(null,true);try{b=PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(v,n,c,ix.ToArray(),new Bounds(new Vector3(side/2f,0,side/2f),new Vector3(side,0,side)),0.85f,1f,0,24,check,offset);}catch(InvalidOperationException e){errorB=e.Message;}
   CollectionAssert.AreEqual(expected,trace);Assert.AreEqual(errorA,errorB);if(errorA!=null){Assert.IsNull(b);return;}
   CollectionAssert.AreEqual(a.Vertices,b.Vertices);CollectionAssert.AreEqual(a.Normals,b.Normals);CollectionAssert.AreEqual(a.Colors,b.Colors);CollectionAssert.AreEqual(a.Indices,b.Indices);CollectionAssert.AreEqual(a.ColorSourceIndices,b.ColorSourceIndices);CollectionAssert.AreEqual(expected,trace);Assert.AreEqual(a.Bounds,b.Bounds);Assert.AreEqual(a.EdgeCollapses,b.EdgeCollapses);Assert.Greater(a.EdgeCollapses,0);
  }
 }
}
#endif
