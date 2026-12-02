using System.Data;
using System.Text.RegularExpressions;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Entities.Identity;
using DocFlowAI.Domain.Entities.SaaS;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Domain.Entities.Validation;
using DocFlowAI.Domain.Entities.Workflow;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Identity;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Persistence;

public sealed partial class DatabaseInitializer
{
    private static readonly HashSet<string> ReservedSystemDatabases = new(StringComparer.OrdinalIgnoreCase)
    {
        "master", "tempdb", "model", "msdb"
    };

    [GeneratedRegex("^[A-Za-z0-9_\\-]{1,128}$", RegexOptions.Compiled)]
    private static partial Regex SafeDatabaseNameRegex();

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly IOptions<DatabaseOptions> _dbOptions;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        IOptions<DatabaseOptions> dbOptions,
        IHostEnvironment environment,
        ILogger<DatabaseInitializer> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _dbOptions = dbOptions;
        _environment = environment;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        var (builder, databaseName) = ValidateConnectionString(connectionString);
        var options = _dbOptions.Value;

        _logger.LogInformation(
            "Starting DocFlow AI database initialization for server '{Server}', database '{Database}'.",
            builder.DataSource,
            databaseName);

        var masterBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
        {
            InitialCatalog = "master"
        };

        var databaseExists = await CheckDatabaseExistsAsync(masterBuilder.ConnectionString, databaseName, ct);

        if (!databaseExists)
        {
            if (!options.AutoCreateDatabase)
            {
                throw new InvalidOperationException(
                    $"Database '{databaseName}' on '{builder.DataSource}' does not exist and Database:AutoCreateDatabase is false. " +
                    "Enable AutoCreateDatabase=true or create the target database manually.");
            }

            await CreateDatabaseAsync(masterBuilder.ConnectionString, databaseName, ct);
            _logger.LogInformation("Created dedicated DocFlow AI database '{Database}'.", databaseName);
        }
        else
        {
            await VerifyExistingDatabaseIdentityAsync(builder.ConnectionString, databaseName, ct);
        }

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

        if (options.AutoApplyMigrations)
        {
            _logger.LogInformation("Applying pending DocFlow AI EF Core migrations to '{Database}'...", databaseName);
            await dbContext.Database.MigrateAsync(ct);
            await EnsureAppIdentityRecordAsync(dbContext, ct);
        }

        if (options.SeedInitialData)
        {
            await SeedIdempotentSystemDataAsync(scope.ServiceProvider, dbContext, options, ct);
        }

        _logger.LogInformation("Database initialization completed safely for '{Database}'.", databaseName);
    }

    public static (SqlConnectionStringBuilder Builder, string DatabaseName) ValidateConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is missing or empty. Configure a valid SQL Server connection string.");
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:DefaultConnection is invalid: {ex.Message}", ex);
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection must specify a SQL Server instance (Server / Data Source).");
        }

        var databaseName = builder.InitialCatalog?.Trim();
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection must specify a target database name (Database / Initial Catalog).");
        }

        if (ReservedSystemDatabases.Contains(databaseName))
        {
            throw new InvalidOperationException(
                $"Target database '{databaseName}' is a SQL Server system database and cannot be used by DocFlow AI.");
        }

        if (!SafeDatabaseNameRegex().IsMatch(databaseName))
        {
            throw new InvalidOperationException(
                $"Database name '{databaseName}' contains unsupported characters. Use alphanumeric, underscore, or hyphen characters only.");
        }

        return (builder, databaseName);
    }

    private static async Task<bool> CheckDatabaseExistsAsync(string masterConnectionString, string databaseName, CancellationToken ct)
    {
        await using var conn = new SqlConnection(masterConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT CASE WHEN DB_ID(@dbName) IS NULL THEN 0 ELSE 1 END;";
        cmd.Parameters.Add(new SqlParameter("@dbName", SqlDbType.NVarChar, 128) { Value = databaseName });
        var result = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        return result == 1;
    }

    private static async Task CreateDatabaseAsync(string masterConnectionString, string databaseName, CancellationToken ct)
    {
        var commandBuilder = new SqlCommandBuilder();
        var quotedName = commandBuilder.QuoteIdentifier(databaseName);

        await using var conn = new SqlConnection(masterConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(@dbName) IS NULL BEGIN CREATE DATABASE {quotedName}; END";
        cmd.Parameters.Add(new SqlParameter("@dbName", SqlDbType.NVarChar, 128) { Value = databaseName });
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private async Task VerifyExistingDatabaseIdentityAsync(string targetConnectionString, string databaseName, CancellationToken ct)
    {
        await using var conn = new SqlConnection(targetConnectionString);
        await conn.OpenAsync(ct);

        // 1. Check if __DocFlowAppIdentity exists
        await using var identityTableCmd = conn.CreateCommand();
        identityTableCmd.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.__DocFlowAppIdentity', N'U') IS NULL THEN 0 ELSE 1 END;";
        var hasIdentityTable = Convert.ToInt32(await identityTableCmd.ExecuteScalarAsync(ct)) == 1;

        if (hasIdentityTable)
        {
            await using var keyCmd = conn.CreateCommand();
            keyCmd.CommandText = "SELECT TOP 1 ApplicationKey FROM dbo.__DocFlowAppIdentity;";
            var appKey = (await keyCmd.ExecuteScalarAsync(ct))?.ToString();
            if (!string.Equals(appKey, SystemConstants.ApplicationIdentityKey, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Database '{databaseName}' has an incompatible application identity ('{appKey ?? "NULL"}'). " +
                    $"Expected '{SystemConstants.ApplicationIdentityKey}'. Refusing to modify unrelated database.");
            }
            return;
        }

        // 2. Check if database has any existing user tables
        await using var tableCountCmd = conn.CreateCommand();
        tableCountCmd.CommandText = "SELECT COUNT(1) FROM sys.tables WHERE is_ms_shipped = 0;";
        var userTableCount = Convert.ToInt32(await tableCountCmd.ExecuteScalarAsync(ct));

        if (userTableCount > 0)
        {
            throw new InvalidOperationException(
                $"SAFETY STOP: Target database '{databaseName}' already exists with {userTableCount} user tables " +
                $"and lacks the '{SystemConstants.ApplicationIdentityKey}' identity marker (__DocFlowAppIdentity). " +
                "Refusing to adopt or migrate an unrelated existing database. Configure a dedicated database name (e.g., DocFlowAI_Dev).");
        }

        _logger.LogInformation("Existing database '{Database}' is empty; proceeding with DocFlow AI migration.", databaseName);
    }

    private static async Task EnsureAppIdentityRecordAsync(DocFlowDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.AppDatabaseIdentities
            .FirstOrDefaultAsync(x => x.ApplicationKey == SystemConstants.ApplicationIdentityKey, ct);

        if (existing == null)
        {
            dbContext.AppDatabaseIdentities.Add(new AppDatabaseIdentity
            {
                ApplicationKey = SystemConstants.ApplicationIdentityKey,
                SchemaVersion = SystemConstants.SchemaVersion,
                CreatedAtUtc = DateTime.UtcNow,
                LastMigratedAtUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.SchemaVersion = SystemConstants.SchemaVersion;
            existing.LastMigratedAtUtc = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedIdempotentSystemDataAsync(
        IServiceProvider sp,
        DocFlowDbContext dbContext,
        DatabaseOptions options,
        CancellationToken ct)
    {
        // 1. Seed Permissions
        var existingPermissionCodes = await dbContext.Permissions
            .Select(p => p.Code)
            .ToListAsync(ct);
        var existingSet = new HashSet<string>(existingPermissionCodes, StringComparer.OrdinalIgnoreCase);

        foreach (var (code, module, description) in Permissions.All)
        {
            if (!existingSet.Contains(code))
            {
                dbContext.Permissions.Add(new Permission
                {
                    Code = code,
                    Module = module,
                    Description = description
                });
            }
        }
        await dbContext.SaveChangesAsync(ct);

        // 2. Seed System Roles & RolePermissions
        var allPermissions = await dbContext.Permissions.ToListAsync(ct);
        var permMap = allPermissions.ToDictionary(p => p.Code, p => p.Id, StringComparer.OrdinalIgnoreCase);

        var roleDefinitions = GetDefaultRoleDefinitions();
        foreach (var (roleName, displayName, description, permCodes) in roleDefinitions)
        {
            var role = await dbContext.AppRoles
                .Include(r => r.RolePermissions)
                .FirstOrDefaultAsync(r => r.TenantId == null && r.Name == roleName, ct);

            if (role == null)
            {
                role = new AppRole
                {
                    TenantId = null,
                    Name = roleName,
                    DisplayName = displayName,
                    Description = description,
                    IsSystemRole = true
                };
                dbContext.AppRoles.Add(role);
                await dbContext.SaveChangesAsync(ct);
            }

            var existingPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
            foreach (var code in permCodes)
            {
                if (permMap.TryGetValue(code, out var permId) && !existingPermIds.Contains(permId))
                {
                    dbContext.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionId = permId
                    });
                }
            }
        }
        await dbContext.SaveChangesAsync(ct);

        // 3. Seed Document Types
        var docTypes = new (string Code, string Name, string NameVi, DocumentCategory Category, bool RequiresApproval)[]
        {
            ("PURCHASE_INVOICE", "Purchase Invoice", "Hóa đơn mua hàng", DocumentCategory.PurchaseInvoice, true),
            ("SALES_INVOICE", "Sales Invoice", "Hóa đơn bán hàng", DocumentCategory.SalesInvoice, false),
            ("PURCHASE_ORDER", "Purchase Order", "Đơn đặt hàng (PO)", DocumentCategory.PurchaseOrder, true),
            ("GOODS_RECEIPT", "Goods Receipt", "Phiếu nhập kho", DocumentCategory.GoodsReceipt, false),
            ("DELIVERY_NOTE", "Delivery Note", "Phiếu giao hàng", DocumentCategory.DeliveryNote, false),
            ("CONTRACT", "Contract", "Hợp đồng", DocumentCategory.Contract, true),
            ("PAYMENT_VOUCHER", "Payment Voucher", "Phiếu chi / Ủy nhiệm chi", DocumentCategory.PaymentVoucher, true),
            ("OTHER", "Other Document", "Chứng từ khác", DocumentCategory.Other, false)
        };

        var existingDocTypeCodes = await dbContext.DocumentTypes.Select(d => d.Code).ToHashSetAsync(ct);
        foreach (var dt in docTypes)
        {
            if (!existingDocTypeCodes.Contains(dt.Code))
            {
                dbContext.DocumentTypes.Add(new DocumentType
                {
                    Code = dt.Code,
                    Name = dt.Name,
                    NameVi = dt.NameVi,
                    Category = dt.Category,
                    RequiresApproval = dt.RequiresApproval,
                    IsSystem = true
                });
            }
        }
        await dbContext.SaveChangesAsync(ct);

        // 4. Seed Subscription Plans
        var plans = new[]
        {
            new SubscriptionPlan
            {
                Code = "FREE", Name = "Miễn phí (Free)", Tier = SubscriptionTier.Free,
                MonthlyPriceVnd = 0m, AnnualPriceVnd = 0m,
                MaxDocumentsPerMonth = 50, MaxStorageMb = 250, MaxUsers = 1, MaxAiExtractionsPerMonth = 25,
                IncludesThreeWayMatching = false, IncludesApprovalWorkflow = false, IncludesReportingExport = false, IncludesApiAccess = false
            },
            new SubscriptionPlan
            {
                Code = "STARTER", Name = "Khởi đầu (Starter)", Tier = SubscriptionTier.Starter,
                MonthlyPriceVnd = 990_000m, AnnualPriceVnd = 9_900_000m,
                MaxDocumentsPerMonth = 500, MaxStorageMb = 2048, MaxUsers = 5, MaxAiExtractionsPerMonth = 500,
                IncludesThreeWayMatching = false, IncludesApprovalWorkflow = true, IncludesReportingExport = true, IncludesApiAccess = false
            },
            new SubscriptionPlan
            {
                Code = "BUSINESS", Name = "Doanh nghiệp (Business)", Tier = SubscriptionTier.Business,
                MonthlyPriceVnd = 2_990_000m, AnnualPriceVnd = 29_900_000m,
                MaxDocumentsPerMonth = 3000, MaxStorageMb = 10240, MaxUsers = 25, MaxAiExtractionsPerMonth = 3000,
                IncludesThreeWayMatching = true, IncludesApprovalWorkflow = true, IncludesReportingExport = true, IncludesApiAccess = true
            },
            new SubscriptionPlan
            {
                Code = "ENTERPRISE", Name = "Tập đoàn (Enterprise)", Tier = SubscriptionTier.Enterprise,
                MonthlyPriceVnd = 9_900_000m, AnnualPriceVnd = 99_000_000m,
                MaxDocumentsPerMonth = 50000, MaxStorageMb = 102400, MaxUsers = 200, MaxAiExtractionsPerMonth = 50000,
                IncludesThreeWayMatching = true, IncludesApprovalWorkflow = true, IncludesReportingExport = true, IncludesApiAccess = true
            }
        };

        var existingPlanCodes = await dbContext.SubscriptionPlans.Select(p => p.Code).ToHashSetAsync(ct);
        foreach (var plan in plans)
        {
            if (!existingPlanCodes.Contains(plan.Code))
            {
                dbContext.SubscriptionPlans.Add(plan);
            }
        }
        await dbContext.SaveChangesAsync(ct);

        // 5. Development bootstrap account only in Development environment (never fake business records)
        if (_environment.IsDevelopment() && options.SeedDevelopmentDemoData)
        {
            await SeedDevelopmentBootstrapAccountAsync(sp, dbContext, ct);
        }
    }

    private static async Task SeedDevelopmentBootstrapAccountAsync(
        IServiceProvider sp,
        DocFlowDbContext dbContext,
        CancellationToken ct)
    {
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        const string devEmail = "owner@docflowai.local";
        var existingDemoUser = await userManager.FindByEmailAsync(devEmail);
        var existingDemoTenant = await dbContext.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "DEMO-VN", ct);
        if (existingDemoUser != null && existingDemoTenant != null)
        {
            return;
        }

        var user = existingDemoUser;
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = devEmail,
                Email = devEmail,
                EmailConfirmed = true,
                FullName = "Quản trị viên Demo",
                IsActive = true,
                IsSystemAdmin = true,
                PreferredLanguage = "vi-VN"
            };
            var res = await userManager.CreateAsync(user, "DocFlow@Dev2026!");
            if (!res.Succeeded)
            {
                return;
            }
        }

        var tenant = existingDemoTenant;
        if (tenant == null)
        {
            tenant = new Tenant
            {
                Code = "DEMO-VN",
                Name = "Công ty TNHH DocFlow Việt Nam (Demo)",
                TaxCode = "0101245486",
                Address = "Tầng 12, Tòa nhà Viettel, Quận 10, TP. Hồ Chí Minh",
                ContactEmail = devEmail,
                ContactPhone = "028-3868-9999",
                DefaultCurrency = "VND",
                CountryCode = "VN",
                Status = TenantStatus.Active
            };
            dbContext.Tenants.Add(tenant);
            dbContext.TenantSettings.Add(new TenantSetting
            {
                TenantId = tenant.Id,
                RoundingTolerance = 1.00m
            });
        }

        var ownerRole = await dbContext.AppRoles.FirstAsync(r => r.TenantId == null && r.Name == RoleNames.TenantOwner, ct);
        var hasMembership = await dbContext.TenantUsers.IgnoreQueryFilters()
            .AnyAsync(tu => tu.TenantId == tenant.Id && tu.UserId == user.Id, ct);

        if (!hasMembership)
        {
            var tenantUser = new TenantUser
            {
                TenantId = tenant.Id,
                UserId = user.Id,
                Department = "Ban Giám Đốc",
                JobTitle = "Chủ sở hữu",
                Status = TenantUserStatus.Active,
                IsDefaultTenant = true
            };
            dbContext.TenantUsers.Add(tenantUser);
            dbContext.TenantUserRoles.Add(new TenantUserRole
            {
                TenantId = tenant.Id,
                TenantUserId = tenantUser.Id,
                RoleId = ownerRole.Id
            });
        }

        var hasSub = await dbContext.TenantSubscriptions.IgnoreQueryFilters()
            .AnyAsync(s => s.TenantId == tenant.Id, ct);
        if (!hasSub)
        {
            var businessPlan = await dbContext.SubscriptionPlans.FirstAsync(p => p.Code == "BUSINESS", ct);
            dbContext.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantId = tenant.Id,
                SubscriptionPlanId = businessPlan.Id,
                Status = SubscriptionStatus.Active,
                StartsAtUtc = DateTime.UtcNow,
                EndsAtUtc = DateTime.UtcNow.AddYears(1),
                Notes = "Development trial subscription"
            });
        }

        await SeedDefaultTenantRulesAndWorkflowAsync(dbContext, tenant.Id, ct);
        await dbContext.SaveChangesAsync(ct);
    }

    public static async Task SeedDefaultTenantRulesAndWorkflowAsync(DocFlowDbContext dbContext, Guid tenantId, CancellationToken ct = default)
    {
        var defaultRules = new[]
        {
            new ValidationRule { TenantId = tenantId, Code = "REQ_DOC_NUMBER", Name = "Bắt buộc số hóa đơn", Description = "Kiểm tra hóa đơn có số chứng từ", Category = "Required", Severity = ValidationSeverity.Error, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "REQ_ISSUE_DATE", Name = "Bắt buộc ngày lập", Description = "Kiểm tra ngày lập hóa đơn hợp lệ", Category = "Required", Severity = ValidationSeverity.Error, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "REQ_SUPPLIER", Name = "Bắt buộc thông tin nhà cung cấp", Description = "Kiểm tra tên hoặc MST nhà cung cấp", Category = "Required", Severity = ValidationSeverity.Error, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "FIN_LINE_MATH", Name = "Kiểm tra phép tính dòng hàng", Description = "Số lượng × Đơn giá - Chiết khấu = Thành tiền dòng", Category = "Financial", Severity = ValidationSeverity.Error, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "FIN_TOTAL_MATH", Name = "Kiểm tra tổng tiền & VAT", Description = "Tiền hàng + Thuế VAT + Phí = Tổng thanh toán", Category = "Financial", Severity = ValidationSeverity.Error, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "BUS_VN_MST", Name = "Kiểm tra cấu trúc MST Việt Nam", Description = "Xác thực mã số thuế 10 hoặc 13 chữ số theo chuẩn Mod-11", Category = "Business", Severity = ValidationSeverity.Warning, IsEnabled = true },
            new ValidationRule { TenantId = tenantId, Code = "BUS_DATE_SANITY", Name = "Kiểm tra tính hợp lý ngày hóa đơn", Description = "Cảnh báo hóa đơn có ngày tương lai hoặc quá cũ (>365 ngày)", Category = "Business", Severity = ValidationSeverity.Warning, IsEnabled = true }
        };

        var existingCodes = await dbContext.ValidationRules
            .IgnoreQueryFilters()
            .Where(r => r.TenantId == tenantId)
            .Select(r => r.Code)
            .ToHashSetAsync(ct);

        foreach (var rule in defaultRules)
        {
            if (!existingCodes.Contains(rule.Code))
            {
                dbContext.ValidationRules.Add(rule);
            }
        }

        var hasWorkflow = await dbContext.WorkflowDefinitions
            .IgnoreQueryFilters()
            .AnyAsync(w => w.TenantId == tenantId, ct);

        if (!hasWorkflow)
        {
            var wf = new WorkflowDefinition
            {
                TenantId = tenantId,
                Name = "Quy trình duyệt hóa đơn tiêu chuẩn",
                Description = "Kế toán kiểm tra → Người phê duyệt chốt",
                IsDefault = true,
                IsActive = true
            };
            dbContext.WorkflowDefinitions.Add(wf);
            dbContext.WorkflowSteps.Add(new WorkflowStep
            {
                TenantId = tenantId,
                WorkflowDefinitionId = wf.Id,
                StepOrder = 1,
                StepName = "Kiểm tra kế toán",
                ApproverRoleName = RoleNames.Accountant,
                SlaHours = 24
            });
            dbContext.WorkflowSteps.Add(new WorkflowStep
            {
                TenantId = tenantId,
                WorkflowDefinitionId = wf.Id,
                StepOrder = 2,
                StepName = "Phê duyệt thanh toán",
                ApproverRoleName = RoleNames.Approver,
                SlaHours = 48
            });
        }
    }

    private static IReadOnlyList<(string Name, string DisplayName, string Description, string[] Permissions)> GetDefaultRoleDefinitions()
    {
        var allCodes = Permissions.All.Select(p => p.Code).ToArray();
        var tenantOwnerCodes = Permissions.All.Where(p => p.Code != Permissions.SystemAdminAccess).Select(p => p.Code).ToArray();

        return
        [
            (RoleNames.SystemAdmin, "Quản trị hệ thống", "Quản trị toàn nền tảng SaaS", allCodes),
            (RoleNames.TenantOwner, "Chủ doanh nghiệp", "Toàn quyền trong doanh nghiệp", tenantOwnerCodes),
            (RoleNames.TenantAdmin, "Quản trị doanh nghiệp", "Quản trị người dùng, cấu hình và vận hành", tenantOwnerCodes.Where(c => c != Permissions.SubscriptionManage).ToArray()),
            (RoleNames.Accountant, "Kế toán", "Xử lý chứng từ, kiểm tra, đối chiếu và báo cáo", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.DocumentsUpload, Permissions.DocumentsEdit,
                Permissions.DocumentsExport, Permissions.DocumentsRetry, Permissions.DocumentsResolveDuplicates,
                Permissions.SuppliersView, Permissions.ProcurementView, Permissions.MatchingExecute,
                Permissions.ApprovalsView, Permissions.ApprovalsAct, Permissions.ReportsView, Permissions.ReportsExport
            ]),
            (RoleNames.ProcurementManager, "Quản lý mua hàng", "Quản lý NCC, PO, nhập kho và đối chiếu 3 bên", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.DocumentsUpload,
                Permissions.SuppliersView, Permissions.SuppliersManage,
                Permissions.ProcurementView, Permissions.ProcurementManage, Permissions.MatchingExecute,
                Permissions.ReportsView
            ]),
            (RoleNames.DocumentOperator, "Nhân viên chứng từ", "Tải lên, rà soát OCR và chỉnh sửa trường chứng từ", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.DocumentsUpload,
                Permissions.DocumentsEdit, Permissions.DocumentsRetry, Permissions.DocumentsResolveDuplicates,
                Permissions.SuppliersView
            ]),
            (RoleNames.Approver, "Người phê duyệt", "Xem và phê duyệt chứng từ theo quy trình", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.DocumentsExport,
                Permissions.ProcurementView, Permissions.ApprovalsView, Permissions.ApprovalsAct, Permissions.ReportsView
            ]),
            (RoleNames.Auditor, "Kiểm toán viên", "Xem toàn bộ chứng từ, báo cáo và nhật ký kiểm toán", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.DocumentsExport,
                Permissions.SuppliersView, Permissions.ProcurementView, Permissions.ApprovalsView,
                Permissions.ReportsView, Permissions.ReportsExport, Permissions.AuditLogsView
            ]),
            (RoleNames.ReadOnly, "Chỉ xem", "Xem bảng điều khiển và danh sách chứng từ", [
                Permissions.DashboardView, Permissions.DocumentsView, Permissions.SuppliersView, Permissions.ProcurementView
            ])
        ];
    }
}
