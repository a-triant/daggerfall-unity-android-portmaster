using System;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Final pre-publication guard for a built page. The builder and registry
    /// both use this boundary so a page cannot become current merely because
    /// mesh construction succeeded.
    /// </summary>
    public static class PortableRuntimeV2PageCommitGuard
    {
        public static bool Validate(
            PortableRuntimeV2Page page,
            PortableRuntimeV2GenerationToken expectedToken,
            PortableRuntimeV2GenerationToken currentToken,
            out string error)
        {
            error = null;
            if (page == null || page.Manifest == null || page.Geometry == null)
                return Fail("Missing page candidate at commit boundary.", out error);
            if (page.IsDisposed)
                return Fail("Page candidate was disposed before commit.", out error);
            if (!page.IsCommitPending)
                return Fail("Page candidate is not in CommitPending state.", out error);
            if (!expectedToken.IsValid || expectedToken != currentToken)
                return Fail("Generation/revision changed before atomic page publish.", out error);
            if (page.Manifest.GenerationToken != expectedToken)
                return Fail("Page manifest generation token does not match the commit token.", out error);

            PortableRuntimeV2PageValidationInput input = new PortableRuntimeV2PageValidationInput
            {
                Manifest = page.Manifest,
                Geometry = page.Geometry,
                PageLocalBounds = page.Manifest.PageLocalBounds,
                PageWorldBounds = page.Manifest.PageWorldBounds,
                Records = page.Manifest.Records,
                TriangleCoverage = page.Manifest.TriangleCoverage,
                InitialVertexTarget = page.Manifest.InitialVertexLimit,
                InitialIndexTarget = page.Manifest.InitialIndexLimit,
                HardVertexCeiling = page.Manifest.VertexLimit,
                HardIndexCeiling = page.Manifest.IndexLimit,
                RequireUInt16Indices = page.Manifest.UsesUInt16Indices,
                ExpectedCanonicalPageHash = page.Manifest.CanonicalPageHash,
                ExpectedGenerationToken = expectedToken,
            };
            return PortableRuntimeV2PageValidator.Validate(input, out error);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    /// <summary>
    /// Small reference slot used by the transient registry. Validation occurs
    /// before the reference changes, so a failed replacement leaves the old
    /// current page untouched. It is also directly testable without Unity
    /// scene objects or gameplay fixtures.
    /// </summary>
    public sealed class PortableRuntimeV2AtomicPageSlot<T> where T : class
    {
        private T current;

        public T Current
        {
            get { return current; }
        }

        public bool TryPublish(T candidate, Func<T, bool> validator, out string error)
        {
            error = null;
            if (candidate == null)
                return Fail("Cannot publish a null page candidate.", out error);
            if (validator == null || !validator(candidate))
                return Fail("Page candidate failed commit validation; current page was retained.", out error);

            current = candidate;
            return true;
        }

        public void Restore(T previous)
        {
            current = previous;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
