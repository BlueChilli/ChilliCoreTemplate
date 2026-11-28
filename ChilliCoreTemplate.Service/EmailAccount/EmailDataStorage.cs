using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Core.Extensions;
using System.IO;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.EmailAccount;

/// <summary>
/// Reads and writes the EmailData (.dat) file the async email queue saves for each queued email.
/// Files are written as GZip-compressed JSON. Files written by earlier versions of the queue are MessagePack
/// (<c>ToByteArray</c>), so reading falls back to that format when the file doesn't start with the GZip header.
/// </summary>
public static class EmailDataStorage
{
    public static Stream Write(EmailData data) => StreamExtensions.JsonCompressToStream(data);

    public static EmailData Read(Stream stream)
    {
        using (stream)
        {
            var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return Parse(buffer);
        }
    }

    public static async Task<EmailData> ReadAsync(Stream stream)
    {
        using (stream)
        {
            var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            return Parse(buffer);
        }
    }

    private static EmailData Parse(MemoryStream buffer)
    {
        using (buffer)
        {
            buffer.Position = 0;
            if (IsGZip(buffer)) return buffer.JsonDecompressToObject<EmailData>();

            return buffer.DeserializeTo<EmailData>();
        }
    }

    private static bool IsGZip(MemoryStream buffer)
    {
        var bytes = buffer.GetBuffer();
        return buffer.Length >= 2 && bytes[0] == 0x1F && bytes[1] == 0x8B;
    }
}
