using System.ComponentModel.DataAnnotations;

namespace Taproom.Models;

public class Message
{
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string ChannelId { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Nickname { get; set; } = string.Empty;

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Content { get; set; } = string.Empty;

    [Required]
    public MessageType Type { get; set; } = MessageType.User;

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}