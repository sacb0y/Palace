using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothTileSessionTests
{
    [Fact]
    public void SyntheticSession_BuildsCoarsePinnedTiles()
    {
        var session = new SmoothTileSession(3000, 2000, availableVramBytes: 1L << 30);
        Assert.True(session.CoarseLevel >= 1);
        Assert.Equal(SmoothTileMath.CoarseLevelIndex(3000, 2000), session.CoarseLevel);
        var ms = session.BuildSyntheticLevel0AndCoarse();
        Assert.True(ms >= 0);
        Assert.True(session.CoarseTileCount > 0);
        Assert.True(session.Cpu.Count >= session.CoarseTileCount);
        Assert.Equal(session.CoarseTileCount, session.Lru.ResidentCount);
        Assert.Equal(0, session.Cpu.Count - session.CoarseTileCount);
        Assert.Contains("Border=2", session.StatusLine(), StringComparison.Ordinal);
        Assert.Contains("RGBA16F", session.StatusLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void SyntheticSession_Over8192_BuildsCoarse()
    {
        // Restored >8192 coverage (Wimbly should-fix).
        var session = new SmoothTileSession(9000, 5000, availableVramBytes: 4L << 30);
        Assert.True(session.CoarseLevel >= 1);
        Assert.Equal(SmoothTileMath.CoarseLevelIndex(9000, 5000), session.CoarseLevel);
        var ms = session.BuildSyntheticLevel0AndCoarse();
        Assert.True(ms >= 0);
        Assert.True(session.CoarseTileCount > 0);
        Assert.Equal(session.CoarseTileCount, session.Lru.ResidentCount);
    }

    [Fact]
    public async Task DecodeGate_BlocksPyramidWhenPathRefused()
    {
        var session = new SmoothTileSession(512, 512);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await session.BuildPyramidAsync(CancellationToken.None, sourcePath: "/no/such/palace-v1-tile-file.bin"));
    }

    [Fact]
    public void Float16_RoundToNearestEven_Smoke()
    {
        Assert.Equal(0, SmoothTileSession.Float32ToFloat16Bits(0f));
        Assert.NotEqual((ushort)0, SmoothTileSession.Float32ToFloat16Bits(1f));
        Assert.NotEqual((ushort)0, SmoothTileSession.Float32ToFloat16Bits(4f));
        Assert.Equal((ushort)0x3c00, SmoothTileSession.Float32ToFloat16Bits(1f));
    }

    [Fact]
    public async Task BuildFromWorking_CoarseLevel0_Level0TilesMatchImagePixels()
    {
        // Longest side ≤2048 → CoarseLevel == 0. Must use decoded Working, not
        // MakeProceduralTile (Wimbly round 4: flat 640×360 still showed gradient).
        const int w = 640;
        const int h = 360;
        const float r = 67f / 255f;
        const float g = 135f / 255f;
        const float b = 203f / 255f;
        var src = new float[w * h * 4];
        for (var i = 0; i < src.Length; i += 4)
        {
            src[i] = r;
            src[i + 1] = g;
            src[i + 2] = b;
            src[i + 3] = 1f;
        }

        using var decode = new SmoothWorkingDecode();
        var working = await decode.DecodeAsync(src, w, h, ImagingStillNormalize.OptionsForRadiance());
        Assert.NotNull(working);

        var session = new SmoothTileSession(w, h, availableVramBytes: 1L << 28);
        Assert.Equal(0, session.CoarseLevel);
        _ = await session.BuildFromWorkingAsync(working!, CancellationToken.None);
        Assert.True(session.UsedWorkingDecode);
        Assert.True(session.PyramidBuilt);

        var id = new SmoothTileId(0, 0, 0);
        Assert.True(session.Cpu.TryGet(id, out var built));
        var expect = SmoothWorkingDecode.TileFromWorkingLevel0(
            working!.WorkingRgba, w, h, tileX: 0, tileY: 0);
        Assert.Equal(expect.Length, built.Length);
        Assert.Equal(expect, built);

        // Centre content texel ≈ Working pixel (not only same-encoder identity).
        var cx = w / 2;
        var cy = h / 2;
        var (sx, sy) = SmoothTileMath.ContentToSlot(cx, cy);
        var bi = ((sy * SmoothTileMath.SlotSize) + sx) * 8;
        var si = ((cy * w) + cx) * 4;
        var wr = HalfBitsToFloat(built[bi], built[bi + 1]);
        var wg = HalfBitsToFloat(built[bi + 2], built[bi + 3]);
        var wb = HalfBitsToFloat(built[bi + 4], built[bi + 5]);
        Assert.Equal(working.WorkingRgba[si], wr, precision: 3);
        Assert.Equal(working.WorkingRgba[si + 1], wg, precision: 3);
        Assert.Equal(working.WorkingRgba[si + 2], wb, precision: 3);
        // Relative channel order matches flat RGB (not procedural gradient).
        Assert.True(wg > wr && wb > wg);
        Assert.InRange(wr / Math.Max(1e-6f, working.WorkingRgba[si]), 0.98f, 1.02f);
    }

    [Fact]
    public async Task StripSession_BuildsTileCoarserThanCoarse()
    {
        const int w = 3000;
        const int h = 1600;
        using var decode = new SmoothWorkingDecode();
        var working = await decode.DecodeStripToRgba16FAsync(
            w, h, (x, y) => (0.4f, 0.2f, 0.1f, 1f));
        Assert.NotNull(working);
        Assert.False(working!.HasFloatWorking);

        var session = new SmoothTileSession(w, h, availableVramBytes: 1L << 30);
        Assert.True(session.CoarseLevel >= 1);
        Assert.True(session.MaxLevel > session.CoarseLevel);
        _ = await session.BuildFromWorkingAsync(working, CancellationToken.None);

        var coarser = new SmoothTileId(session.CoarseLevel + 1, 0, 0);
        Assert.False(session.Cpu.TryGet(coarser, out _));
        Assert.True(session.TryEnsureCpuTile(coarser));
        Assert.True(session.Cpu.TryGet(coarser, out var bytes));
        Assert.Equal(SmoothTileMath.BytesPerTileRgba16F(), bytes.Length);
    }

    [Fact]
    public async Task StripSession_BuildsTwoLevelsAboveCoarse_ByRecursing()
    {
        const int w = 3000;
        const int h = 1600;
        using var decode = new SmoothWorkingDecode();
        var working = await decode.DecodeStripToRgba16FAsync(
            w, h, (x, y) => (0.4f, 0.2f, 0.1f, 1f));
        Assert.NotNull(working);

        var session = new SmoothTileSession(w, h, availableVramBytes: 1L << 30);
        Assert.True(session.MaxLevel >= session.CoarseLevel + 2);
        _ = await session.BuildFromWorkingAsync(working!, CancellationToken.None);

        var twoUp = new SmoothTileId(session.CoarseLevel + 2, 0, 0);
        var oneUp = new SmoothTileId(session.CoarseLevel + 1, 0, 0);
        Assert.False(session.Cpu.TryGet(oneUp, out _));
        Assert.True(session.TryEnsureCpuTile(twoUp));
        Assert.True(session.Cpu.TryGet(twoUp, out var bytes));
        Assert.Equal(SmoothTileMath.BytesPerTileRgba16F(), bytes.Length);
        Assert.True(session.Cpu.TryGet(oneUp, out _));
    }

    private static float HalfBitsToFloat(byte lo, byte hi) =>
        (float)BitConverter.UInt16BitsToHalf((ushort)(lo | (hi << 8)));
}
