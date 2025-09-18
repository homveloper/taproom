using System.ComponentModel.DataAnnotations;

namespace Taproom.Models;

public class UserSession
{
    [Required]
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Nickname { get; set; } = string.Empty;

    [StringLength(50)]
    public string? CurrentChannelId { get; set; }

    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    public string? LastSeenStreamId { get; set; }

    public string? ConnectionId { get; set; }
}