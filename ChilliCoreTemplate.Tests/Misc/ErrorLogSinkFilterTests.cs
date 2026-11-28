using ChilliCoreTemplate.Web.Serilog;
using Serilog.Events;
using Serilog.Parsing;
using System;
using System.Collections.Generic;
using Xunit;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// The ErrorLogs table is fed through SerilogConfiguration.IsPersistedEvent. Getting it wrong either floods the
/// table with EF Core chatter or silently stops persisting the application's own events, so the rules are pinned here.
/// </summary>
public class ErrorLogSinkFilterTests
{
    private static LogEvent Event(LogEventLevel level, string sourceContext)
    {
        var properties = new List<LogEventProperty>();
        if (sourceContext != null)
        {
            properties.Add(new LogEventProperty("SourceContext", new ScalarValue(sourceContext)));
        }

        return new LogEvent(DateTimeOffset.UtcNow, level, null,
            new MessageTemplate("test", new List<MessageTemplateToken>()), properties);
    }

    [Theory]
    //Errors are persisted whoever raised them - this is what the error list and the alert emails read.
    [InlineData(LogEventLevel.Error, "Microsoft.EntityFrameworkCore.Database.Command")]
    [InlineData(LogEventLevel.Fatal, "Microsoft.AspNetCore.Hosting.Diagnostics")]
    [InlineData(LogEventLevel.Error, null)]
    //Below Error, the application's own events are kept. Direct Serilog Log.* calls carry no SourceContext.
    [InlineData(LogEventLevel.Information, null)]
    [InlineData(LogEventLevel.Information, "ChilliCoreTemplate.Web.Controllers.EntryController")]
    [InlineData(LogEventLevel.Warning, "ChilliCoreTemplate.Service.EmailAccount.AccountService")]
    public void Persisted(LogEventLevel level, string sourceContext)
    {
        Assert.True(SerilogConfiguration.IsPersistedEvent(Event(level, sourceContext)));
    }

    [Theory]
    //Framework and third-party chatter below Error stays out of the table.
    [InlineData(LogEventLevel.Information, "Microsoft.EntityFrameworkCore.Database.Command")]
    [InlineData(LogEventLevel.Warning, "Microsoft.AspNetCore.Mvc.ViewFeatures")]
    [InlineData(LogEventLevel.Information, "System.Net.Http.HttpClient")]
    [InlineData(LogEventLevel.Debug, "ChilliSource.Cloud.Core.Distributed.TaskManager")]
    public void NotPersisted(LogEventLevel level, string sourceContext)
    {
        Assert.False(SerilogConfiguration.IsPersistedEvent(Event(level, sourceContext)));
    }
}
