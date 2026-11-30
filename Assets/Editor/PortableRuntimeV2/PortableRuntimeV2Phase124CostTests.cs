#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2Phase124CostTests
    {
        [Test] public void NestedSynchronousScopesCountCallsWithoutDoubleCountingWall()
        {
            PortableRuntimeV2FarCostProbe.Begin(true);
            using(PortableRuntimeV2FarCostProbe.Enter(38,"outer"))
                for(int i=0;i<3;i++)using(PortableRuntimeV2FarCostProbe.Enter(39,"inner")){System.Threading.Thread.SpinWait(1000);}
            PortableRuntimeV2FarCostProbe.Stop();
            var rows=PortableRuntimeV2FarCostProbe.Snapshot();var outer=rows.Single(x=>x.Stage=="outer");var inner=rows.Single(x=>x.Stage=="inner");
            Assert.AreEqual(1,outer.Calls);Assert.AreEqual(3,inner.Calls);
            Assert.AreEqual(outer.InclusiveTicks-inner.InclusiveTicks,outer.ExclusiveTicks);
            Assert.AreEqual(inner.InclusiveTicks,inner.ExclusiveTicks);
            Assert.IsTrue(outer.Main&&inner.Main);
        }
        [Test] public void DisabledCaptureDoesNotRetainScopes()
        {
            PortableRuntimeV2FarCostProbe.Begin(false);
            using(PortableRuntimeV2FarCostProbe.Enter(39,"disabled")){}
            Assert.IsEmpty(PortableRuntimeV2FarCostProbe.Snapshot());
        }
    }
}
#endif
