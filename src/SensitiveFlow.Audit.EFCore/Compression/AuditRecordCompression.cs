namespace SensitiveFlow.Audit.EFCore.Compression;

/// <summary>
/// Compresses old audit records using configurable algorithms for storage efficiency.
/// </summary>
public class AuditRecordCompression
{
    private readonly CompressionOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuditRecordCompression"/> class.
    /// </summary>
    /// <param name="options">Compression configuration.</param>
    public AuditRecordCompression(CompressionOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.Validate();
        _options = options;
    }

    /// <summary>
    /// Compresses a batch of audit records.
    /// </summary>
    /// <param name="records">JSON-serialized records to compress.</param>
    /// <returns>Compressed data with metadata.</returns>
    public CompressedAuditBatch Compress(string records)
    {
        if (records == null)
        {
            throw new ArgumentNullException(nameof(records));
        }

        var originalBytes = System.Text.Encoding.UTF8.GetBytes(records);
        var compressedBytes = CompressBytes(originalBytes, _options.Algorithm);

        var ratio = originalBytes.Length > 0
            ? (decimal)(originalBytes.Length - compressedBytes.Length) / originalBytes.Length * 100
            : 0;

        return new CompressedAuditBatch
        {
            OriginalSizeBytes = originalBytes.Length,
            CompressedSizeBytes = compressedBytes.Length,
            CompressionRatio = (double)ratio,
            Algorithm = _options.Algorithm,
            CompressedData = System.Convert.ToBase64String(compressedBytes),
            CompressedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Decompresses a batch of audit records.
    /// </summary>
    /// <param name="batch">Compressed batch data.</param>
    /// <returns>Decompressed JSON string.</returns>
    public string Decompress(CompressedAuditBatch batch)
    {
        if (batch == null)
        {
            throw new ArgumentNullException(nameof(batch));
        }

        if (string.IsNullOrEmpty(batch.CompressedData))
        {
            throw new ArgumentException("CompressedData must not be empty.", nameof(batch));
        }

        if (string.IsNullOrEmpty(batch.Algorithm))
        {
            throw new ArgumentException("Algorithm must not be empty.", nameof(batch));
        }

        var compressedBytes = System.Convert.FromBase64String(batch.CompressedData);
        var decompressedBytes = DecompressBytes(compressedBytes, batch.Algorithm);

        return System.Text.Encoding.UTF8.GetString(decompressedBytes);
    }

    private byte[] CompressBytes(byte[] data, string algorithm)
    {
        return algorithm switch
        {
            "GZip" => CompressGZip(data),
            "Deflate" => CompressDeflate(data),
            "Brotli" => CompressBrotli(data),
            _ => data
        };
    }

    private byte[] DecompressBytes(byte[] data, string algorithm)
    {
        return algorithm switch
        {
            "GZip" => DecompressGZip(data),
            "Deflate" => DecompressDeflate(data),
            "Brotli" => DecompressBrotli(data),
            _ => data
        };
    }

    private static byte[] CompressGZip(byte[] data)
    {
        using var output = new System.IO.MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(output, System.IO.Compression.CompressionMode.Compress))
        {
            gzip.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    private static byte[] DecompressGZip(byte[] data)
    {
        using var input = new System.IO.MemoryStream(data);
        using var output = new System.IO.MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress))
        {
            gzip.CopyTo(output);
        }

        return output.ToArray();
    }

    private static byte[] CompressDeflate(byte[] data)
    {
        using var output = new System.IO.MemoryStream();
        using (var deflate = new System.IO.Compression.DeflateStream(output, System.IO.Compression.CompressionMode.Compress))
        {
            deflate.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    private static byte[] DecompressDeflate(byte[] data)
    {
        using var input = new System.IO.MemoryStream(data);
        using var output = new System.IO.MemoryStream();
        using (var deflate = new System.IO.Compression.DeflateStream(input, System.IO.Compression.CompressionMode.Decompress))
        {
            deflate.CopyTo(output);
        }

        return output.ToArray();
    }

    private static byte[] CompressBrotli(byte[] data)
    {
        using var output = new System.IO.MemoryStream();
        using (var brotli = new System.IO.Compression.BrotliStream(output, System.IO.Compression.CompressionMode.Compress))
        {
            brotli.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    private static byte[] DecompressBrotli(byte[] data)
    {
        using var input = new System.IO.MemoryStream(data);
        using var output = new System.IO.MemoryStream();
        using (var brotli = new System.IO.Compression.BrotliStream(input, System.IO.Compression.CompressionMode.Decompress))
        {
            brotli.CopyTo(output);
        }

        return output.ToArray();
    }
}
