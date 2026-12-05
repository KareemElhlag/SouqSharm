namespace SouqSharm.SharedServices.Storage.Application.Domain;

/// <summary>An allowed image type, recognised from the first bytes of the file (the name and the header are not trusted).</summary>
public sealed record ImageType(string ContentType, string Extension)
{
    public static readonly ImageType Jpeg = new("image/jpeg", ".jpg");
    public static readonly ImageType Png = new("image/png", ".png");
    public static readonly ImageType Webp = new("image/webp", ".webp");

    public static IReadOnlyList<ImageType> All { get; } = [Jpeg, Png, Webp];

    /// <summary>Bytes needed to recognise every type.</summary>
    public const int HeaderLength = 12;

    public static ImageType? Detect(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return Jpeg;
        }

        if (header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return Png;
        }

        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
        {
            return Webp;
        }

        return null;
    }

    /// <summary>For content served back from the storage (by extension of a key the service generated itself).</summary>
    public static string ContentTypeOf(string key) =>
        All.FirstOrDefault(t => key.EndsWith(t.Extension, StringComparison.Ordinal))?.ContentType ?? "application/octet-stream";
}
