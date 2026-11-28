using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Models;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Distributed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.Api.Slack;

public class SlackApiService : IService
{
    readonly DataContext Context;
    readonly ProjectSettings _config;
    private readonly IWebHostEnvironment _environment;

    public SlackApiService(DataContext context, ProjectSettings config, IWebHostEnvironment environment) 
    {
        Context = context;
        _config = config;
        _environment = environment;
    }

    public async Task ChannelPost_Task(ITaskExecutionInfo executionInfo)
    {
        if (_config.SlackSettings.Enabled)
        {
            if (executionInfo != null)
            {
                executionInfo.SendAliveSignal();
                if (executionInfo.IsCancellationRequested)
                    return;
            }

            var dateToCheckFrom = DateTime.UtcNow.AddDays(-1);
            var loginsIn24Hours = Context.Users.Count(x => x.LastLoginDate >= dateToCheckFrom);
            var accountsIn24Hours = Context.Users.Count(x => x.CreatedDate >= dateToCheckFrom);
            var companyAccountsIn24Hours = Context.Users.Count(x => x.CreatedDate >= dateToCheckFrom && x.UserRoles.Any(r => r.CompanyId != null));

            await ChannelPostAsync(SlackChannelType.Default,
                $"\n" +
                $"*Daily Updates* \n" +
                $"> {loginsIn24Hours} logins.\n" +
                $"> {accountsIn24Hours} total account registrations.\n" +
                $"> {companyAccountsIn24Hours} company account registrations.\n");
        }
    }

    public async Task ChannelPostAsync(string text)
    {
        await ChannelPostAsync(SlackChannelType.Default, text);
    }

    public async Task ChannelPostAsync(SlackChannelType channel, string text)
    {
        await ChannelPostAsync(channel, null, text);
    }

    /// <summary>
    /// Posts to the channel and mentions the webhook's configured Members whose importance is at or below <paramref name="importance"/>.
    /// </summary>
    public async Task ChannelPostAsync(SlackChannelType channel, SlackMessageImportance? importance, string text)
    {
        try
        {
            if (_config.SlackSettings.Enabled)
            {
                var message = CreateMessage(channel, importance, text);
                using var client = new HttpClient();
                var response = await client.SendAsync(message);
                response.EnsureSuccessStatusCode();
            }
        }
        catch (Exception ex)
        {
            ex.LogException();
        }
    }

    public void ChannelPost(SlackChannelType channel, string text)
    {
        try
        {
            if (_config.SlackSettings.Enabled)
            {
                var message = CreateMessage(channel, null, text);
                using var client = new HttpClient();
                var response = client.Send(message);
                response.EnsureSuccessStatusCode();
            }
        }
        catch (Exception ex)
        {
            ex.LogException();
        }
    }

    private HttpRequestMessage CreateMessage(SlackChannelType channel, SlackMessageImportance? importance, string text)
    {
        var hook = GetChannel(channel);
        var message = new SlackMessage { Text = text };
        if (!_environment.IsProduction()) //Add environment name to the message
        {
            message.Text += $"\n_({_environment.EnvironmentName})_";
        }
        if (importance.HasValue)
        {
            message.Text += MentionMembers(hook, importance.Value);
        }
        var content = new StringContent(JsonConvert.SerializeObject(message), Encoding.UTF8, "application/json");
        return new HttpRequestMessage(HttpMethod.Post, hook.Url) { Content = content };
    }

    private static string MentionMembers(SlackWebhookConfigurationElement hook, SlackMessageImportance importance)
    {
        var mentions = (hook.Members ?? []).Where(x => x.Value <= importance).Select(x => $"<@{x.Key}>").ToList();
        if (mentions.Count == 0) return String.Empty;

        return "\n" + String.Join(" ", mentions);
    }

    private SlackWebhookConfigurationElement GetChannel(SlackChannelType channel) => _config.SlackSettings.Webhooks.Where(x => x.Type == channel).First();
}

public static class SlackBuilder
{
    /// <summary>
    /// Renders the public properties of <typeparamref name="T"/> as a padded table in a Slack code block.
    /// </summary>
    public static string BuildTable<T>(IEnumerable<T> items, string emoji = ":page_with_curl:") where T : class
    {
        if (items == null || !items.Any())
            return "No data available.";

        PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        if (properties.Length == 0)
            return "Class has no public properties to display.";

        string[] headers = properties.Select(p => p.Name).ToArray();

        List<string[]> rows = items
            .Where(item => item != null)
            .Select(item => properties.Select(p => p.GetValue(item)?.ToString() ?? "").ToArray())
            .ToList();

        if (!rows.Any())
            return "No valid data rows found.";

        int[] colWidths = headers.Select((h, i) =>
            Math.Max(h.Length, rows.Max(row => row[i].Length))
        ).ToArray();

        var sb = new StringBuilder(emoji);

        sb.AppendLine("```");

        AppendRow(sb, headers, colWidths);

        string[] separators = colWidths.Select(w => new string('-', w)).ToArray();
        AppendRow(sb, separators, colWidths);

        foreach (var row in rows)
        {
            AppendRow(sb, row, colWidths);
        }

        sb.Append("```");

        return sb.ToString();
    }

    private static void AppendRow(StringBuilder sb, string[] cells, int[] widths)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            sb.Append(cells[i].PadRight(widths[i]));
            if (i < cells.Length - 1)
                sb.Append(" | ");
        }
        sb.AppendLine();
    }
}

public class SlackMessage
{
    [JsonProperty("text")]
    public string Text { get; set; }
}
