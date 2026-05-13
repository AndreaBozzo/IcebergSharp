using Shouldly;
using Xunit;

namespace IcebergSharp.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void RepoBuilds()
    {
        // Phase 0 sanity check: if this runs, the solution restored, compiled,
        // and the test runner wired up correctly across all referenced projects.
        true.ShouldBeTrue();
    }
}
