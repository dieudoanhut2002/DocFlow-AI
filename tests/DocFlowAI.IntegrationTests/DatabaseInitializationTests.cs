using DocFlowAI.Application.Options;
using DocFlowAI.Infrastructure;
using DocFlowAI.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace DocFlowAI.IntegrationTests;

public sealed class DatabaseInitializationTests : IAsyncLifetime
{
    private readonly List<string> _disposableDatabases = [];
    private const string MasterConn = "Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True";

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var dbName in _disposableDatabases)
        {
            await DropDisposableTestDbAsync(dbName);
        }
    }

    private string NewDisposableDbName()
    {
        var name = $"DocFlowAI_Test_{Guid.NewGuid():N}";
        _disposableDatabases.Add(name);
        return name;
    }

    private static string BuildConn(string dbName) =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    private static ServiceProvider BuildProvider(string connStr, bool autoCreate = true, bool autoMigrate = true, bool seed = true)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connStr,
                ["Database:AutoCreateDatabase"] = autoCreate.ToString(),
                ["Database:AutoApplyMigrations"] = autoMigrate.ToString(),
                ["Database:SeedInitialData"] = seed.ToString(),
                ["Database:SeedDevelopmentDemoData"] = "false",
                ["Storage:Provider"] = "Local",
                ["Storage:LocalBasePath"] = Path.Combine(Path.GetTempPath(), "docflow-test-storage")
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
        services.AddLogging();
        services.AddDocFlowInfrastructure(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task ScenarioA_And_C_CreateOnlyTargetDb_And_LeaveUnrelatedDbsUntouched()
    {
        var beforeDbs = await GetAllLocalDbNamesAsync();
        var targetDb = NewDisposableDbName();

        await using var sp = BuildProvider(BuildConn(targetDb));
        var init = sp.GetRequiredService<DatabaseInitializer>();
        await init.InitializeAsync();

        var afterDbs = await GetAllLocalDbNamesAsync();
        afterDbs.Should().Contain(targetDb);
        // Every preexisting database must still exist untouched
        foreach (var existing in beforeDbs)
        {
            afterDbs.Should().Contain(existing);
        }

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
        (await db.AppDatabaseIdentities.CountAsync()).Should().Be(1);
        (await db.Permissions.CountAsync()).Should().BeGreaterThan(10);
        (await db.SubscriptionPlans.CountAsync()).Should().Be(4);
    }

    [Fact]
    public async Task ScenarioB_And_E_ExistingDocFlowDb_And_Restart_ShouldPreserveDataAndBeIdempotent()
    {
        var targetDb = NewDisposableDbName();
        await using var sp = BuildProvider(BuildConn(targetDb));
        var init = sp.GetRequiredService<DatabaseInitializer>();

        // First startup
        await init.InitializeAsync();

        int permCount1, planCount1;
        using (var s1 = sp.CreateScope())
        {
            var db = s1.ServiceProvider.GetRequiredService<DocFlowDbContext>();
            permCount1 = await db.Permissions.CountAsync();
            planCount1 = await db.SubscriptionPlans.CountAsync();
            db.SystemSettings.Add(new Domain.Entities.Supporting.SystemSetting { Key = "CUSTOM_TEST_KEY", Value = "KEEP_ME" });
            await db.SaveChangesAsync();
        }

        // Second startup (simulating app restart)
        await init.InitializeAsync();

        using (var s2 = sp.CreateScope())
        {
            var db = s2.ServiceProvider.GetRequiredService<DocFlowDbContext>();
            (await db.Permissions.CountAsync()).Should().Be(permCount1);
            (await db.SubscriptionPlans.CountAsync()).Should().Be(planCount1);
            var preserved = await db.SystemSettings.FirstOrDefaultAsync(x => x.Key == "CUSTOM_TEST_KEY");
            preserved.Should().NotBeNull();
            preserved!.Value.Should().Be("KEEP_ME");
        }
    }

    [Fact]
    public async Task ScenarioD_InvalidConnectionString_ShouldFailSafely()
    {
        await using var sp1 = BuildProvider("");
        Func<Task> actEmpty = () => sp1.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        await actEmpty.Should().ThrowAsync<InvalidOperationException>().WithMessage("*DefaultConnection*");

        await using var sp2 = BuildProvider("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True");
        Func<Task> actSystemDb = () => sp2.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        await actSystemDb.Should().ThrowAsync<InvalidOperationException>().WithMessage("*system database*");
    }

    [Fact]
    public async Task ScenarioF_UnrelatedNonEmptyDatabase_ShouldRefuseToInitialize()
    {
        var unrelatedDb = NewDisposableDbName();

        // Create an unrelated database with a custom table
        await using (var conn = new SqlConnection(MasterConn))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE [{unrelatedDb}];";
            await cmd.ExecuteNonQueryAsync();
        }
        await using (var conn = new SqlConnection(BuildConn(unrelatedDb)))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE dbo.ForeignAppData (Id INT PRIMARY KEY, Note NVARCHAR(100)); INSERT INTO dbo.ForeignAppData VALUES (1, N'Protected');";
            await cmd.ExecuteNonQueryAsync();
        }

        await using var sp = BuildProvider(BuildConn(unrelatedDb));
        var init = sp.GetRequiredService<DatabaseInitializer>();
        Func<Task> act = () => init.InitializeAsync();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*SAFETY STOP*");

        // Verify foreign table & data remain 100% untouched
        await using (var conn = new SqlConnection(BuildConn(unrelatedDb)))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Note FROM dbo.ForeignAppData WHERE Id = 1;";
            var note = (await cmd.ExecuteScalarAsync())?.ToString();
            note.Should().Be("Protected");
        }
    }

    private static async Task<List<string>> GetAllLocalDbNamesAsync()
    {
        var list = new List<string>();
        await using var conn = new SqlConnection(MasterConn);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sys.databases;";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(reader.GetString(0));
        }
        return list;
    }

    private static async Task DropDisposableTestDbAsync(string dbName)
    {
        if (!dbName.StartsWith("DocFlowAI_Test_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to drop non-test database!");
        }

        await using var conn = new SqlConnection(MasterConn);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(N'{dbName}') IS NOT NULL BEGIN ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{dbName}]; END";
        await cmd.ExecuteNonQueryAsync();
    }
}
