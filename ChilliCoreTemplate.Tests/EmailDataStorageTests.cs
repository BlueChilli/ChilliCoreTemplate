using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliSource.Core.Extensions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class EmailDataStorageTests
{
    private static EmailData Sample() => new EmailData.Builder()
        .From("from@example.com", "From Name")
        .To("to@example.com")
        .Subject("Subject")
        .ReplyTo(new EmailData_Address("reply@example.com", "Reply Name"))
        .Cc(["cc@example.com"])
        .Bcc([new EmailData_Address("bcc@example.com")])
        .Attachment(new EmailAttachment("file.pdf", "Emails/Data/file.pdf"))
        .Html("<p>Hello</p>")
        .Build();

    private static void AssertSame(EmailData expected, EmailData actual)
    {
        Assert.Equal(expected.To, actual.To);
        Assert.Equal(expected.From.Address, actual.From.Address);
        Assert.Equal(expected.From.DisplayName, actual.From.DisplayName);
        Assert.Equal(expected.Subject, actual.Subject);
        Assert.Equal(expected.MessageHtml, actual.MessageHtml);
        Assert.Equal(expected.ReplyTo.Address, actual.ReplyTo.Address);
        Assert.Equal(expected.Cc, actual.Cc);
        Assert.Equal(expected.Bcc.Single().Address, actual.Bcc.Single().Address);
        Assert.Equal(expected.Attachments.Single().FileName, actual.Attachments.Single().FileName);
    }

    [Fact]
    public async Task ReadAsync_ReadsWhatWriteWrites()
    {
        var data = Sample();

        var read = await EmailDataStorage.ReadAsync(EmailDataStorage.Write(data));

        AssertSame(data, read);
    }

    [Fact]
    public void Read_ReadsLegacyMessagePackFiles()
    {
        var data = Sample();

        var read = EmailDataStorage.Read(new MemoryStream(data.ToByteArray()));

        AssertSame(data, read);
    }
}
