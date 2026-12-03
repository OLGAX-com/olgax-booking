using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Domain.Modules.Platform.Entities;

public class Business : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public string TimeZone { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;

    public ICollection<BusinessMembership> Memberships { get; set; } = new List<BusinessMembership>();
    public ICollection<BusinessInvitation> Invitations { get; set; } = new List<BusinessInvitation>();
    public ICollection<Service> Services { get; set; } = new List<Service>();
    public ICollection<StaffMember> StaffMembers { get; set; } = new List<StaffMember>();
    public ICollection<BusinessCustomer> BusinessCustomers { get; set; } = new List<BusinessCustomer>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<BusinessOperatingHours> OperatingHours { get; set; } = new List<BusinessOperatingHours>();
    public ICollection<BusinessHoliday> Holidays { get; set; } = new List<BusinessHoliday>();
    public ICollection<BusinessSetting> Settings { get; set; } = new List<BusinessSetting>();
    public ICollection<BusinessAuditLog> AuditLogs { get; set; } = new List<BusinessAuditLog>();
}

