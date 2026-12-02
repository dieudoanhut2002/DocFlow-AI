using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace DocFlowAI.EndToEndTests;

public sealed class DocFlowWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbName = $"DocFlowAI_Test_{Guid.NewGuid():N}";
    private readonly string _storageDir = Path.Combine(Path.GetTempPath(), $"docflow-e2e-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Server=(localdb)\\MSSQLLocalDB;Database={_dbName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True",
                ["Database:AutoCreateDatabase"] = "true",
                ["Database:AutoApplyMigrations"] = "true",
                ["Database:SeedInitialData"] = "true",
                ["Database:SeedDevelopmentDemoData"] = "false",
                ["Storage:Provider"] = "Local",
                ["Storage:LocalBasePath"] = _storageDir,
                ["Worker:RunEmbeddedInDevelopment"] = "false",
                ["Jwt:SigningKey"] = "DocFlowAI-E2E-Test-Signing-Key-32Bytes-Minimum!"
            });
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(_storageDir)) Directory.Delete(_storageDir, true);

        await using var conn = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True");
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(N'{_dbName}') IS NOT NULL BEGIN ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_dbName}]; END";
        await cmd.ExecuteNonQueryAsync();
    }
}

public sealed class EndToEndWorkflowAndSecurityTests(DocFlowWebAppFactory factory) : IClassFixture<DocFlowWebAppFactory>
{
    [Fact]
    public async Task SecurityAndFullApiWorkflow_ShouldEnforceAuthTenantIsolationAndProcessInvoices()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // 1. Security Headers & Unauthenticated Protection
        var healthResp = await client.GetAsync("/health");
        healthResp.StatusCode.Should().Be(HttpStatusCode.OK);
        healthResp.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");

        var unauthApi = await client.GetAsync("/api/v1/documents");
        unauthApi.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2. Register Tenant A and Tenant B via API
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var emailA = $"e2e-a-{suffix}@docflow.vn";
        var emailB = $"e2e-b-{suffix}@docflow.vn";

        var regAResp = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            FullName = "E2E Owner A",
            Email = emailA,
            Password = "Password@2026!",
            CompanyName = "E2E Company A",
            TaxCode = "0101245486"
        });
        regAResp.StatusCode.Should().Be(HttpStatusCode.OK, await regAResp.Content.ReadAsStringAsync());

        var regBResp = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            FullName = "E2E Owner B",
            Email = emailB,
            Password = "Password@2026!",
            CompanyName = "E2E Company B",
            TaxCode = "0300588569"
        });
        regBResp.StatusCode.Should().Be(HttpStatusCode.OK, await regBResp.Content.ReadAsStringAsync());

        // 3. Login via JWT API for Tenant A & Tenant B
        var tokenA = await LoginJwtAsync(client, emailA, "Password@2026!");
        var tokenB = await LoginJwtAsync(client, emailB, "Password@2026!");

        // 4. Fetch document types and reject spoofed EXE/invalid file upload
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        var typesResp = await client.GetAsync("/api/v1/documents/types");
        typesResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var docTypeId = (await typesResp.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("id").GetGuid();

        var spoofContent = new MultipartFormDataContent();
        spoofContent.Add(new ByteArrayContent("MZ_FAKE_EXE"u8.ToArray()), "file", "malicious.pdf");
        spoofContent.Add(new StringContent(docTypeId.ToString()), "documentTypeId");
        var spoofUpload = await client.PostAsync("/api/v1/documents/upload", spoofContent);
        spoofUpload.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 4b. Upload valid XML invoice via API
        const string validXml = "<HDon><DLHDon><TTChung><SHDon>E2E-01</SHDon></TTChung><NDHDon><NBan><Ten>E2E Supplier</Ten><MST>0101245486</MST></NBan><TToan><TgTTTBSo>110000</TgTTTBSo></TToan></NDHDon></DLHDon></HDon>";
        var validContent = new MultipartFormDataContent();
        var xmlByteContent = new ByteArrayContent(Encoding.UTF8.GetBytes(validXml));
        xmlByteContent.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        validContent.Add(xmlByteContent, "file", "invoice.xml");
        validContent.Add(new StringContent(docTypeId.ToString()), "documentTypeId");
        var validUpload = await client.PostAsync("/api/v1/documents/upload", validContent);
        validUpload.StatusCode.Should().Be(HttpStatusCode.Created);

        // 5. Create Supplier & PO for Tenant A
        var supResp = await client.PostAsJsonAsync("/api/v1/suppliers", new
        {
            Code = "E2E-SUP", Name = "E2E Supplier", TaxCode = "0101245486",
            CountryCode = "VN", Currency = "VND", Status = 1
        });
        supResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var supId = (await supResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var poResp = await client.PostAsJsonAsync("/api/v1/purchase-orders", new
        {
            PoNumber = "PO-E2E-01",
            SupplierId = supId,
            OrderDate = "2026-12-01",
            Currency = "VND",
            Items = new[] { new { ItemCode = "A1", Description = "Item A1", Quantity = 1m, Unit = "Cái", UnitPrice = 100000m, DiscountAmount = 0m, TaxRate = 10m } }
        });
        poResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // 6. Verify Tenant B cannot read Tenant A's PO (IDOR / Cross-tenant security test!)
        var poId = (await poResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);
        var crossTenantPo = await client.GetAsync($"/api/v1/purchase-orders/{poId}");
        crossTenantPo.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<string> LoginJwtAsync(HttpClient client, string email, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()!;
    }
}
