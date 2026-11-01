using System.Collections.Concurrent;
using HotelRental.Application.Abstractions;
using HotelRental.Contracts.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HotelRental.IntegrationTests.Infrastructure;

public sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailSendResult> _scriptedResults = new();

    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public int MaximumRetryCount => 3;

    public string? ReplyToEmail => "accounts@hotel.test";

    public void FailNext(int times, string code, bool transient)
    {
        for (var index = 0; index < times; index++)
        {
            _scriptedResults.Enqueue(EmailSendResult.Failure(code, $"Simulated {code}", transient));
        }
    }

    public void Reset()
    {
        _scriptedResults.Clear();
        Sent.Clear();
    }

    public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (_scriptedResults.TryDequeue(out var scripted))
        {
            return Task.FromResult(scripted);
        }

        Sent.Enqueue(message);
        return Task.FromResult(EmailSendResult.Success($"<{Guid.NewGuid():N}@hotel.test>"));
    }

    public Task<EmailSendResult> TestConnectionAsync(CancellationToken cancellationToken) => Task.FromResult(EmailSendResult.Success(null));

    public EmailSettingsResponse DescribeSettings(long maxAttachmentBytes) =>
        new("Fake", "smtp.gmail.com", 587, true, "accounts@hotel.test", true, "accounts@hotel.test", "Hotel Accounts", ReplyToEmail, 30,
            MaximumRetryCount, maxAttachmentBytes, null);
}

public sealed class EmailApiFactory : ApiFactory
{
    public FakeEmailSender EmailSender { get; } = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(EmailSender);
    }
}
