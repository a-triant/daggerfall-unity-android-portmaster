#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // Reuse is scoped to the existing RMB owner. All-false Editor controls
        // reproduce family 57; production serial opt-out retains that path too.
        private static bool ReuseValidatedFarGeometry
        {
            get {
#if UNITY_EDITOR
                return editorPhase128GeometryVariants;
#else
                return UseFarConditionPipeline;
#endif
            }
        }
        private static bool ReuseFarConditionComputation
        {
            get {
#if UNITY_EDITOR
                return editorPhase128ReuseComputation;
#else
                return UseFarConditionPipeline;
#endif
            }
        }
        private static bool GroupFarTextureIdentity
        {
            get {
#if UNITY_EDITOR
                return editorPhase128GroupedTextureIdentity;
#else
                return UseFarConditionPipeline;
#endif
            }
        }
        private sealed partial class FarTextureAverageCache
        {
            private Dictionary<string,string> conditionIdentities;
            public void BeginConditionIdentity()
            {if(conditionIdentities!=null)throw new InvalidOperationException("Nested FAR material identity scope");conditionIdentities=new Dictionary<string,string>(StringComparer.Ordinal);}
            public void AbandonConditionIdentity(){conditionIdentities=null;}
            public string IdentifyForCondition(string path)
            {
                if(conditionIdentities==null)return Identify(path);
                if(!conditionIdentities.TryGetValue(path,out string identity)){identity=Identify(path);conditionIdentities.Add(path,identity);}return identity;
            }
            public bool EndConditionIdentity(out string error)
            {
                error=null;try
                {
                    if(conditionIdentities!=null)foreach(var identity in conditionIdentities)
                        if(!string.Equals(identity.Value,Identify(identity.Key),StringComparison.Ordinal))
                        {error="FAR texture or palette changed during condition extraction";return false;}
                    return true;
                }
                catch(Exception ex){error="FAR condition identity validation: "+ex.Message;return false;}
                finally{conditionIdentities=null;}
            }
        }
        private sealed partial class FarPreparationContext
        {
            private sealed class ValidatedVariant
            {
                public string Identity,PayloadId;
                public PortableRuntimeV2FarSharedGeometryPayload Data;
            }
            private List<ValidatedVariant> phase128Geometries;
            private long phase128GeometryBytes;
            public void ClearPhase128Geometries(){phase128Geometries=null;phase128GeometryBytes=0;}
            public void RememberPhase128Geometry()
            {
                if(Geometry==null||GeometryPayloadId==null||ValidatedIdentity!=Geometry.GeometryIdentity)return;
                if(phase128Geometries==null)phase128Geometries=new List<ValidatedVariant>();
                foreach(var entry in phase128Geometries)if(entry.Identity==ValidatedIdentity)return;
                long size=(long)Geometry.Vertices.Length*12+(long)Geometry.Normals.Length*12+(long)Geometry.Indices.Length*4+(long)Geometry.ColorSourceIndices.Length*4;
                if(phase128Geometries.Count>=2||size>512*1024-phase128GeometryBytes)return;
                phase128Geometries.Add(new ValidatedVariant{Identity=ValidatedIdentity,PayloadId=GeometryPayloadId,Data=Geometry});
                phase128GeometryBytes+=size;
#if UNITY_EDITOR
                Interlocked.Add(ref editorPhase128GeometryBytes,size);
#endif
            }
            public bool TryGetPhase128Geometry(string identity,out PortableRuntimeV2FarSharedGeometryPayload data,out string payloadId)
            {
                data=null;payloadId=null;
                if(phase128Geometries!=null)foreach(var entry in phase128Geometries)if(entry.Identity==identity)
                {data=entry.Data;payloadId=entry.PayloadId;return true;}
                return false;
            }
        }
        private bool TryCapturePhase128Variant(string block,Mesh source,Material[] materials,int[] keys,DaggerfallMesh mesh,
            int archives,bool archiveCap,ulong windowMask,Color32[] colors,string scope,out ConditionSnapshot snapshot)
        {
#if UNITY_EDITOR
            using(PortableRuntimeV2FarCostProbe.Enter(44,"Condition.GeometryVariantCapture"))
            {
#endif
            snapshot=null;var prepared=farPreparation;
            if(prepared==null||prepared.Source!=source||prepared.Proxy==null||prepared.Geometry==null||prepared.Slots==null||prepared.Slots.Length!=colors.Length)return false;
            float[] ratios=archives>8?ComplexFarTargetTriangleRatios:OrdinaryFarTargetTriangleRatios;
            if(!TryCreateFarSharedContextCore(block,source,materials,keys,archives,archiveCap,windowMask,mesh,prepared.Proxy,ratios,1,out var context,out _,prepared))return false;
            var geometry=prepared.Geometry;string id=prepared.GeometryPayloadId;
#if UNITY_EDITOR
            if(activeConditionTrace!=null){activeConditionTrace.EditorGeometryPolicy=context.GeometryIdentity;activeConditionTrace.EditorGeometryReuse=1;}
#endif
            if(context.GeometryIdentity!=prepared.ValidatedIdentity)
            {
#if UNITY_EDITOR
                Interlocked.Increment(ref editorPhase128ContextMisses);
                if(activeConditionTrace!=null)activeConditionTrace.EditorGeometryReuse=3;
#endif
                if(!prepared.TryGetPhase128Geometry(context.GeometryIdentity,out geometry,out id))return false;
#if UNITY_EDITOR
                Interlocked.Increment(ref editorPhase128GeometryHits);
                if(activeConditionTrace!=null)activeConditionTrace.EditorGeometryReuse=2;
#endif
            }
            if(id==null)return false;
            int vertices=Math.Max(prepared.ProxyVertices.Length,geometry.VertexCount);
#if UNITY_EDITOR
            if(editorPhase128ExtendedQueue)
            {if(!Phase128CapacityFits(vertices,editorConditionPipeline.Capacity))return false;}
            else
#endif
            if(!ConditionSnapshotsFit(vertices,Math.Max(2,editorPhase126AsyncPublication&&editorPhase126Capacity>=2?Math.Min(3,editorPhase126Capacity-1):editorFarConditionWorkers)))return false;
            context.CacheRoot=PocCache.GetFarSharedRoot(scope);
            snapshot=new ConditionSnapshot{Block=block,Context=context,Geometry=geometry,GeometryPayloadId=id,Vertices=prepared.ProxyVertices,Normals=prepared.ProxyNormals,
                Indices=prepared.ProxyIndices,Slots=prepared.Slots,MaterialColors=colors};return true;
#if UNITY_EDITOR
            }
#endif
        }
        // Memo inputs are immutable arrays owned by this RMB's pipeline. Equality
        // includes exact geometry/slot ownership and all sampled Color32 values.
        // Every reuse still makes the exact condition-specific mapping identity.
        private sealed class ConditionMemoStore
        {
            private sealed class Entry
            {
                public PortableRuntimeV2FarSharedGeometryPayload Geometry;
                public Vector3[] Vertices, Normals;
                public int[] Indices;
                public int[][] Slots;
                public Color32[] MaterialColors;
                public byte[] ColorBytes;
                public ulong InputHash, CandidateHash;
                public string InputColors, ColorFingerprint;
            }
            private readonly object gate=new object();
            private readonly List<Entry> entries=new List<Entry>();
            private long bytes;
            private static bool Matches(Entry e,ConditionSnapshot s)
            {
                if(!ReferenceEquals(e.Geometry,s.Geometry)||!ReferenceEquals(e.Vertices,s.Vertices)||
                   !ReferenceEquals(e.Normals,s.Normals)||!ReferenceEquals(e.Indices,s.Indices)||
                   !ReferenceEquals(e.Slots,s.Slots)||e.MaterialColors.Length!=s.MaterialColors.Length)return false;
                for(int i=0;i<e.MaterialColors.Length;i++)if(!e.MaterialColors[i].Equals(s.MaterialColors[i]))return false;
                return true;
            }
            public bool TryUse(ConditionResult r)
            {
                lock(gate)
                {
                    foreach(var e in entries)if(Matches(e,r.Input))
                    {
                        r.Input.Context.InputMeshHash=e.InputHash;r.Input.Context.InputColorFingerprint=e.InputColors;
                        r.CandidateHash=e.CandidateHash;r.ColorFingerprint=e.ColorFingerprint;r.ColorBytes=e.ColorBytes;
                        return true;
                    }
                }
                return false;
            }
            public void Add(ConditionResult r)
            {
                lock(gate)
                {
                    if(entries.Count>=8||r.ColorBytes==null)return;
                    foreach(var e in entries)if(Matches(e,r.Input))return;
                    var s=r.Input;
                    long retention=r.ColorBytes.Length+(long)s.MaterialColors.Length*4;
                    bool geometryAlreadyOwned=false;
                    foreach(var e in entries)if(ReferenceEquals(e.Geometry,s.Geometry)){geometryAlreadyOwned=true;break;}
                    if(!geometryAlreadyOwned)retention+=(long)s.Geometry.Vertices.Length*12+(long)s.Geometry.Normals.Length*12+
                        (long)s.Geometry.Indices.Length*4+(long)s.Geometry.ColorSourceIndices.Length*4;
                    if(retention>512*1024-bytes)return;
                    entries.Add(new Entry{Geometry=s.Geometry,Vertices=s.Vertices,Normals=s.Normals,Indices=s.Indices,Slots=s.Slots,
                        MaterialColors=(Color32[])s.MaterialColors.Clone(),ColorBytes=r.ColorBytes,InputHash=s.Context.InputMeshHash,
                        InputColors=s.Context.InputColorFingerprint,CandidateHash=r.CandidateHash,ColorFingerprint=r.ColorFingerprint});
                    bytes+=retention;
#if UNITY_EDITOR
                    Interlocked.Add(ref editorPhase128MemoBytes,r.ColorBytes.Length);
#endif
                }
            }
        }
        private static void ComputeConditionWithReuse(ConditionResult result,Action checkpoint,ConditionMemoStore store)
        {
            checkpoint();
#if UNITY_EDITOR
            bool memoUsed;
            using(PortableRuntimeV2FarCostProbe.Enter(42,"Condition.ExactMemoLookup"))memoUsed=store.TryUse(result);
            if(result.Input.Trace!=null)result.Input.Trace.EditorMemoReuse=memoUsed?1:2;
            if(!memoUsed)
#else
            if(!store.TryUse(result))
#endif
            {
#if UNITY_EDITOR
                Interlocked.Increment(ref editorPhase128MemoMisses);
#endif
                ComputeCondition(result,checkpoint);store.Add(result);return;
            }
#if UNITY_EDITOR
            Interlocked.Increment(ref editorPhase128MemoHits);
#endif
            var c=result.Input.Context;
            c.MappingId=ComputeFarFingerprint(writer=>{writer.Write("PRV2.FAR.ConditionMapping.v1");writer.Write(c.GeometryIdentity);writer.Write(c.SourceFingerprint);writer.Write(c.PolicyFingerprint);writer.Write(c.Climate);writer.Write(c.Season);writer.Write(c.WindowStyle);writer.Write(c.InputColorFingerprint);writer.Write(c.InputMeshHash);});
#if UNITY_EDITOR
            editorPhase126StageCheckpoint?.Invoke("validated",result.Input.Trace==null?-1:result.Input.Trace.Ordinal);
#endif
            result.Input.Trace?.Mark(ConditionBoundary.Validated);checkpoint();
        }
    }
}
#endif
