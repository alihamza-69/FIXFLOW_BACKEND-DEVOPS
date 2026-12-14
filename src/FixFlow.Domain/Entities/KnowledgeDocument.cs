namespace FixFlow.Domain.Entities;

public class KnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string SourceType { get; set; } = "Documentation";
    public int ChunkIndex { get; set; }
    public string Content { get; set; } = string.Empty;
    public string EmbeddingJson { get; set; } = "[]";
    public string RequiredRole { get; set; } = "All";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
