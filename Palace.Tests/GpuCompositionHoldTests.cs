using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuCompositionHoldTests
{
    [Fact]
    public void Device_lost_after_ensure_releases_the_runtime_ref()
    {
        var refs = 0;
        var hold = new GpuCompositionHold();
        var held = hold.TryHold(
            () =>
            {
                refs++;
                return 0;
            },
            () => true,
            () => refs--);

        Assert.False(held);
        Assert.False(hold.Held);
        Assert.Equal(0, refs);
    }

    [Fact]
    public void Successful_hold_releases_once_on_dispose()
    {
        var refs = 0;
        var hold = new GpuCompositionHold();
        Assert.True(hold.TryHold(
            () =>
            {
                refs++;
                return 0;
            },
            () => false,
            () => refs--));
        Assert.Equal(1, refs);
        hold.Release(() => refs--);
        hold.Release(() => refs--);
        Assert.Equal(0, refs);
    }
}
