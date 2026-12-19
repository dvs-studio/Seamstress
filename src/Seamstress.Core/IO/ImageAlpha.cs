using System.Buffers.Binary;
using System.Text;

namespace Seamstress.Core.IO;

/// <summary>
/// Reads whether an image file carries transparency from its header, without decoding the picture. Covers the
/// formats the texture picker accepts. JPEG has no alpha channel; unreadable or unknown files report false.
/// </summary>
public static class ImageAlpha
{
    public static bool HasAlpha(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        try
        {
            using var stream = File.OpenRead(path);
            return HasAlpha(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static bool HasAlpha(Stream stream)
    {
        var data = ImageHeader.Read(stream);
        return data.Length >= 26 && ImageHeader.IsPng(data) ? Png(data)
            : data.Length >= 30 && ImageHeader.IsWebp(data) ? Webp(data)
            : data.Length >= 30 && ImageHeader.IsBmp(data) ? Bmp(data)
            : false;
    }

    private static bool Png(ReadOnlySpan<byte> data)
    {
        if (data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R')
            return false;
        // IHDR: width (4), height (4), bit depth (1), colour type (1).
        byte colorType = data[25];
        if (colorType is 4 or 6)
            return true;

        // Palette, grayscale and truecolour images can still declare one transparent colour in a tRNS chunk.
        int offset = 8;
        while (offset + 12 <= data.Length)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
            if (length > int.MaxValue || offset + 12 + (int)length > data.Length)
                return false;
            string type = Encoding.ASCII.GetString(data.Slice(offset + 4, 4));
            if (type == "tRNS")
                return true;
            if (type == "IDAT")
                return false;
            offset += 12 + (int)length;
        }
        return false;
    }

    private static bool Webp(ReadOnlySpan<byte> data)
    {
        int offset = 12;
        while (offset + 8 <= data.Length)
        {
            string chunk = Encoding.ASCII.GetString(data.Slice(offset, 4));
            int size = BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 4)..]);
            int start = offset + 8;
            if (size < 0 || (long)start + size > data.Length)
                return false;
            var payload = data.Slice(start, size);
            switch (chunk)
            {
                case "VP8X" when payload.Length >= 10:
                    // Bit 4 of the feature flags marks an alpha channel.
                    return (payload[0] & 0x10) != 0;
                case "ALPH":
                    return true;
                case "VP8L" when payload.Length >= 5:
                    if (payload[0] != 0x2F)
                        return false;
                    // Bits 0-13 width, 14-27 height, bit 28 records whether alpha is used.
                    uint bits = BinaryPrimitives.ReadUInt32LittleEndian(payload[1..]);
                    return ((bits >> 28) & 1) != 0;
            }
            // Animated and metadata chunks may sit before the image chunks.
            offset = start + size + (size & 1);
        }
        return false;
    }

    private static bool Bmp(ReadOnlySpan<byte> data)
    {
        // biBitCount sits at offset 28 in a BITMAPINFOHEADER. 32-bit bitmaps may carry alpha.
        ushort bits = BinaryPrimitives.ReadUInt16LittleEndian(data[28..]);
        return bits >= 32;
    }
}
