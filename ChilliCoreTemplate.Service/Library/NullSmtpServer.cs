using System;
using System.Buffers;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmtpServer;
using SmtpServer.Mail;
using SmtpServer.Protocol;
using SmtpServer.Storage;
using ServiceProvider = SmtpServer.ComponentModel.ServiceProvider;

namespace ChilliCoreTemplate.Service;

/// <summary>
/// Starts a local SMTP server on port 2525 when MailSettings.Quarantine.Enabled is true.
/// Quarantined emails are sent here instead of the real mail server: every message is discarded and answered OK.
/// After returning OK, marks the matching email as delivered after 2 seconds.
/// </summary>
public class NullSmtpServer : BackgroundService
{
    public const string Host = "localhost";
    public const int Port = 2525;

    private readonly IServiceProvider _provider;
    private readonly ILogger<NullSmtpServer> _logger;
    private SmtpServer.SmtpServer _server;

    public NullSmtpServer(IServiceProvider provider, ILogger<NullSmtpServer> logger)
    {
        _provider = provider;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken cancellationToken)
    {
        using var scope = _provider.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ProjectSettings>();

        if (!settings.MailSettings.Quarantine.Enabled)
        {
            _logger.LogInformation("Mail quarantine disabled; local SMTP server not started.");
            return Task.CompletedTask;
        }

        var options = new SmtpServerOptionsBuilder()
            .ServerName(Host)
            .Endpoint(builder => builder.Port(Port))
            .Build();

        var serviceProvider = new ServiceProvider();
        serviceProvider.Add(new NullMessageStore(_logger, _provider));

        _server = new SmtpServer.SmtpServer(options, serviceProvider);

        _logger.LogInformation("Starting local SMTP quarantine server on port {Port}.", Port);
        return _server.StartAsync(cancellationToken);
    }

    private sealed class NullMessageStore : MessageStore
    {
        private readonly ILogger _logger;
        private readonly IServiceProvider _rootProvider;

        public NullMessageStore(ILogger logger, IServiceProvider rootProvider)
        {
            _logger = logger;
            _rootProvider = rootProvider;
        }

        private static string MailboxToString(IMailbox mb) => $"{mb?.User}@{mb?.Host}";

        public override Task<SmtpResponse> SaveAsync(ISessionContext context, IMessageTransaction transaction, ReadOnlySequence<byte> buffer, CancellationToken cancellationToken)
        {
            var messageId = $"NULL{Guid.NewGuid()}";
            try
            {
                var from = transaction.From != null ? MailboxToString(transaction.From) : "(none)";
                var to = transaction.To?.Select(MailboxToString).ToArray() ?? Array.Empty<string>();
                _logger.LogInformation("Quarantine SMTP received message From={From} To={To}. Discarded. MessageId={MessageId}", from, string.Join(';', to), messageId);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error logging quarantined SMTP message.");
            }

            // Fire-and-forget delayed delivery marking, once the sender has saved the MessageId
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None);

                    using var scope = _rootProvider.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<DataContext>();

                    var hash = CommonLibrary.CalculateHash(messageId);
                    var email = await db.Emails.Where(x => x.MessageIdHash == hash && x.MessageId == messageId).FirstOrDefaultAsync();
                    if (email != null && !email.IsDelivered)
                    {
                        email.IsDelivered = true;
                        await db.SaveChangesAsync();
                        _logger.LogDebug("Marked quarantined email (MessageId={MessageId}) as delivered.", messageId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to mark quarantined email delivered (MessageId={MessageId}).", messageId);
                }
            }, cancellationToken);

            return Task.FromResult(new SmtpResponse(SmtpReplyCode.Ok, $"Ok {messageId}"));
        }
    }
}
