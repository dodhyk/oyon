using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Oyon.Application.Connections;
using Oyon.Domain.Entities;

namespace Oyon.IntegrationTests;

public sealed class ApiSecurityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _kekPath;

    public ApiSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"oyon-api-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _kekPath = Path.Combine(_tempDir, "oyon-kek.key");

        var key = new byte[32];
        RandomNumberGenerator.Fill(key);
        File.WriteAllText(_kekPath, Convert.ToBase64String(key));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CreateAndGetConnections_NeverReturnsOrLogsPassword()
    {
        const string secretPassword = "UltraSecretPassword!98765";
        var logCollector = new InMemoryLoggerProvider();
        var inMemoryRepo = new InMemoryConnectionRepository();

        await using var factory = CreateFactory(inMemoryRepo, logCollector);
        var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/connections", new
        {
            name = "Primary Postgres",
            providerType = "PostgreSQL",
            host = "db.internal",
            port = 5432,
            databaseName = "analytics",
            username = "oyon_reader",
            password = secretPassword
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createBody = await createResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretPassword, createBody);

        var listBody = await client.GetStringAsync("/api/connections");
        Assert.DoesNotContain(secretPassword, listBody);

        // Verify stored entity only has encrypted credential, not plaintext
        var stored = Assert.Single(inMemoryRepo.Items.Values);
        Assert.NotEmpty(stored.EncryptedPassword.Ciphertext);
        Assert.NotEmpty(stored.EncryptedPassword.WrappedDek);

        // Verify logs never contain the plaintext password
        Assert.DoesNotContain(logCollector.Messages, m => m.Contains(secretPassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExceptionDuringCreate_DoesNotLeakPasswordInResponseOrLogs()
    {
        const string secretPassword = "LeakCheckPassword!4321";
        var logCollector = new InMemoryLoggerProvider();
        var failingRepo = new FailingConnectionRepository();

        await using var factory = CreateFactory(failingRepo, logCollector);
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/connections", new
        {
            name = "Failing DB",
            providerType = "PostgreSQL",
            host = "db.internal",
            port = 5432,
            databaseName = "analytics",
            username = "oyon_reader",
            password = secretPassword
        });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(secretPassword, body);
        Assert.DoesNotContain(logCollector.Messages, m => m.Contains(secretPassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy_WhenKekIsMounted()
    {
        var logCollector = new InMemoryLoggerProvider();
        var inMemoryRepo = new InMemoryConnectionRepository();

        await using var factory = CreateFactory(inMemoryRepo, logCollector);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private WebApplicationFactory<Program> CreateFactory(
        IDatabaseConnectionRepository repository,
        InMemoryLoggerProvider loggerProvider)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("OYON_KEK_PATH", _kekPath);
            builder.UseSetting("OYON_KEK_VERSION", "v1");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "");

            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddProvider(loggerProvider);
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDatabaseConnectionRepository>();
                services.AddSingleton(repository);
            });
        });
    }

    private sealed class InMemoryConnectionRepository : IDatabaseConnectionRepository
    {
        public ConcurrentDictionary<Guid, DatabaseConnection> Items { get; } = new();

        public Task CreateAsync(DatabaseConnection connection, CancellationToken cancellationToken = default)
        {
            Items[connection.Id] = connection;
            return Task.CompletedTask;
        }

        public Task<DatabaseConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(id));

        public Task<IReadOnlyList<DatabaseConnection>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DatabaseConnection>>(Items.Values.ToList());

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.TryRemove(id, out _));
    }

    private sealed class FailingConnectionRepository : IDatabaseConnectionRepository
    {
        public Task CreateAsync(DatabaseConnection connection, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated database failure.");

        public Task<DatabaseConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated database failure.");

        public Task<IReadOnlyList<DatabaseConnection>> ListAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated database failure.");

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated database failure.");
    }

    private sealed class InMemoryLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new InMemoryLogger(Messages);

        public void Dispose() { }

        private sealed class InMemoryLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                messages.Enqueue(formatter(state, exception));
            }
        }
    }
}
