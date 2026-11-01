namespace HotelRental.Application.Security;

public static class Roles
{
    public const string SuperAdministrator = "SuperAdministrator";
    public const string HotelAdministrator = "HotelAdministrator";
    public const string AccountsUser = "AccountsUser";
    public const string InvoiceApprover = "InvoiceApprover";
    public const string ReadOnlyUser = "ReadOnlyUser";
    public const string Auditor = "Auditor";

    public static readonly IReadOnlyList<string> All =
        [SuperAdministrator, HotelAdministrator, AccountsUser, InvoiceApprover, ReadOnlyUser, Auditor];
}

public static class Permissions
{
    public const string DashboardView = "Dashboard.View";
    public const string MasterDataView = "MasterData.View";
    public const string MasterDataManage = "MasterData.Manage";
    public const string ElectricityEnter = "Electricity.Enter";
    public const string ElectricityApprove = "Electricity.Approve";
    public const string InvoicesView = "Invoices.View";
    public const string InvoicesManage = "Invoices.Manage";
    public const string InvoicesApprove = "Invoices.Approve";
    public const string BillingRun = "Billing.Run";
    public const string SchedulerView = "Scheduler.View";
    public const string SchedulerManage = "Scheduler.Manage";
    public const string EmailView = "Email.View";
    public const string EmailManage = "Email.Manage";
    public const string ConfigurationManage = "Configuration.Manage";
    public const string AuditView = "Audit.View";
    public const string ReportsView = "Reports.View";
    public const string UsersManage = "Users.Manage";
    public const string ImportsRun = "Imports.Run";

    public static readonly IReadOnlyList<string> All =
    [
        DashboardView, MasterDataView, MasterDataManage, ElectricityEnter, ElectricityApprove,
        InvoicesView, InvoicesManage, InvoicesApprove, BillingRun, SchedulerView, SchedulerManage,
        EmailView, EmailManage, ConfigurationManage, AuditView, ReportsView, UsersManage, ImportsRun
    ];

    private static readonly IReadOnlyDictionary<string, string[]> RolePermissions = new Dictionary<string, string[]>
    {
        [Roles.SuperAdministrator] = [.. All],
        [Roles.HotelAdministrator] = [.. All],
        [Roles.AccountsUser] =
        [
            DashboardView, MasterDataView, ElectricityEnter, InvoicesView, InvoicesManage,
            SchedulerView, EmailView, ReportsView
        ],
        [Roles.InvoiceApprover] =
        [
            DashboardView, MasterDataView, ElectricityApprove, InvoicesView, InvoicesApprove, ReportsView
        ],
        [Roles.ReadOnlyUser] = [DashboardView, MasterDataView, InvoicesView, SchedulerView, EmailView, ReportsView],
        [Roles.Auditor] = [DashboardView, MasterDataView, InvoicesView, SchedulerView, EmailView, ReportsView, AuditView],
    };

    public static IReadOnlyList<string> ForRoles(IEnumerable<string> roles) =>
        roles.SelectMany(role => RolePermissions.TryGetValue(role, out var permissions) ? permissions : [])
            .Distinct()
            .Order()
            .ToList();

    public static IReadOnlyList<string> RolesWith(string permission) =>
        RolePermissions.Where(pair => pair.Value.Contains(permission)).Select(pair => pair.Key).ToList();
}
