namespace Seamstress.Core.IO;

/// <summary>Shared header reading and format checks for the image helpers.</summary>
internal static class ImageHeader
{
    /// <summary>A megabyte of header is plenty for metadata before the image data; bounds corrupt files.</summary>
    internal const int Limit = 1 << 20;

    internal static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] Gif87 = "GIF87a"u8.ToArray();
    private static readonly byte[] Gif89 = "GIF89a"u8.ToArray();
    private static readonly byte[] Riff = "RIFF"u8.ToArray();
    private static readonly byte[] WebpMagic = "WEBP"u8.ToArray();

    /// <summary>Reads up to <see cref="Limit"/> bytes from the current position without throwing on end of stream.</summary>
    internal static ReadOnlySpan<byte> Read(Stream stream)
    {
        var buffer = new byte[Limit];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = stream.Read(buffer, length, buffer.Length - length);
            if (read <= 0)
                break;
            length += read;
        }
        return new ReadOnlySpan<byte>(buffer, 0, length);
    }

    internal static bool IsPng(ReadOnlySpan<byte> data)
        => data.Length >= 8 && data[..8].SequenceEqual(PngSignature);

    internal static bool IsGif(ReadOnlySpan<byte> data)
        => data.Length >= 6 && (data[..6].SequenceEqual(Gif87) || data[..6].SequenceEqual(Gif89));

    internal static bool IsBmp(ReadOnlySpan<byte> data)
        => data.Length >= 2 && data[0] == 'B' && data[1] == 'M';

    internal static bool IsWebp(ReadOnlySpan<byte> data)
        => data.Length >= 12 && data[..4].SequenceEqual(Riff) && data[8..12].SequenceEqual(WebpMagic);
}
