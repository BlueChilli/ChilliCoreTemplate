using ChilliCoreTemplate.Service.EmailAccount;
using Xunit;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// Triage tracks one issue per fingerprint, so a fingerprint that drifts creates duplicates and one that is too coarse
/// hides a second fault. NullReferenceExceptions are the main risk: their message never varies, so only the stack
/// separates them.
/// </summary>
public class ErrorFingerprintTests
{
    private const string Nre = "NullReferenceException: Object reference not set to an instance of an object.";

    private static string Stack(params string[] frames)
    {
        return "System.NullReferenceException: Object reference not set to an instance of an object.\r\n"
            + string.Join("\r\n", System.Array.ConvertAll(frames, f => "   at " + f));
    }

    private const string TotalFrame = @"ChilliCoreTemplate.Service.SampleService.GetTotal(Int32 sampleId) in C:\build\ChilliCoreTemplate.Service\SampleService.cs:line 120";
    private const string DetailFrame = @"ChilliCoreTemplate.Web.Controllers.SampleController.Detail(Int32 id) in C:\build\ChilliCoreTemplate.Web\Controllers\SampleController.cs:line 45";
    private const string SummaryFrame = @"ChilliCoreTemplate.Web.Controllers.ReportController.Summary(Int32 id) in C:\build\ChilliCoreTemplate.Web\Controllers\ReportController.cs:line 88";
    private const string MvcFrame = "Microsoft.AspNetCore.Mvc.Infrastructure.ActionMethodExecutor.SyncActionResultExecutor.Execute(ActionContext actionContext)";

    [Fact]
    public void Nre_SameCallChain_ShiftedLinesAndBuildPath_SameFingerprint()
    {
        var before = Stack(TotalFrame, DetailFrame, MvcFrame);
        var after = Stack(
            @"ChilliCoreTemplate.Service.SampleService.GetTotal(Int32 sampleId) in D:\agent\_work\ChilliCoreTemplate.Service\SampleService.cs:line 131",
            @"ChilliCoreTemplate.Web.Controllers.SampleController.Detail(Int32 id) in D:\agent\_work\ChilliCoreTemplate.Web\Controllers\SampleController.cs:line 47",
            MvcFrame);

        Assert.Equal(ErrorFingerprint.Compute(Nre, "An unhandled exception has occurred.", before),
                     ErrorFingerprint.Compute(Nre, "An unhandled exception has occurred.", after));
    }

    [Fact]
    public void Nre_SameThrowSite_DifferentCaller_DifferentFingerprint()
    {
        Assert.NotEqual(ErrorFingerprint.Compute(Nre, null, Stack(TotalFrame, DetailFrame, MvcFrame)),
                        ErrorFingerprint.Compute(Nre, null, Stack(TotalFrame, SummaryFrame, MvcFrame)));
    }

    [Fact]
    public void Nre_DifferentThrowSite_DifferentFingerprint()
    {
        var other = @"ChilliCoreTemplate.Service.SampleService.GetCount(Int32 sampleId) in C:\build\ChilliCoreTemplate.Service\SampleService.cs:line 140";

        Assert.NotEqual(ErrorFingerprint.Compute(Nre, null, Stack(TotalFrame, DetailFrame)),
                        ErrorFingerprint.Compute(Nre, null, Stack(other, DetailFrame)));
    }

    [Fact]
    public void Nre_ThrownInFrameworkCode_ToldApartByAppCaller()
    {
        var jtoken = "Newtonsoft.Json.Linq.JToken.op_Explicit(JToken value)";
        var import = Stack(jtoken, @"ChilliCoreTemplate.Service.ImportService.ReadRow(JObject row) in C:\build\ImportService.cs:line 10");
        var export = Stack(jtoken, @"ChilliCoreTemplate.Service.ExportService.WriteRow(JObject row) in C:\build\ExportService.cs:line 20");

        Assert.NotEqual(ErrorFingerprint.Compute(Nre, null, import), ErrorFingerprint.Compute(Nre, null, export));
        Assert.Equal("ChilliCoreTemplate.Service.ImportService.ReadRow(JObject row)", ErrorFingerprint.TopFrame(import));
    }

    [Fact]
    public void AsyncStateMachineRenumbering_SameFingerprint()
    {
        var before = Stack("ChilliCoreTemplate.Service.SampleService.<SaveAsync>d__41.MoveNext()", DetailFrame);
        var after = Stack("ChilliCoreTemplate.Service.SampleService.<SaveAsync>d__44.MoveNext()", DetailFrame);

        Assert.Equal(ErrorFingerprint.Compute(Nre, null, before), ErrorFingerprint.Compute(Nre, null, after));
    }

    [Fact]
    public void DifferentExceptionType_SameStack_DifferentFingerprint()
    {
        var stack = Stack(TotalFrame, DetailFrame);

        Assert.NotEqual(ErrorFingerprint.Compute(Nre, null, stack),
                        ErrorFingerprint.Compute("InvalidOperationException: Sequence contains no elements", null, stack));
    }

    [Fact]
    public void NoException_VariableValuesInMessage_SameFingerprint()
    {
        Assert.Equal(ErrorFingerprint.Compute(null, "User 1234 not found for bob@example.com (3f2504e0-4f89-11d3-9a0c-0305e82c3301)", null),
                     ErrorFingerprint.Compute(null, "User 99 not found for jane@example.org (6ba7b810-9dad-11d1-80b4-00c04fd430c8)", null));
    }

    [Fact]
    public void NoException_DifferentMessage_DifferentFingerprint()
    {
        Assert.NotEqual(ErrorFingerprint.Compute(null, "User 1234 not found", null),
                        ErrorFingerprint.Compute(null, "Company 1234 not found", null));
    }

    [Fact]
    public void UnthrownException_NoStack_FingerprintsOnNormalisedMessage()
    {
        Assert.Equal(ErrorFingerprint.Compute("Exception: Sync failed for 'Acme Pty Ltd'", null, "System.Exception: Sync failed for 'Acme Pty Ltd'"),
                     ErrorFingerprint.Compute("Exception: Sync failed for 'Smith & Co'", null, "System.Exception: Sync failed for 'Smith & Co'"));
        Assert.NotEqual(ErrorFingerprint.Compute("Exception: Sync failed for 'Acme Pty Ltd'", null, "System.Exception: Sync failed for 'Acme Pty Ltd'"),
                        ErrorFingerprint.Compute("Exception: Import failed for 'Acme Pty Ltd'", null, "System.Exception: Import failed for 'Acme Pty Ltd'"));
    }

    [Fact]
    public void Fingerprint_IsTwelveLowercaseHex()
    {
        Assert.Matches("^[0-9a-f]{12}$", ErrorFingerprint.Compute(Nre, null, Stack(TotalFrame)));
    }

    [Fact]
    public void ExceptionType_ParsedFromEnricherFormat()
    {
        Assert.Equal("NullReferenceException", ErrorFingerprint.ExceptionType(Nre));
        Assert.Null(ErrorFingerprint.ExceptionType("no type here"));
        Assert.Null(ErrorFingerprint.ExceptionType(null));
    }
}
