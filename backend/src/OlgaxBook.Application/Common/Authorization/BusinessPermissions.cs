using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Common.Authorization;

/// <summary>
/// Canonical named authorization policy constants matching architecture decision D2.
/// </summary>
public static class BusinessPermissions
{
    public const string BusinessAccess = "business.access";
    public const string BusinessManage = "business.manage";
    public const string MembersManage = "members.manage";
    public const string OwnersManage = "owners.manage";
    public const string CatalogManage = "catalog.manage";
    public const string CustomersManage = "customers.manage";
    public const string AppointmentsAccess = "appointments.access";
    public const string AppointmentsManage = "appointments.manage";
    public const string AppointmentsManageAll = "appointments.manage_all";
    public const string PaymentsRecord = "payments.record";
    public const string PaymentsRefund = "payments.refund";
    public const string AnalyticsView = "analytics.view";
}

/// <summary>
/// Evaluates the approved D2 role-to-permission matrix for Owner, Admin, and Staff.
/// Unknown permissions fail closed (return false).
/// </summary>
public static class BusinessPermissionMatrix
{
    private static readonly HashSet<string> OwnerPermissions = new(StringComparer.Ordinal)
    {
        BusinessPermissions.BusinessAccess,
        BusinessPermissions.BusinessManage,
        BusinessPermissions.MembersManage,
        BusinessPermissions.OwnersManage,
        BusinessPermissions.CatalogManage,
        BusinessPermissions.CustomersManage,
        BusinessPermissions.AppointmentsAccess,
        BusinessPermissions.AppointmentsManage,
        BusinessPermissions.AppointmentsManageAll,
        BusinessPermissions.PaymentsRecord,
        BusinessPermissions.PaymentsRefund,
        BusinessPermissions.AnalyticsView
    };

    private static readonly HashSet<string> AdminPermissions = new(StringComparer.Ordinal)
    {
        BusinessPermissions.BusinessAccess,
        BusinessPermissions.BusinessManage,
        BusinessPermissions.MembersManage,
        BusinessPermissions.CatalogManage,
        BusinessPermissions.CustomersManage,
        BusinessPermissions.AppointmentsAccess,
        BusinessPermissions.AppointmentsManage,
        BusinessPermissions.AppointmentsManageAll,
        BusinessPermissions.PaymentsRecord,
        BusinessPermissions.PaymentsRefund,
        BusinessPermissions.AnalyticsView
    };

    private static readonly HashSet<string> StaffPermissions = new(StringComparer.Ordinal)
    {
        BusinessPermissions.BusinessAccess,
        BusinessPermissions.AppointmentsAccess,
        BusinessPermissions.AppointmentsManage
    };

    public static bool HasPermission(BusinessRole role, string permission)
    {
        if (string.IsNullOrWhiteSpace(permission))
        {
            return false;
        }

        return role switch
        {
            BusinessRole.Owner => OwnerPermissions.Contains(permission),
            BusinessRole.Admin => AdminPermissions.Contains(permission),
            BusinessRole.Staff => StaffPermissions.Contains(permission),
            _ => false
        };
    }
}
