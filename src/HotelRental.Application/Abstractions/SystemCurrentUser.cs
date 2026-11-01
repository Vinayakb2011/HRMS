using HotelRental.Application.Abstractions;

namespace HotelRental.Application.Abstractions;

/// <summary>Identity used by background processing, where no HTTP user exists.</summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string? IpAddress => null;
    public string? CorrelationId { get; set; }
    public string Source { get; set; } = "System";
    public Guid? SchedulerExecutionId { get; set; }

    public bool IsInRole(string role) => false;
}
