using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;

namespace WinPersonalization.Customization;

/// <summary>
/// Zero-dependency, low-RAM streaming 24-bit RGB PNG encoder using parallel band synthesis,
/// PNG Sub scanline filtering, and System.IO.Compression.ZLibStream.
/// </summary>
public static class Png24Encoder
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static bool HasValidPngResolution(string path, int minWidth, int minHeight)
    {
        if (!File.Exists(path)) return false;
        try
        {
            Span<byte> header = stackalloc byte[24];
            using var fs = File.OpenRead(path);
            if (fs.Read(header) < 24) return false;
            if (!header[..8].SequenceEqual(PngSignature)) return false;
            if (header[12] != (byte)'I' || header[13] != (byte)'H' || header[14] != (byte)'D' || header[15] != (byte)'R')
            {
                return false;
            }

            var w = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
            var h = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
            return w >= minWidth && h >= minHeight;
        }
        catch
        {
            return false;
        }
    }

    public static void WriteRgb24Png(
        string outputPath,
        int width,
        int height,
        Func<int, int, int, int, (byte R, byte G, byte B)> pixelSampler,
        CompressionLevel compressionLevel = CompressionLevel.Fastest)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
        ArgumentNullException.ThrowIfNull(pixelSampler);

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmpPath = outputPath + ".tmp";
        var rowStride = 1 + (width * 3);
        const int bandRows = 32;
        var bandBuffer = ArrayPool<byte>.Shared.Rent(rowStride * bandRows);

        try
        {
            using (var compressedStream = new MemoryStream(capacity: 262_144))
            {
                using (var zlib = new ZLibStream(compressedStream, compressionLevel, leaveOpen: true))
                {
                    for (var bandStart = 0; bandStart < height; bandStart += bandRows)
                    {
                        var rowsInBand = Math.Min(bandRows, height - bandStart);
                        Parallel.For(0, rowsInBand, localY =>
                        {
                            var y = bandStart + localY;
                            var offset = localY * rowStride;
                            bandBuffer[offset] = 1; // PNG Filter Type 1: Sub (dramatically improves gradient compression)

                            byte prevR = 0;
                            byte prevG = 0;
                            byte prevB = 0;
                            var p = offset + 1;
                            for (var x = 0; x < width; x++)
                            {
                                var (r, g, b) = pixelSampler(x, y, width, height);
                                bandBuffer[p++] = unchecked((byte)(r - prevR));
                                bandBuffer[p++] = unchecked((byte)(g - prevG));
                                bandBuffer[p++] = unchecked((byte)(b - prevB));
                                prevR = r;
                                prevG = g;
                                prevB = b;
                            }
                        });

                        zlib.Write(bandBuffer, 0, rowsInBand * rowStride);
                    }
                }

                using var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 65_536);
                fs.Write(PngSignature, 0, PngSignature.Length);

                Span<byte> ihdr = stackalloc byte[13];
                BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(0, 4), width);
                BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(4, 4), height);
                ihdr[8] = 8;  // 8 bits per channel
                ihdr[9] = 2;  // RGB Truecolor
                ihdr[10] = 0; // Deflate
                ihdr[11] = 0; // Adaptive filtering
                ihdr[12] = 0; // No interlace
                WriteChunk(fs, "IHDR"u8, ihdr);

                var idatBytes = compressedStream.GetBuffer().AsSpan(0, (int)compressedStream.Length);
                WriteChunk(fs, "IDAT"u8, idatBytes);
                WriteChunk(fs, "IEND"u8, ReadOnlySpan<byte>.Empty);
            }

            File.Move(tmpPath, outputPath, overwrite: true);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bandBuffer);
            if (File.Exists(tmpPath))
            {
                try { File.Delete(tmpPath); } catch { }
            }
        }
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type4, ReadOnlySpan<byte> payload)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, payload.Length);
        stream.Write(lenBuf);
        stream.Write(type4);
        if (!payload.IsEmpty)
        {
            stream.Write(payload);
        }

        var crc = UpdateCrc(0xFFFF_FFFFu, type4);
        crc = UpdateCrc(crc, payload) ^ 0xFFFF_FFFFu;
        Span<byte> crcBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        stream.Write(crcBuf);
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB8_8320u ^ (c >> 1) : c >> 1;
            }
            table[n] = c;
        }
        return table;
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        for (var i = 0; i < data.Length; i++)
        {
            crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        }
        return crc;
    }
}
