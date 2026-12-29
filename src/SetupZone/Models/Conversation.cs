using System.ComponentModel.DataAnnotations;

namespace SetupZone.Models;

public class Conversation
{
    public int Id { get; set; }
    public required string CustomerId { get; set; }
    [MaxLength(80)] public string Title { get; set; } = "New conversation";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ChatMessage> Messages { get; set; } = [];
}

// Store one complete exchange per row so the question and answer are saved together.
public class ChatMessage
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    [MaxLength(400)] public required string Question { get; set; }
    public required string AnswerJson { get; set; }
    public required string ContextJson { get; set; }
    public DateTimeOffset SentAt { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(16)] public string? CartDecision { get; set; }
}
