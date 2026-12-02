using System.Text;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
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

public sealed class BusinessPipelineIntegrationTests : IAsyncLifetime
{
    private readonly string _dbName = $"DocFlowAI_Test_{Guid.NewGuid():N}";
    private readonly string _storageDir = Path.Combine(Path.GetTempPath(), $"docflow-int-{Guid.NewGuid():N}");
    private ServiceProvider _sp = null!;

    public async Task InitializeAsync()
    {
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={_dbName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connStr,
                ["Database:AutoCreateDatabase"] = "true",
                ["Database:AutoApplyMigrations"] = "true",
                ["Database:SeedInitialData"] = "true",
                ["Database:SeedDevelopmentDemoData"] = "false",
                ["Storage:Provider"] = "Local",
                ["Storage:LocalBasePath"] = _storageDir,
                ["Ocr:Provider"] = "Development",
                ["Ai:Provider"] = "RuleBased",
                ["Queue:Provider"] = "Development",
                ["Email:Provider"] = "Development"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
        services.AddLogging();
        services.AddDocFlowInfrastructure(config);
        _sp = services.BuildServiceProvider();

        await _sp.GetRequiredService<DatabaseInitializer>().InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _sp.DisposeAsync();
        if (Directory.Exists(_storageDir)) Directory.Delete(_storageDir, true);

        await using var conn = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True");
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(N'{_dbName}') IS NOT NULL BEGIN ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_dbName}]; END";
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task FullPipeline_TenantIsolation_Duplicate_Matching_And_Approval_ShouldWorkEndToEnd()
    {
        using var scope = _sp.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var docService = scope.ServiceProvider.GetRequiredService<IDocumentService>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
        var procurement = scope.ServiceProvider.GetRequiredService<IProcurementService>();
        var matching = scope.ServiceProvider.GetRequiredService<IThreeWayMatchingService>();
        var workflow = scope.ServiceProvider.GetRequiredService<IApprovalWorkflowService>();
        var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

        // 1. Register Tenant A and Tenant B
        var regA = await auth.RegisterCompanyAsync(new RegisterCompanyRequest("Owner A", "ownera@test.vn", "Pass@2026!", "Company A", "0101245486", null, null));
        var regB = await auth.RegisterCompanyAsync(new RegisterCompanyRequest("Owner B", "ownerb@test.vn", "Pass@2026!", "Company B", "0300588569", null, null));
        regA.Succeeded.Should().BeTrue();
        regB.Succeeded.Should().BeTrue();

        var docTypes = await docService.GetDocumentTypesAsync();
        var invoiceTypeId = docTypes.First(d => d.Category == DocumentCategory.PurchaseInvoice).Id;

        Guid docIdA;
        using (tenantCtx.BeginScope(regA.Value!.TenantId, regA.Value.UserId, "ownera@test.vn"))
        {
            // Create Supplier, PO (qty 100 @ 10,000), GR (qty 95 received)
            var sup = await procurement.CreateSupplierAsync(new SaveSupplierRequest("SUP1", "NCC Tech", "0101245486", "HN", null, null, null, "VN", "VND", "Net 30", SupplierStatus.Active));
            var po = await procurement.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest("PO-100", sup.Value, DateOnly.FromDateTime(DateTime.UtcNow), null, "VND", null,
                [new PurchaseOrderItemInput("ITEM1", "Server RAM", 100m, "Cái", 10_000m, 0m, 10m)]));
            var poDto = await procurement.GetPurchaseOrderAsync(po.Value);
            await procurement.CreateGoodsReceiptAsync(new CreateGoodsReceiptRequest("GR-100", po.Value, DateOnly.FromDateTime(DateTime.UtcNow), "Kho 1", "Thủ kho", null,
                [new GoodsReceiptItemInput(poDto!.Items[0].Id, "ITEM1", "Server RAM", "Cái", 100m, 95m, 5m, "Thiếu 5")]));

            // Upload XML invoice with qty 100 @ 10,000 -> should detect Mismatch (95 received vs 100 invoiced)!
            const string xml = """
                <?xml version="1.0" encoding="utf-8"?>
                <HDon><DLHDon>
                  <TTChung><KHHDon>1C26T</KHHDon><SHDon>INV-100</SHDon><NLap>2026-12-01</NLap><DVTTe>VND</DVTTe></TTChung>
                  <NDHDon>
                    <NBan><Ten>NCC Tech</Ten><MST>0101245486</MST></NBan>
                    <DSHHDVu><HHDVu><STT>1</STT><MHHDVu>ITEM1</MHHDVu><THHDVu>Server RAM</THHDVu><DVTinh>Cái</DVTinh><SLuong>100</SLuong><DGia>10000</DGia><TSuat>10%</TSuat><ThTien>1000000</ThTien></HHDVu></DSHHDVu>
                    <TToan><TgTCThue>1000000</TgTCThue><TgTThue>100000</TgTThue><TgTTTBSo>1100000</TgTTTBSo></TToan>
                  </NDHDon>
                </DLHDon></HDon>
                """;
            var xmlBytes = Encoding.UTF8.GetBytes(xml);
            var up1 = await docService.UploadDocumentAsync(new DocumentUploadInput("inv100.xml", "application/xml", xmlBytes.Length, () => new MemoryStream(xmlBytes), invoiceTypeId));
            up1.Succeeded.Should().BeTrue();
            docIdA = up1.Value;

            var job = await db.DocumentProcessingJobs.FirstAsync(j => j.DocumentId == docIdA);
            var processed = await orchestrator.ProcessJobAsync(regA.Value.TenantId, docIdA, job.Id, job.IdempotencyKey);
            processed.Should().BeTrue();

            var detail = await docService.GetDocumentDetailAsync(docIdA);
            detail!.DocumentNumber.Should().Be("INV-100");
            detail.TotalAmount.Should().Be(1_100_000m);
            detail.ValidationIssues.Where(i => i.Severity == ValidationSeverity.Error).Should().BeEmpty();

            // Three-way matching should catch qty discrepancy (5)
            var matchRes = await matching.ExecuteMatchingAsync(docIdA, po.Value);
            matchRes.Succeeded.Should().BeTrue();
            matchRes.Value!.Status.Should().Be(MatchingStatus.Mismatched);
            matchRes.Value.Discrepancies.Should().Contain(d => d.Dimension == "Quantity");

            // Approval submission must be blocked when Mismatched without override
            var blockedSubmit = await workflow.SubmitForApprovalAsync(docIdA);
            blockedSubmit.Succeeded.Should().BeFalse();

            // Override mismatch with reason -> submit succeeds!
            await matching.OverrideMatchingAsync(matchRes.Value.Id, "NCC sẽ giao bù 5 cái đợt sau");
            var submitOk = await workflow.SubmitForApprovalAsync(docIdA);
            submitOk.Succeeded.Should().BeTrue();

            // Duplicate detection test: upload exact same XML file again
            var upDup = await docService.UploadDocumentAsync(new DocumentUploadInput("inv100_dup.xml", "application/xml", xmlBytes.Length, () => new MemoryStream(xmlBytes), invoiceTypeId));
            var dupJob = await db.DocumentProcessingJobs.FirstAsync(j => j.DocumentId == upDup.Value);
            await orchestrator.ProcessJobAsync(regA.Value.TenantId, upDup.Value, dupJob.Id, dupJob.IdempotencyKey);

            var dupDetail = await docService.GetDocumentDetailAsync(upDup.Value);
            dupDetail!.DuplicateStatus.Should().Be(DuplicateClassification.ExactFileDuplicate);
        }

        // 2. Verify Tenant B CANNOT see or access Tenant A's document
        using (tenantCtx.BeginScope(regB.Value!.TenantId, regB.Value.UserId, "ownerb@test.vn"))
        {
            var bDocs = await docService.GetDocumentsAsync(new DocumentListFilter());
            bDocs.TotalCount.Should().Be(0);

            var crossRead = await docService.GetDocumentDetailAsync(docIdA);
            crossRead.Should().BeNull();
        }
    }
}
