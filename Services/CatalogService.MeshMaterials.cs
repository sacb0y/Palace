using Palace.Helpers;

namespace Palace.Services;

public sealed partial class CatalogService
{
    public Task SyncMeshMaterialSlotsAsync(string assetId, IReadOnlyList<MeshMaterialSlotRecord> slots) =>
        _db.WriteAsync(conn =>
        {
            using var tx = conn.BeginTransaction();
            foreach (var slot in slots)
            {
                string? textureId = null;
                if (slot.Source != MeshMaterialSource.None)
                {
                    textureId = Guid.NewGuid().ToString("N");
                    using var tex = conn.CreateCommand();
                    tex.Transaction = tx;
                    tex.CommandText = """
                        INSERT INTO Model3DTextureRef
                            (Id, AssetId, Path, EmbeddedIndex, Width, Height, IsMissing, LastSeen)
                        VALUES ($id, $asset, $path, $embedded, $w, $h, $missing, $seen)
                        """;
                    tex.Parameters.AddWithValue("$id", textureId);
                    tex.Parameters.AddWithValue("$asset", assetId);
                    tex.Parameters.AddWithValue("$path", (object?)NullIfEmpty(slot.ResolvedPath) ?? DBNull.Value);
                    tex.Parameters.AddWithValue("$embedded", slot.Source == MeshMaterialSource.Embedded ? slot.EmbeddedIndex : DBNull.Value);
                    tex.Parameters.AddWithValue("$w", slot.Width);
                    tex.Parameters.AddWithValue("$h", slot.Height);
                    tex.Parameters.AddWithValue("$missing", slot.Resolved ? 0 : 1);
                    tex.Parameters.AddWithValue("$seen", DateTime.UtcNow.ToString("o"));
                    tex.ExecuteNonQuery();
                }

                using var upsert = conn.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO Model3DMaterialSlot
                        (Id, AssetId, SlotKey, MaterialName, MeshNames, Channel, DefaultSource,
                         DefaultTextureRefId, OriginalPath, Packing, BaseR, BaseG, BaseB, MaterialIndex)
                    VALUES ($id, $asset, $key, $mat, $mesh, $channel, $source, $tex, $orig, $pack, $r, $g, $b, $index)
                    ON CONFLICT(AssetId, SlotKey) DO UPDATE SET
                        MaterialName = excluded.MaterialName,
                        MeshNames = excluded.MeshNames,
                        Channel = excluded.Channel,
                        DefaultSource = excluded.DefaultSource,
                        DefaultTextureRefId = excluded.DefaultTextureRefId,
                        OriginalPath = excluded.OriginalPath,
                        Packing = excluded.Packing,
                        BaseR = excluded.BaseR,
                        BaseG = excluded.BaseG,
                        BaseB = excluded.BaseB,
                        MaterialIndex = excluded.MaterialIndex
                    """;
                upsert.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
                upsert.Parameters.AddWithValue("$asset", assetId);
                upsert.Parameters.AddWithValue("$key", slot.SlotKey);
                upsert.Parameters.AddWithValue("$mat", slot.MaterialName);
                upsert.Parameters.AddWithValue("$mesh", slot.MeshNames);
                upsert.Parameters.AddWithValue("$channel", MeshMaterialCatalog.ChannelKey(slot.Channel));
                upsert.Parameters.AddWithValue("$source", slot.Source switch
                {
                    MeshMaterialSource.Embedded => "embedded",
                    MeshMaterialSource.File => "fbx-ref",
                    _ => "none"
                });
                upsert.Parameters.AddWithValue("$tex", (object?)textureId ?? DBNull.Value);
                upsert.Parameters.AddWithValue("$orig", slot.OriginalPath);
                upsert.Parameters.AddWithValue("$pack", slot.Packing);
                upsert.Parameters.AddWithValue("$r", slot.BaseR);
                upsert.Parameters.AddWithValue("$g", slot.BaseG);
                upsert.Parameters.AddWithValue("$b", slot.BaseB);
                upsert.Parameters.AddWithValue("$index", slot.MaterialIndex);
                upsert.ExecuteNonQuery();
            }

            tx.Commit();
        });

    public Task<IReadOnlyList<MeshMaterialOverrideRecord>> GetMeshMaterialOverridesAsync(string assetId) =>
        _db.ReadAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT s.SlotKey, o.Channel, t.Path, o.VariantSetId
                FROM Model3DSlotOverride o
                JOIN Model3DMaterialSlot s ON s.Id = o.SlotId
                JOIN Model3DTextureRef t ON t.Id = o.TextureRefId
                WHERE o.AssetId = $asset
                """;
            cmd.Parameters.AddWithValue("$asset", assetId);
            var rows = new List<MeshMaterialOverrideRecord>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new MeshMaterialOverrideRecord
                {
                    SlotKey = reader.GetString(0),
                    Channel = reader.GetString(1),
                    Path = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    VariantSetId = reader.IsDBNull(3) ? "" : reader.GetString(3)
                });
            }

            return (IReadOnlyList<MeshMaterialOverrideRecord>)rows;
        });

    public Task SetMeshMaterialOverrideAsync(string assetId, string slotKey, string channel, string path) =>
        _db.WriteAsync(conn =>
        {
            using var tx = conn.BeginTransaction();
            var slotId = FindSlotId(conn, tx, assetId, slotKey)
                ?? throw new InvalidOperationException("Material slot is not in the catalog.");
            var textureId = Guid.NewGuid().ToString("N");
            using (var tex = conn.CreateCommand())
            {
                tex.Transaction = tx;
                tex.CommandText = """
                    INSERT INTO Model3DTextureRef (Id, AssetId, Path, IsMissing, LastSeen)
                    VALUES ($id, $asset, $path, 0, $seen)
                    """;
                tex.Parameters.AddWithValue("$id", textureId);
                tex.Parameters.AddWithValue("$asset", assetId);
                tex.Parameters.AddWithValue("$path", path);
                tex.Parameters.AddWithValue("$seen", DateTime.UtcNow.ToString("o"));
                tex.ExecuteNonQuery();
            }

            using (var upsert = conn.CreateCommand())
            {
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO Model3DSlotOverride
                        (Id, AssetId, SlotId, Channel, TextureRefId, VariantSetId, UpdatedAt)
                    VALUES ($id, $asset, $slot, $channel, $tex, '', $at)
                    ON CONFLICT(AssetId, SlotId, Channel, VariantSetId) DO UPDATE SET
                        TextureRefId = excluded.TextureRefId,
                        UpdatedAt = excluded.UpdatedAt
                    """;
                upsert.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
                upsert.Parameters.AddWithValue("$asset", assetId);
                upsert.Parameters.AddWithValue("$slot", slotId);
                upsert.Parameters.AddWithValue("$channel", channel);
                upsert.Parameters.AddWithValue("$tex", textureId);
                upsert.Parameters.AddWithValue("$at", DateTime.UtcNow.ToString("o"));
                upsert.ExecuteNonQuery();
            }

            tx.Commit();
        });

    public Task ClearMeshMaterialOverrideAsync(string assetId, string slotKey, string channel) =>
        _db.WriteAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM Model3DSlotOverride
                WHERE AssetId = $asset
                  AND Channel = $channel
                  AND VariantSetId = ''
                  AND SlotId IN (SELECT Id FROM Model3DMaterialSlot WHERE AssetId = $asset AND SlotKey = $key)
                """;
            cmd.Parameters.AddWithValue("$asset", assetId);
            cmd.Parameters.AddWithValue("$channel", channel);
            cmd.Parameters.AddWithValue("$key", slotKey);
            cmd.ExecuteNonQuery();
        });

    public Task ClearAllMeshMaterialOverridesAsync(string assetId) =>
        _db.WriteAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM Model3DSlotOverride
                WHERE AssetId = $asset AND VariantSetId = ''
                """;
            cmd.Parameters.AddWithValue("$asset", assetId);
            cmd.ExecuteNonQuery();
        });

    public Task<int> CountMeshMaterialOverridesAsync(string assetId) =>
        _db.ReadAsync(conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT COUNT(*) FROM Model3DSlotOverride
                WHERE AssetId = $asset AND VariantSetId = ''
                """;
            cmd.Parameters.AddWithValue("$asset", assetId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        });

    private static string? FindSlotId(Microsoft.Data.Sqlite.SqliteConnection conn, Microsoft.Data.Sqlite.SqliteTransaction tx, string assetId, string slotKey)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id FROM Model3DMaterialSlot WHERE AssetId = $asset AND SlotKey = $key";
        cmd.Parameters.AddWithValue("$asset", assetId);
        cmd.Parameters.AddWithValue("$key", slotKey);
        return cmd.ExecuteScalar() as string;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
