using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Entities.Identity;
using DocFlowAI.Domain.Entities.OcrAndAi;
using DocFlowAI.Domain.Entities.Procurement;
using DocFlowAI.Domain.Entities.SaaS;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Domain.Entities.Validation;
using DocFlowAI.Domain.Entities.Workflow;
using DocFlowAI.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Persistence;

public sealed class AppDatabaseIdentity
{
    public int Id { get; set; }
    public string ApplicationKey { get; set; } = string.Empty;
    public string SchemaVersion { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastMigratedAtUtc { get; set; }
}

public sealed class DocFlowDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly ITenantContext? _tenantContext;

    public DocFlowDbContext(DbContextOptions<DocFlowDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<AppDatabaseIdentity> AppDatabaseIdentities => Set<AppDatabaseIdentity>();

    // Identity & Tenancy
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();
    public DbSet<AppRole> AppRoles => Set<AppRole>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<TenantUserRole> TenantUserRoles => Set<TenantUserRole>();
    public DbSet<UserInvitation> UserInvitations => Set<UserInvitation>();
    public DbSet<LoginAudit> LoginAudits => Set<LoginAudit>();

    // Documents
    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentFile> DocumentFiles => Set<DocumentFile>();
    public DbSet<DocumentPage> DocumentPages => Set<DocumentPage>();
    public DbSet<DocumentMetadata> DocumentMetadata => Set<DocumentMetadata>();
    public DbSet<DocumentTag> DocumentTags => Set<DocumentTag>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<DocumentProcessingJob> DocumentProcessingJobs => Set<DocumentProcessingJob>();
    public DbSet<DocumentProcessingLog> DocumentProcessingLogs => Set<DocumentProcessingLog>();

    // OCR & AI
    public DbSet<OcrResult> OcrResults => Set<OcrResult>();
    public DbSet<OcrBlock> OcrBlocks => Set<OcrBlock>();
    public DbSet<ExtractionResult> ExtractionResults => Set<ExtractionResult>();
    public DbSet<ExtractedField> ExtractedFields => Set<ExtractedField>();
    public DbSet<ExtractionLineItem> ExtractionLineItems => Set<ExtractionLineItem>();
    public DbSet<AiUsageRecord> AiUsageRecords => Set<AiUsageRecord>();
    public DbSet<ProcessingProviderLog> ProcessingProviderLogs => Set<ProcessingProviderLog>();

    // Validation & Duplicates
    public DbSet<ValidationRule> ValidationRules => Set<ValidationRule>();
    public DbSet<ValidationResult> ValidationResults => Set<ValidationResult>();
    public DbSet<ValidationIssue> ValidationIssues => Set<ValidationIssue>();
    public DbSet<DuplicateDetectionResult> DuplicateDetectionResults => Set<DuplicateDetectionResult>();

    // Procurement & Matching
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptItem> GoodsReceiptItems => Set<GoodsReceiptItem>();
    public DbSet<MatchingSession> MatchingSessions => Set<MatchingSession>();
    public DbSet<MatchingResult> MatchingResults => Set<MatchingResult>();
    public DbSet<MatchingDiscrepancy> MatchingDiscrepancies => Set<MatchingDiscrepancy>();

    // Workflow
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowStep> WorkflowSteps => Set<WorkflowStep>();
    public DbSet<WorkflowInstance> WorkflowInstances => Set<WorkflowInstance>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<ApprovalAction> ApprovalActions => Set<ApprovalAction>();
    public DbSet<ApprovalDelegation> ApprovalDelegations => Set<ApprovalDelegation>();

    // SaaS
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<UsageRecord> UsageRecords => Set<UsageRecord>();
    public DbSet<StorageUsage> StorageUsages => Set<StorageUsage>();
    public DbSet<BillingRecord> BillingRecords => Set<BillingRecord>();

    // Supporting
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppDatabaseIdentity>(e =>
        {
            e.ToTable("__DocFlowAppIdentity");
            e.HasKey(x => x.Id);
            e.Property(x => x.ApplicationKey).HasMaxLength(64).IsRequired();
            e.Property(x => x.SchemaVersion).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.ApplicationKey).IsUnique();
        });

        // Ignore domain events
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                builder.Entity(entityType.ClrType).Ignore(nameof(BaseEntity.DomainEvents));
                builder.Entity(entityType.ClrType)
                    .Property(nameof(BaseEntity.RowVersion))
                    .IsRowVersion();
            }
        }

        // Precision for all decimal properties globally
        foreach (var property in builder.Model.GetEntityTypes()
            .SelectMany(t => t.GetProperties())
            .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            if (property.Name.Contains("Price", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("Quantity", StringComparison.OrdinalIgnoreCase))
            {
                property.SetPrecision(18);
                property.SetScale(4);
            }
            else if (property.Name.Contains("Confidence", StringComparison.OrdinalIgnoreCase) ||
                     property.Name.Contains("Score", StringComparison.OrdinalIgnoreCase) ||
                     property.Name.Contains("Rate", StringComparison.OrdinalIgnoreCase) ||
                     property.Name.Contains("Percent", StringComparison.OrdinalIgnoreCase))
            {
                property.SetPrecision(8);
                property.SetScale(4);
            }
            else if (property.Name.Contains("Cost", StringComparison.OrdinalIgnoreCase))
            {
                property.SetPrecision(18);
                property.SetScale(6);
            }
            else
            {
                property.SetPrecision(18);
                property.SetScale(2);
            }
        }

        ConfigureTenancyAndIdentity(builder);
        ConfigureDocuments(builder);
        ConfigureOcrAndAi(builder);
        ConfigureValidation(builder);
        ConfigureProcurement(builder);
        ConfigureWorkflow(builder);
        ConfigureSaasAndSupporting(builder);
        ApplyGlobalTenantFilters(builder);
    }

    private static void ConfigureTenancyAndIdentity(ModelBuilder builder)
    {
        builder.Entity<Tenant>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(256).IsRequired();
            e.Property(x => x.TaxCode).HasMaxLength(32);
            e.Property(x => x.DefaultCurrency).HasMaxLength(10);
            e.Property(x => x.CountryCode).HasMaxLength(10);
            e.HasOne(x => x.Settings).WithOne(x => x.Tenant).HasForeignKey<TenantSetting>(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TenantSetting>(e =>
        {
            e.HasIndex(x => x.TenantId).IsUnique();
        });

        builder.Entity<AppRole>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            e.Property(x => x.Name).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
        });

        builder.Entity<Permission>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(128).IsRequired();
            e.Property(x => x.Module).HasMaxLength(64).IsRequired();
        });

        builder.Entity<RolePermission>(e =>
        {
            e.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            e.HasOne(x => x.Role).WithMany(x => x.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Permission).WithMany(x => x.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TenantUser>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
            e.HasOne(x => x.Tenant).WithMany(x => x.Users).HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TenantUserRole>(e =>
        {
            e.HasIndex(x => new { x.TenantUserId, x.RoleId }).IsUnique();
            e.HasOne(x => x.TenantUser).WithMany(x => x.UserRoles).HasForeignKey(x => x.TenantUserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany(x => x.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserInvitation>(e =>
        {
            e.HasIndex(x => x.Token).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Email });
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Token).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureDocuments(ModelBuilder builder)
    {
        builder.Entity<DocumentType>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
        });

        builder.Entity<Document>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.DocumentNumber, x.SupplierTaxCodeExtracted });
            e.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            e.Property(x => x.Currency).HasMaxLength(10);
            e.Property(x => x.DocumentNumber).HasMaxLength(100);
            e.Property(x => x.InvoiceSymbol).HasMaxLength(64);
            e.Property(x => x.SupplierTaxCodeExtracted).HasMaxLength(32);
            e.Property(x => x.CustomerTaxCodeExtracted).HasMaxLength(32);
            e.HasOne(x => x.DocumentType).WithMany().HasForeignKey(x => x.DocumentTypeId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DocumentFile>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Sha256Checksum });
            e.Property(x => x.Sha256Checksum).HasMaxLength(128).IsRequired();
            e.Property(x => x.StorageKey).HasMaxLength(512).IsRequired();
            e.HasOne(x => x.Document).WithMany(x => x.Files).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentPage>(e =>
        {
            e.HasOne(x => x.Document).WithMany(x => x.Pages).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<DocumentMetadata>(e =>
        {
            e.HasOne(x => x.Document).WithMany(x => x.Metadata).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<DocumentTag>(e =>
        {
            e.HasOne(x => x.Document).WithMany(x => x.Tags).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<DocumentVersion>(e =>
        {
            e.HasOne(x => x.Document).WithMany(x => x.Versions).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentProcessingJob>(e =>
        {
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => new { x.Status, x.NextRetryAtUtc });
            e.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.Document).WithMany(x => x.ProcessingJobs).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentProcessingLog>(e =>
        {
            e.HasOne(x => x.Document).WithMany(x => x.ProcessingLogs).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureOcrAndAi(ModelBuilder builder)
    {
        builder.Entity<OcrResult>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DocumentId });
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OcrBlock>(e =>
        {
            e.HasOne(x => x.OcrResult).WithMany(x => x.Blocks).HasForeignKey(x => x.OcrResultId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExtractionResult>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DocumentId });
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExtractedField>(e =>
        {
            e.HasOne(x => x.ExtractionResult).WithMany(x => x.Fields).HasForeignKey(x => x.ExtractionResultId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExtractionLineItem>(e =>
        {
            e.HasOne(x => x.ExtractionResult).WithMany(x => x.LineItems).HasForeignKey(x => x.ExtractionResultId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureValidation(ModelBuilder builder)
    {
        builder.Entity<ValidationRule>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
        });

        builder.Entity<ValidationResult>(e =>
        {
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ValidationIssue>(e =>
        {
            e.HasOne(x => x.ValidationResult).WithMany(x => x.Issues).HasForeignKey(x => x.ValidationResultId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DuplicateDetectionResult>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DocumentId, x.CandidateDocumentId }).IsUnique();
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.CandidateDocument).WithMany().HasForeignKey(x => x.CandidateDocumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureProcurement(ModelBuilder builder)
    {
        builder.Entity<Supplier>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.TaxCode });
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(256).IsRequired();
            e.Property(x => x.TaxCode).HasMaxLength(32);
        });

        builder.Entity<PurchaseOrder>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.PoNumber }).IsUnique();
            e.Property(x => x.PoNumber).HasMaxLength(64).IsRequired();
            e.HasOne(x => x.Supplier).WithMany(x => x.PurchaseOrders).HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseOrderItem>(e =>
        {
            e.HasOne(x => x.PurchaseOrder).WithMany(x => x.Items).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GoodsReceipt>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique();
            e.Property(x => x.ReceiptNumber).HasMaxLength(64).IsRequired();
            e.HasOne(x => x.PurchaseOrder).WithMany(x => x.GoodsReceipts).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<GoodsReceiptItem>(e =>
        {
            e.HasOne(x => x.GoodsReceipt).WithMany(x => x.Items).HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MatchingSession>(e =>
        {
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PurchaseOrder).WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.GoodsReceipt).WithMany().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Result).WithOne(x => x.MatchingSession).HasForeignKey<MatchingResult>(x => x.MatchingSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MatchingDiscrepancy>(e =>
        {
            e.HasOne(x => x.MatchingResult).WithMany(x => x.Discrepancies).HasForeignKey(x => x.MatchingResultId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureWorkflow(ModelBuilder builder)
    {
        builder.Entity<WorkflowStep>(e =>
        {
            e.HasOne(x => x.WorkflowDefinition).WithMany(x => x.Steps).HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkflowInstance>(e =>
        {
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.WorkflowDefinition).WithMany().HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ApprovalRequest>(e =>
        {
            e.HasOne(x => x.WorkflowInstance).WithMany(x => x.ApprovalRequests).HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ApprovalAction>(e =>
        {
            e.HasOne(x => x.ApprovalRequest).WithMany(x => x.Actions).HasForeignKey(x => x.ApprovalRequestId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureSaasAndSupporting(ModelBuilder builder)
    {
        builder.Entity<SubscriptionPlan>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
        });

        builder.Entity<TenantSubscription>(e =>
        {
            e.HasOne(x => x.SubscriptionPlan).WithMany().HasForeignKey(x => x.SubscriptionPlanId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UsageRecord>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Year, x.Month }).IsUnique();
        });

        builder.Entity<StorageUsage>(e =>
        {
            e.HasIndex(x => x.TenantId).IsUnique();
        });

        builder.Entity<NotificationDelivery>(e =>
        {
            e.HasOne(x => x.Notification).WithMany(x => x.Deliveries).HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
        });

        builder.Entity<SystemSetting>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(128).IsRequired();
        });

        builder.Entity<OutboxMessage>(e =>
        {
            e.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        });
    }

    private Guid? FilterTenantId => _tenantContext?.CurrentTenantId;
    private bool BypassTenantFilter => _tenantContext == null || (_tenantContext.IsSystemAdmin && _tenantContext.CurrentTenantId == null);

    private void ApplyGlobalTenantFilters(ModelBuilder builder)
    {
        builder.Entity<TenantSetting>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<TenantUser>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<TenantUserRole>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<UserInvitation>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<Document>().HasQueryFilter(e => (BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId)) && !e.IsDeleted);
        builder.Entity<DocumentFile>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentPage>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentMetadata>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentTag>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentVersion>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentProcessingJob>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DocumentProcessingLog>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<OcrResult>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<OcrBlock>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ExtractionResult>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ExtractedField>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ExtractionLineItem>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<AiUsageRecord>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ProcessingProviderLog>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ValidationRule>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ValidationResult>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ValidationIssue>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<DuplicateDetectionResult>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<Supplier>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<PurchaseOrder>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<PurchaseOrderItem>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<GoodsReceipt>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<GoodsReceiptItem>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<MatchingSession>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<MatchingResult>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<MatchingDiscrepancy>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<WorkflowDefinition>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<WorkflowStep>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<WorkflowInstance>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ApprovalRequest>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ApprovalAction>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<ApprovalDelegation>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<TenantSubscription>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<UsageRecord>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<StorageUsage>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<BillingRecord>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<Notification>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
        builder.Entity<NotificationDelivery>().HasQueryFilter(e => BypassTenantFilter || (FilterTenantId != null && e.TenantId == FilterTenantId));
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var currentUserId = _tenantContext?.CurrentUserId;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                if (entry.Entity.CreatedByUserId == null && currentUserId.HasValue)
                {
                    entry.Entity.CreatedByUserId = currentUserId;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                if (currentUserId.HasValue)
                {
                    entry.Entity.UpdatedByUserId = currentUserId;
                }
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
