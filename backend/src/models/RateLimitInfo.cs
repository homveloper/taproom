using System.ComponentModel.DataAnnotations;

namespace Taproom.Models;

public class RateLimitInfo
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    public int TokenCount { get; set; }

    public DateTime LastRefill { get; set; } = DateTime.UtcNow;

    public List<DateTime> RecentMessages { get; set; } = new();

    public Dictionary<string, int> DuplicateCount { get; set; } = new();
}