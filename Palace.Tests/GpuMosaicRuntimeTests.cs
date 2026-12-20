using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuMosaicRuntimeTests
{
    [Fact]
    public void Atlas_reserve_aborts_without_committing_a_failed_upload()
    {
        var atlas = new GpuMosaicAtlasLru(capacity: 2);
        Assert.True(atlas.TryReserveSlot("a", out var slotA, out var evicted));
        Assert.Null(evicted);
        atlas.CommitInsert("a", slotA);
        Assert.True(atlas.TryGetSlot("a", out _));

        Assert.True(atlas.TryReserveSlot("b", out var slotB, out evicted));
        Assert.Null(evicted);
        atlas.AbortReserve(slotB, evicted);
        Assert.False(atlas.TryGetSlot("b", out _));
        Assert.Equal(1, atlas.ResidentCount);

        Assert.True(atlas.TryReserveSlot("c", out _, out evicted));
        Assert.Null(evicted);
        atlas.CommitInsert("c", slotB);
        Assert.True(atlas.TryGetSlot("c", out _));

        Assert.True(atlas.TryReserveSlot("d", out var slotD, out evicted));
        Assert.Equal("a", evicted);
        atlas.AbortReserve(slotD, evicted);
        Assert.True(atlas.TryGetSlot("a", out var restored));
        Assert.Equal(slotA, restored);
        Assert.False(atlas.TryGetSlot("d", out _));
    }

    [Fact]
    public void Atlas_lru_evicts_the_least_recent_unpinned_slot()
    {
        var atlas = new GpuMosaicAtlasLru(capacity: 3);
        Assert.True(atlas.TryInsert("a", out var slotA, out var evicted));
        Assert.Null(evicted);
        Assert.True(atlas.TryInsert("b", out _, out evicted));
        Assert.Null(evicted);
        Assert.True(atlas.TryInsert("c", out _, out evicted));
        Assert.Null(evicted);
        Assert.Equal(0, atlas.FreeCount);

        Assert.True(atlas.TryGetSlot("a", out var touched));
        Assert.Equal(slotA, touched);

        Assert.True(atlas.TryInsert("d", out var slotD, out evicted));
        Assert.Equal("b", evicted);
        Assert.True(atlas.TryGetSlot("a", out _));
        Assert.False(atlas.TryGetSlot("b", out _));
        Assert.True(atlas.TryGetSlot("d", out var gotD));
        Assert.Equal(slotD, gotD);

        atlas.Pin("a", true);
        atlas.Pin("c", true);
        atlas.Pin("d", true);
        Assert.False(atlas.TryInsert("e", out _, out evicted));
        Assert.Null(evicted);
        atlas.Pin("c", false);
        Assert.True(atlas.TryInsert("e", out _, out evicted));
        Assert.Equal("c", evicted);
    }

    [Fact]
    public void Placeholder_waits_150ms_then_fades_100ms_ease_out_only_when_uncached()
    {
        Assert.False(GpuMosaicPlaceholder.ShouldShowPlaceholder(149, cached: false, onScreen: true));
        Assert.True(GpuMosaicPlaceholder.ShouldShowPlaceholder(150, cached: false, onScreen: true));
        Assert.False(GpuMosaicPlaceholder.ShouldShowPlaceholder(400, cached: true, onScreen: true));
        Assert.False(GpuMosaicPlaceholder.ShouldShowPlaceholder(400, cached: false, onScreen: false));

        Assert.False(GpuMosaicPlaceholder.ShouldCrossFade(waitedPastThreshold: false, cached: false, onScreen: true));
        Assert.False(GpuMosaicPlaceholder.ShouldCrossFade(waitedPastThreshold: true, cached: true, onScreen: true));
        Assert.True(GpuMosaicPlaceholder.ShouldCrossFade(waitedPastThreshold: true, cached: false, onScreen: true));

        Assert.Equal(1, GpuMosaicPlaceholder.ThumbOpacity(0, crossFade: false));
        Assert.Equal(0, GpuMosaicPlaceholder.ThumbOpacity(0, crossFade: true));
        Assert.Equal(1, GpuMosaicPlaceholder.ThumbOpacity(100, crossFade: true));
        var mid = GpuMosaicPlaceholder.ThumbOpacity(50, crossFade: true);
        Assert.InRange(mid, 0.55, 0.95);
        Assert.True(mid > 0.5);
        Assert.True(GpuMosaicPlaceholder.EaseOutCubic(0.5) > 0.5);
        Assert.Equal(0, GpuMosaicPlaceholder.EaseOutCubic(0), 5);
        Assert.Equal(1, GpuMosaicPlaceholder.EaseOutCubic(1), 5);
        Assert.True(GpuMosaicPlaceholder.FadeActive(40, crossFade: true));
        Assert.False(GpuMosaicPlaceholder.FadeActive(100, crossFade: true));
        Assert.False(GpuMosaicPlaceholder.FadeActive(40, crossFade: false));
    }

    [Fact]
    public void Deferred_zero_size_try_start_succeeds_without_fallback()
    {
        const double zero = 0;
        const double sized = 800;
        Assert.False(GpuMosaicEnsurePolicy.IsLaidOut(disposed: false, hasXamlRoot: true, zero, zero));
        Assert.False(
            GpuMosaicEnsurePolicy.ShouldFallbackAfterTryStart(
                laidOut: false,
                initSucceeded: false));
        Assert.True(GpuMosaicEnsurePolicy.TryStartSucceeds(laidOut: false, initSucceeded: false));

        Assert.True(GpuMosaicEnsurePolicy.IsLaidOut(disposed: false, hasXamlRoot: true, sized, sized));
        Assert.False(GpuMosaicEnsurePolicy.TryStartSucceeds(laidOut: true, initSucceeded: false));
        Assert.True(GpuMosaicEnsurePolicy.ShouldFallbackAfterTryStart(laidOut: true, initSucceeded: false));
        Assert.True(
            GpuMosaicEnsurePolicy.ShouldRaiseGpuFailedWhenSized(laidOut: true, initSucceeded: false));
        Assert.False(
            GpuMosaicEnsurePolicy.ShouldRaiseGpuFailedWhenSized(laidOut: false, initSucceeded: false));
    }

    [Fact]
    public void Sized_init_success_does_not_fallback()
    {
        Assert.True(GpuMosaicEnsurePolicy.TryStartSucceeds(laidOut: true, initSucceeded: true));
        Assert.False(GpuMosaicEnsurePolicy.ShouldFallbackAfterTryStart(laidOut: true, initSucceeded: true));
        Assert.False(
            GpuMosaicEnsurePolicy.ShouldRaiseGpuFailedWhenSized(laidOut: true, initSucceeded: true));
    }

    [Fact]
    public void Fallback_keeps_the_toggle_on_and_returns_to_items_view()
    {
        var state = new GpuMosaicHostState();
        Assert.True(state.UseItemsView);
        Assert.False(state.UseGpuHost);

        state.ApplyToggle(true);
        state.NotifyGpuStarted();
        Assert.True(state.ToggleOn);
        Assert.True(state.UseGpuHost);
        Assert.False(state.FallbackActive);

        state.NotifyGpuFailed();
        Assert.True(state.ToggleOn);
        Assert.True(state.FallbackActive);
        Assert.True(state.UseItemsView);
        Assert.False(state.UseGpuHost);
        Assert.Contains(
            GpuMosaicHostState.FallbackSuffix,
            state.Description(PerformanceSettings.GpuMosaicGridDescription),
            StringComparison.Ordinal);

        state.NotifyDeviceLostRecoveryFailed();
        Assert.True(state.ToggleOn);
        Assert.True(state.UseItemsView);

        state.ApplyToggle(false);
        Assert.False(state.ToggleOn);
        Assert.False(state.FallbackActive);
        Assert.Equal(
            PerformanceSettings.GpuMosaicGridDescription,
            state.Description(PerformanceSettings.GpuMosaicGridDescription));
        Assert.False(PerformanceSettings.DefaultGpuMosaicGrid);
    }

    [Fact]
    public void Two_composition_holds_do_not_release_each_others_runtime_ref()
    {
        var refs = 0;
        var first = new GpuCompositionHold();
        var second = new GpuCompositionHold();
        Assert.True(first.TryHold(() => { refs++; return 0; }, () => false, () => refs--));
        Assert.True(second.TryHold(() => { refs++; return 0; }, () => false, () => refs--));
        Assert.Equal(2, refs);
        first.Release(() => refs--);
        Assert.Equal(1, refs);
        Assert.True(second.Held);
        second.Release(() => refs--);
        Assert.Equal(0, refs);
    }
}
