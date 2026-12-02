using Amazon;
using Amazon.BedrockRuntime;
using Amazon.S3;
using Amazon.SimpleEmail;
using Amazon.SQS;
using Amazon.Textract;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Infrastructure.Ai;
using DocFlowAI.Infrastructure.Auth;
using DocFlowAI.Infrastructure.Identity;
using DocFlowAI.Infrastructure.Notifications;
using DocFlowAI.Infrastructure.Ocr;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Infrastructure.Pipeline;
using DocFlowAI.Infrastructure.Queue;
using DocFlowAI.Infrastructure.Services;
using DocFlowAI.Infrastructure.Storage;
using DocFlowAI.Infrastructure.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocFlowAI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDocFlowInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<OcrOptions>(configuration.GetSection(OcrOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<QueueOptions>(configuration.GetSection(QueueOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddHttpContextAccessor();
        services.AddScoped<ITenantContext, TenantContext>();

        services.AddDbContext<DocFlowDbContext>((sp, options) =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var connStr = cfg.GetConnectionString("DefaultConnection");
            options.UseSqlServer(connStr ?? "Server=(localdb)\\MSSQLLocalDB;Database=DocFlowAI_Dev;Trusted_Connection=True;TrustServerCertificate=True",
                sql =>
                {
                    sql.EnableRetryOnFailure(3);
                    sql.CommandTimeout(60);
                });
        });

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<DocFlowDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();

        services.AddScoped<DatabaseInitializer>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITenantManagementService, TenantManagementService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IDocumentValidationService, DocumentValidationService>();
        services.AddScoped<IDuplicateDetectionService, DuplicateDetectionService>();
        services.AddScoped<IProcurementService, ProcurementService>();
        services.AddScoped<IThreeWayMatchingService, ThreeWayMatchingService>();
        services.AddScoped<IApprovalWorkflowService, ApprovalWorkflowService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IDocumentPipelineOrchestrator, DocumentPipelineOrchestrator>();
        services.AddScoped<IDemoDataSeeder, DemoDataSeeder>();
        services.AddScoped<IPaymentGateway, ManualPaymentGateway>();
        services.AddSingleton<INotificationChannel, TelegramNotificationChannelStub>();

        RegisterProviders(services, configuration);

        return services;
    }

    private static void RegisterProviders(IServiceCollection services, IConfiguration configuration)
    {
        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (string.Equals(storageProvider, "AWS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            var region = RegionEndpoint.GetBySystemName(configuration["Storage:AwsRegion"] ?? "ap-southeast-1");
            services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(region));
            services.AddScoped<IFileStorageService, S3FileStorageService>();
        }
        else
        {
            services.AddScoped<IFileStorageService, LocalFileStorageService>();
        }

        var ocrProvider = configuration["Ocr:Provider"] ?? "Development";
        if (string.Equals(ocrProvider, "AWS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ocrProvider, "Textract", StringComparison.OrdinalIgnoreCase))
        {
            var region = RegionEndpoint.GetBySystemName(configuration["Ocr:AwsRegion"] ?? "ap-southeast-1");
            services.AddSingleton<IAmazonTextract>(_ => new AmazonTextractClient(region));
            services.AddScoped<IOcrService, AmazonTextractOcrService>();
        }
        else
        {
            services.AddScoped<IOcrService, LocalDevelopmentOcrService>();
        }

        var aiProvider = configuration["Ai:Provider"] ?? "RuleBased";
        if (string.Equals(aiProvider, "AWS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(aiProvider, "Bedrock", StringComparison.OrdinalIgnoreCase))
        {
            var region = RegionEndpoint.GetBySystemName(configuration["Ai:AwsRegion"] ?? "ap-southeast-1");
            services.AddSingleton<IAmazonBedrockRuntime>(_ => new AmazonBedrockRuntimeClient(region));
            services.AddScoped<IAiExtractionService, AmazonBedrockExtractionService>();
        }
        else
        {
            services.AddScoped<IAiExtractionService, RuleBasedExtractionService>();
        }

        var queueProvider = configuration["Queue:Provider"] ?? "Development";
        if (string.Equals(queueProvider, "AWS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(queueProvider, "SQS", StringComparison.OrdinalIgnoreCase))
        {
            var region = RegionEndpoint.GetBySystemName(configuration["Queue:AwsRegion"] ?? "ap-southeast-1");
            services.AddSingleton<IAmazonSQS>(_ => new AmazonSQSClient(region));
            services.AddSingleton<IProcessingQueueService, SqsProcessingQueueService>();
        }
        else
        {
            services.AddSingleton<IProcessingQueueService, DevelopmentQueueService>();
        }

        var emailProvider = configuration["Email:Provider"] ?? "Development";
        if (string.Equals(emailProvider, "AWS", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(emailProvider, "SES", StringComparison.OrdinalIgnoreCase))
        {
            var region = RegionEndpoint.GetBySystemName(configuration["Email:AwsRegion"] ?? "ap-southeast-1");
            services.AddSingleton<IAmazonSimpleEmailService>(_ => new AmazonSimpleEmailServiceClient(region));
            services.AddScoped<IEmailService, SesEmailService>();
        }
        else
        {
            services.AddScoped<IEmailService, LocalDevelopmentEmailService>();
        }
    }
}
