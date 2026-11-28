using ChilliCoreTemplate.Models.Aws;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class SnsNotificationTests
{
    [Fact]
    public void SnsNotification_EventType_UsedWhenNoNotificationType()
    {
        Assert.Equal("Bounce", new SnsNotification { EventType = "Bounce" }.GetNotificationType());
        Assert.Equal("Delivery", new SnsNotification { NotificationType = "Delivery", EventType = "Bounce" }.GetNotificationType());
    }

    [Fact]
    public void MailObject_ConfirmCallerIdentity()
    {
        Assert.True(new MailObject { CallerIdentity = "other" }.ConfirmCallerIdentity(null));
        Assert.True(new MailObject { CallerIdentity = "app-user" }.ConfirmCallerIdentity("APP-USER"));
        Assert.False(new MailObject { CallerIdentity = "other" }.ConfirmCallerIdentity("app-user"));
        Assert.True(new MailObject { Tags = new() { ["ses:caller-identity"] = ["app-user"] } }.ConfirmCallerIdentity("app-user"));
        Assert.False(new MailObject { Tags = new() { ["ses:caller-identity"] = ["other"] } }.ConfirmCallerIdentity("app-user"));
        Assert.True(new MailObject { Tags = null }.ConfirmCallerIdentity("app-user"));
    }
}
