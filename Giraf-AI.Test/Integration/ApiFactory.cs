using Giraf_AI.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;



namespace Giraf_AI.Test.Integration;

// Starts the real API in memory, backed by a throwaway Postgres container.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // A fresh Postgres in Docker, created for the test run and deleted afterward.
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:18").Build();

    // Runs before Program.cs builds the app.
    // Replaces "defaultConnection" so the app talks to the container, never a real database.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _db.GetConnectionString());
    }

    // xUnit calls this before the first test in the class: start the container.
    public Task InitializeAsync() => _db.StartAsync();

    // xUnit calls this after the last test in the class: stop and delete the container.
    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    // Gives the test a DbContext against the container, so it can insert its own data.
    public async Task<T> ArrangeAsync<T>(Func<AppDbContext, Task<T>> arrange)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await arrange(db);
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.ExecuteSqlRawAsync("""
                                             TRUNCATE TABLE
                                                 public.imggen_queue,
                                                 public.tts_queue;
                                             """);
    }
}