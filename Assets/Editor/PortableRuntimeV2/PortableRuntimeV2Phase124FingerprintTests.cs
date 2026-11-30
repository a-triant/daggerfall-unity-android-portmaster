#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2Phase124FingerprintTests
    {
        private static readonly FieldInfo Mode=typeof(PortableRuntimeV2FarSharedResourceCodec).GetField("editorPhase124BufferedFingerprints",BindingFlags.NonPublic|BindingFlags.Static);
        [TearDown]public void Reset(){Mode.SetValue(null,false);}
        [TestCase(0)][TestCase(1)][TestCase(31)][TestCase(64)][TestCase(1023)][TestCase(2048)][TestCase(2049)][TestCase(5436)][TestCase(9006)][TestCase(12288)]
        public void BufferedColorFingerprintIsExactAcrossBlockBoundaries(int length)
        {
            var colors=new Color32[length];for(int i=0;i<length;i++)colors[i]=new Color32((byte)i,(byte)(i>>2),(byte)(i*37),(byte)(i%256));
            Mode.SetValue(null,false);string expected=PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(colors);
            Mode.SetValue(null,true);Assert.AreEqual(expected,PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(colors));Assert.IsNotNull(expected);
        }
        [TestCase(0)][TestCase(1)][TestCase(1024)][TestCase(4097)][TestCase(12288)]
        public void BufferedGeometryFingerprintPreservesAllSerializedBits(int count)
        {
            var vertices=new Vector3[count];var normals=new Vector3[count];var indices=new int[count];var lineage=new int[count];
            uint[] bits={0,0x80000000,1,0x3f800000,0x7f800000,0xff800000,0x7fc01234};
            for(int i=0;i<count;i++){float value=BitConverter.ToSingle(BitConverter.GetBytes(bits[i%bits.Length]),0);vertices[i]=new Vector3(value,i*0.125f,-i);normals[i]=new Vector3(0,1,value);indices[i]=i;lineage[i]=count-i-1;}
            var bounds=new Bounds(Vector3.zero,Vector3.one);
            Mode.SetValue(null,false);string expected=PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(vertices,normals,indices,bounds,lineage,1);
            Mode.SetValue(null,true);Assert.AreEqual(expected,PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(vertices,normals,indices,bounds,lineage,1));Assert.IsNotNull(expected);
        }
        [Test]public void NullInputsRetainUnavailableBehavior()
        {foreach(bool buffered in new[]{false,true}){Mode.SetValue(null,buffered);Assert.IsNull(PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(null));Assert.IsNull(PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(null,null,null,default(Bounds),null,0));}}
    }
}
#endif
