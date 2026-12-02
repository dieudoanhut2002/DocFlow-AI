namespace DocFlowAI.Shared.Constants;

public static class SystemConstants
{
    public const string ApplicationIdentityKey = "DocFlowAI";
    public const string ApplicationName = "DocFlow AI";
    public const string SchemaVersion = "1.0.0";
    public const string DefaultCurrency = "VND";
    public const string DefaultCulture = "vi-VN";
    public const string TenantIdClaimType = "tenant_id";
    public const string TenantCodeClaimType = "tenant_code";
    public const string PermissionClaimType = "permission";
    public const string IsSystemAdminClaimType = "is_system_admin";
}

public static class RoleNames
{
    public const string SystemAdmin = "SystemAdmin";
    public const string TenantOwner = "TenantOwner";
    public const string TenantAdmin = "TenantAdmin";
    public const string Accountant = "Accountant";
    public const string ProcurementManager = "ProcurementManager";
    public const string DocumentOperator = "DocumentOperator";
    public const string Approver = "Approver";
    public const string Auditor = "Auditor";
    public const string ReadOnly = "ReadOnly";

    public static readonly IReadOnlyList<string> TenantRoles =
    [
        TenantOwner,
        TenantAdmin,
        Accountant,
        ProcurementManager,
        DocumentOperator,
        Approver,
        Auditor,
        ReadOnly
    ];
}

public static class Permissions
{
    public const string DashboardView = "Dashboard.View";

    public const string DocumentsView = "Documents.View";
    public const string DocumentsUpload = "Documents.Upload";
    public const string DocumentsEdit = "Documents.Edit";
    public const string DocumentsDelete = "Documents.Delete";
    public const string DocumentsExport = "Documents.Export";
    public const string DocumentsRetry = "Documents.Retry";
    public const string DocumentsResolveDuplicates = "Documents.ResolveDuplicates";

    public const string ValidationManage = "Validation.Manage";

    public const string SuppliersView = "Suppliers.View";
    public const string SuppliersManage = "Suppliers.Manage";

    public const string ProcurementView = "Procurement.View";
    public const string ProcurementManage = "Procurement.Manage";
    public const string MatchingExecute = "Matching.Execute";

    public const string ApprovalsView = "Approvals.View";
    public const string ApprovalsAct = "Approvals.Act";
    public const string WorkflowConfigure = "Workflow.Configure";

    public const string ReportsView = "Reports.View";
    public const string ReportsExport = "Reports.Export";

    public const string UsersView = "Users.View";
    public const string UsersManage = "Users.Manage";
    public const string RolesManage = "Roles.Manage";
    public const string CompanyManage = "Company.Manage";
    public const string SubscriptionManage = "Subscription.Manage";
    public const string AuditLogsView = "AuditLogs.View";

    public const string SystemAdminAccess = "SystemAdmin.Access";

    public static readonly IReadOnlyList<(string Code, string Module, string Description)> All =
    [
        (DashboardView, "Dashboard", "View executive dashboard and metrics"),
        (DocumentsView, "Documents", "View documents, OCR results, and extracted fields"),
        (DocumentsUpload, "Documents", "Upload and import documents"),
        (DocumentsEdit, "Documents", "Edit document metadata and manually correct extracted fields"),
        (DocumentsDelete, "Documents", "Delete or archive documents"),
        (DocumentsExport, "Documents", "Export documents and download originals"),
        (DocumentsRetry, "Documents", "Reprocess failed documents"),
        (DocumentsResolveDuplicates, "Documents", "Review and resolve duplicate candidates"),
        (ValidationManage, "Validation", "Configure validation rules"),
        (SuppliersView, "Suppliers", "View suppliers"),
        (SuppliersManage, "Suppliers", "Create, edit, deactivate, and import suppliers"),
        (ProcurementView, "Procurement", "View purchase orders, goods receipts, and matching"),
        (ProcurementManage, "Procurement", "Create and manage purchase orders and goods receipts"),
        (MatchingExecute, "Procurement", "Run three-way matching and resolve discrepancies"),
        (ApprovalsView, "Approvals", "View approval inbox and history"),
        (ApprovalsAct, "Approvals", "Approve, reject, return, or delegate approval requests"),
        (WorkflowConfigure, "Workflow", "Configure approval workflows and steps"),
        (ReportsView, "Reports", "View analytical reports"),
        (ReportsExport, "Reports", "Export reports to Excel and PDF"),
        (UsersView, "Administration", "View company users and invitations"),
        (UsersManage, "Administration", "Invite, activate, deactivate, and assign user roles"),
        (RolesManage, "Administration", "Manage roles and permission assignments"),
        (CompanyManage, "Administration", "Manage company profile and tenant settings"),
        (SubscriptionManage, "Subscription", "Manage tenant subscription and billing"),
        (AuditLogsView, "Security", "View immutable audit logs"),
        (SystemAdminAccess, "SystemAdmin", "Platform-level administration across tenants")
    ];
}
