using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Soc.Api.Diagnostics;
using Soc.Business.Services;

namespace Soc.Tests;

public sealed class ApiDiagnosticPrivacyTests
{
    [Theory]
    [InlineData(false, 200)]
    [InlineData(true, 503)]
    public async Task DiagnosticsDoNotIncludeSyntheticCredentialsOrRequestData(bool fail, int expectedStatus)
    {
        const string marker = "US41-SYNTHETIC-SENSITIVE-VALUE";
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/test";
        context.Request.QueryString = QueryString.Create("example", marker);
        context.Request.Headers.Authorization = $"Bearer {marker}";
        await using var requestBody = new MemoryStream(Encoding.UTF8.GetBytes(marker));
        await using var responseBody = new MemoryStream();
        context.Request.Body = requestBody;
        context.Response.Body = responseBody;

        var entries = new ApiErrorLog();
        var logger = new RecordingLogger();
        var middleware = new ApiErrorMiddleware(
            _ => fail ? Task.FromException(new SocException(503, marker)) : Task.CompletedTask,
            logger, entries);

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.DoesNotContain(marker, Encoding.UTF8.GetString(responseBody.ToArray()));
        Assert.DoesNotContain(marker, JsonSerializer.Serialize(entries.Recent()));
        Assert.All(logger.Messages, message => Assert.DoesNotContain(marker, message));
        if (fail)
        {
            Assert.Equal(context.TraceIdentifier, Assert.Single(entries.Recent()).TraceId);
            Assert.NotEmpty(logger.Messages);
        }
    }

    private sealed class RecordingLogger : ILogger<ApiErrorMiddleware>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (exception is not null)
            {
                Messages.Add(exception.ToString());
            }
        }
    }
}
