using System.Buffers.Binary;
using System.IO.Compression;

namespace StardewGallery;

internal static class ManagedPngEncoder
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    internal static byte[] EncodeRgba(ReadOnlySpan<byte> rgbaPixels, int width, int height)
    {
        Validate(rgbaPixels, width, height);
        using MemoryStream png = new();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 6;
        WriteChunk(png, "IHDR"u8, header);
        using MemoryStream compressed = new();
        using (ZLibStream zlib = new(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            int stride = width * 4;
            for (int y = 0; y < height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(rgbaPixels.Slice(y * stride, stride));
            }
        }
        WriteChunk(png, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(png, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return png.ToArray();
    }

    internal static byte[] ResizeRgba(ReadOnlySpan<byte> sourceRgba, int srcWidth, int srcHeight,
        int maxWidth, int maxHeight, out int dstWidth, out int dstHeight)
    {
        Validate(sourceRgba, srcWidth, srcHeight);
        if (maxWidth <= 0 || maxHeight <= 0)
            throw new ArgumentException("Thumbnail bounds must be positive.");
        (dstWidth, dstHeight) = PhotoImageLayout.Fit(srcWidth, srcHeight, maxWidth, maxHeight);
        byte[] result = new byte[checked(dstWidth * dstHeight * 4)];
        for (int y = 0; y < dstHeight; y++)
        {
            int row = (int)((long)y * srcHeight / dstHeight) * srcWidth;
            for (int x = 0; x < dstWidth; x++)
            {
                int source = row + (int)((long)x * srcWidth / dstWidth);
                sourceRgba.Slice(source * 4, 4).CopyTo(result.AsSpan((y * dstWidth + x) * 4));
            }
        }
        return result;
    }

    private static void Validate(ReadOnlySpan<byte> rgba, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > int.MaxValue / 4 || width * height * 4 != rgba.Length)
            throw new ArgumentException("Invalid RGBA image dimensions or buffer length.");
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        stream.Write(word);
        stream.Write(type);
        stream.Write(data);
        uint crc = uint.MaxValue;
        foreach (byte value in type) crc = CrcTable[(crc ^ value) & 255] ^ (crc >> 8);
        foreach (byte value in data) crc = CrcTable[(crc ^ value) & 255] ^ (crc >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        stream.Write(word);
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
            table[i] = crc;
        }
        return table;
    }
}
