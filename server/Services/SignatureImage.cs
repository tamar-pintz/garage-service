using System.Buffers.Binary;

namespace GarageService.Services;

// בודק שהחתימה היא PNG לפי תוכן הקובץ, ולא לפי מה שהדפדפן טוען
public static class SignatureImage
{
    private const string DataUrlPrefix = "data:image/png;base64,";
    private const int MaxBytes = 200 * 1024;
    // במסך חד ובזום גבוה הקנבס מגיע לכ-3000 פיקסלים
    private const int MaxSide = 4000;

    // כל PNG פותח בחתימת הקובץ ובבלוק IHDR באורך 13, ומסתיים בבלוק IEND
    private static ReadOnlySpan<byte> Start => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A,
        0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
    private static ReadOnlySpan<byte> End => [0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82];

    // מחזיר null אם זו לא תמונת PNG בגודל ובמידות סבירים
    public static byte[]? Parse(string? dataUrl)
    {
        if (dataUrl is null || !dataUrl.StartsWith(DataUrlPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var base64 = dataUrl.AsSpan(DataUrlPrefix.Length);
        var buffer = new byte[base64.Length / 4 * 3 + 3];
        if (!Convert.TryFromBase64Chars(base64, buffer, out var length) || length > MaxBytes)
        {
            return null;
        }

        var png = buffer[..length];
        return HasPngStructure(png) ? png : null;
    }

    private static bool HasPngStructure(ReadOnlySpan<byte> png)
    {
        if (png.Length < Start.Length + 8 + End.Length || !png.StartsWith(Start) || !png.EndsWith(End))
        {
            return false;
        }

        // הרוחב והגובה כתובים מיד אחרי הפתיחה
        var width = BinaryPrimitives.ReadUInt32BigEndian(png[Start.Length..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(png[(Start.Length + 4)..]);
        return width is > 0 and <= MaxSide && height is > 0 and <= MaxSide;
    }
}
