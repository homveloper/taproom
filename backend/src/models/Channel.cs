using System.ComponentModel.DataAnnotations;

namespace Taproom.Models;

public class Channel
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    public HashSet<string> ActiveUsers { get; set; } = new();
}