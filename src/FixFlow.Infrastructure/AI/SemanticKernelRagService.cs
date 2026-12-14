using System.Text;
using System.Text.Json;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace FixFlow.Infrastructure.AI;

/// <summary>
/// Implements FixFlow AI Assistant using Microsoft Semantic Kernel and Retrieval-Augmented Generation (RAG).
/// Combines vector similarity retrieval over chunked knowledge documents with RBAC-filtered live request context.
/// </summary>
public sealed class SemanticKernelRagService : IRagAiService
{
    private const int EmbeddingDimensions = 256;
    private readonly IKnowledgeRepository _knowledge;
    private readonly IServiceRequestRepository _requests;
    private readonly ICategoryRepository _categories;
    private readonly IConfiguration _config;
    private readonly ILogger<SemanticKernelRagService> _logger;

    public SemanticKernelRagService(
        IKnowledgeRepository knowledge,
        IServiceRequestRepository requests,
        ICategoryRepository categories,
        IConfiguration config,
        ILogger<SemanticKernelRagService> logger)
    {
        _knowledge = knowledge;
        _requests = requests;
        _categories = categories;
        _config = config;
        _logger = logger;
    }

    public async Task EnsureSeedDocumentsIndexedAsync(CancellationToken ct = default)
    {
        var existing = await _knowledge.GetAllAsync(ct);
        if (existing.Count > 0) return;

        var seedDocs = new[]
        {
            new IngestDocumentDto(
                "How to Submit and Track a Service Request",
                """
                To submit a maintenance or IT service request in FixFlow:
                1. Log in with your Requester account on the FixFlow Mobile App or Web Portal.
                2. Open 'New Request' from your dashboard or navigation menu.
                3. Enter a concise Title (e.g., 'Projector HDMI issue in Lab C-204'), choose one of the six Categories (IT Support, Electrical, Internet, Maintenance, Cleaning, Furniture), select Priority (Low, Medium, High, Critical), and describe the location and symptoms.
                4. Submit the request. It enters the workflow in Pending status.
                5. Track progress in real time from My Requests: Pending -> Assigned -> In Progress -> Resolved -> Closed.
                6. Once a Technician marks your request Resolved, review the resolution details and close the ticket if satisfied.
                """,
                "UserGuide",
                "All"),
            new IngestDocumentDto(
                "FixFlow Request Status Workflow Definitions",
                """
                Every FixFlow service request moves through five official stages:
                - Pending: Submitted by a Requester and waiting for an Administrator to review and assign a technician.
                - Assigned: An Administrator has assigned the request to a qualified Technician/Staff member.
                - In Progress: The assigned Technician has started diagnosing or repairing the issue and is posting work remarks.
                - Resolved: The Technician has completed the repair and documented the resolution details. The Requester can review the fix.
                - Closed: Confirmed complete by the Requester or Administrator; archived in history.
                """,
                "WorkflowPolicy",
                "All"),
            new IngestDocumentDto(
                "IT Support and Network Resolution SOP",
                """
                Standard operating procedure for resolving an IT Support or Internet service request:
                1. Review the assigned ticket description, room/lab number, and priority level (Critical issues target a 2-hour response).
                2. Transition the request status from Assigned to In Progress and add an initial diagnostic remark.
                3. Inspect hardware cabling, projector/PC power, or network switch/Wi-Fi access point logs on site.
                4. Verify connectivity or hardware stability with the requester or lab staff.
                5. Update the request to Resolved with clear root-cause and resolution details so the requester can verify and close it.
                """,
                "TechnicianSOP",
                "All"),
            new IngestDocumentDto(
                "Service Categories and Priority Matrix",
                """
                FixFlow organizes campus and organizational issues into six official categories:
                - IT Support: Computers, projectors, lab workstations, peripherals, and software faults.
                - Electrical: Power outlets, lighting, circuit breakers, UPS units, and wiring.
                - Internet: Wi-Fi dropouts, Ethernet jacks, switches, and network access issues.
                - Maintenance: Doors, locks, plumbing, HVAC/AC units, and structural repairs.
                - Cleaning: Janitorial work, spills, classroom sanitization, and waste removal.
                - Furniture: Desks, chairs, whiteboards, cabinets, and lecture hall seating.
                Priorities: Low (routine), Medium (standard 24h), High (same-day impact), Critical (safety/outage).
                """,
                "Reference",
                "All")
        };

        foreach (var doc in seedDocs)
        {
            await IngestDocumentAsync(doc, ct);
        }
    }

    public async Task<int> IngestDocumentAsync(IngestDocumentDto document, CancellationToken ct = default)
    {
        await _knowledge.DeleteByTitleAsync(document.Title.Trim(), ct);
        var chunks = ChunkText(document.Content, maxWords: 90, overlapWords: 15);
        var entities = new List<KnowledgeDocument>(chunks.Count);

        for (var i = 0; i < chunks.Count; i++)
        {
            var embedding = ComputeEmbedding(chunks[i]);
            entities.Add(new KnowledgeDocument
            {
                Title = document.Title.Trim(),
                SourceType = document.SourceType.Trim(),
                ChunkIndex = i,
                Content = chunks[i],
                EmbeddingJson = JsonSerializer.Serialize(embedding),
                RequiredRole = string.IsNullOrWhiteSpace(document.RequiredRole) ? "All" : document.RequiredRole.Trim(),
                CreatedAt = DateTime.UtcNow
            });
        }

        await _knowledge.AddRangeAsync(entities, ct);
        return entities.Count;
    }

    public async Task<AiResponseDto> AskAsync(
        Guid currentUserId,
        UserRole currentUserRole,
        AiQueryDto query,
        CancellationToken ct = default)
    {
        await EnsureSeedDocumentsIndexedAsync(ct);

        var topK = Math.Clamp(query.TopK, 1, 8);
        var question = query.Question?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(question))
        {
            return new AiResponseDto(
                "Please enter a question about FixFlow workflows, categories, or your authorized requests.",
                "SemanticKernel+RAG",
                [],
                DateTime.UtcNow);
        }

        var queryEmbedding = ComputeEmbedding(question);

        // 1. Vector retrieval over KnowledgeDocuments filtered by role
        var docs = await _knowledge.GetAllAsync(ct);
        var docScored = docs
            .Where(d => d.RequiredRole.Equals("All", StringComparison.OrdinalIgnoreCase) ||
                        d.RequiredRole.Equals(currentUserRole.ToString(), StringComparison.OrdinalIgnoreCase))
            .Select(d =>
            {
                var vec = DeserializeEmbedding(d.EmbeddingJson);
                var score = CosineSimilarity(queryEmbedding, vec);
                return (Title: d.Title, SourceType: d.SourceType, Content: d.Content, Score: score);
            })
            .ToList();

        // 2. RBAC-enforced retrieval over live Categories and authorized ServiceRequests
        var categories = await _categories.GetAllAsync(false, ct);
        var categoryText = "Available service categories: " +
                           string.Join("; ", categories.Select(c => $"{c.Name} ({c.Description})"));
        docScored.Add(("Live Service Categories", "LiveDatabase", categoryText,
            CosineSimilarity(queryEmbedding, ComputeEmbedding(categoryText)) + 0.05));

        Guid? requesterFilter = currentUserRole == UserRole.Requester ? currentUserId : null;
        Guid? techFilter = currentUserRole == UserRole.Technician ? currentUserId : null;
        var authorizedRequests = await _requests.GetAllAsync(requesterFilter, techFilter, ct: ct);

        foreach (var req in authorizedRequests.Take(25))
        {
            var reqSummary =
                $"Request '{req.Title}' | Category: {req.Category?.Name ?? "General"} | Priority: {req.Priority} | Status: {req.Status} | Description: {req.Description}" +
                (string.IsNullOrWhiteSpace(req.ResolutionDetails) ? "" : $" | Resolution: {req.ResolutionDetails}");
            var score = CosineSimilarity(queryEmbedding, ComputeEmbedding(reqSummary));
            docScored.Add(($"Authorized Request: {req.Title}", "AuthorizedRequest", reqSummary, score));
        }

        var topChunks = docScored
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();

        var citations = topChunks
            .Select(c => new AiCitationDto(
                c.Title,
                c.SourceType,
                Math.Round(c.Score, 3),
                c.Content.Length > 220 ? c.Content[..220] + "..." : c.Content))
            .ToList();

        var contextBlock = new StringBuilder();
        foreach (var chunk in topChunks)
        {
            contextBlock.AppendLine($"[{chunk.SourceType} - {chunk.Title}]");
            contextBlock.AppendLine(chunk.Content);
            contextBlock.AppendLine();
        }

        // 3. Semantic Kernel execution (uses OpenAI chat completion if AI:ApiKey is configured, else grounded SK prompt synthesis)
        var (answer, provider) = await GenerateWithSemanticKernelAsync(question, currentUserRole, contextBlock.ToString(), topChunks, ct);

        return new AiResponseDto(answer, provider, citations, DateTime.UtcNow);
    }

    private async Task<(string Answer, string Provider)> GenerateWithSemanticKernelAsync(
        string question,
        UserRole role,
        string context,
        IReadOnlyList<(string Title, string SourceType, string Content, double Score)> topChunks,
        CancellationToken ct)
    {
        var apiKey = _config["AI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        var modelId = _config["AI:ModelId"] ?? "gpt-4o-mini";

        var builder = Kernel.CreateBuilder();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            builder.AddOpenAIChatCompletion(modelId: modelId, apiKey: apiKey);
        }

        var kernel = builder.Build();
        var chat = kernel.Services.GetService(typeof(IChatCompletionService)) as IChatCompletionService;

        if (chat is not null)
        {
            try
            {
                var history = new ChatHistory();
                history.AddSystemMessage(
                    $"You are FixFlow AI Assistant for a {role} user. Answer concisely and accurately ONLY using the provided RAG context. " +
                    "Never invent unauthorized requests or external facts.");
                history.AddUserMessage($"Context:\n{context}\n\nQuestion: {question}");

                var result = await chat.GetChatMessageContentAsync(history, kernel: kernel, cancellationToken: ct);
                if (!string.IsNullOrWhiteSpace(result.Content))
                {
                    return (result.Content.Trim(), $"SemanticKernel ({modelId})");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "External Semantic Kernel LLM call failed; falling back to local grounded RAG synthesis.");
            }
        }

        // Grounded deterministic RAG fallback using retrieved Semantic Kernel context chunks
        var sb = new StringBuilder();
        sb.AppendLine($"Based on FixFlow's retrieved knowledge base for your role ({role}):");
        sb.AppendLine();
        foreach (var chunk in topChunks.Take(3))
        {
            sb.AppendLine($"• **{chunk.Title}** ({chunk.SourceType}): {chunk.Content.Trim()}");
        }
        return (sb.ToString().Trim(), "SemanticKernel + GroundedRAG");
    }

    public static List<string> ChunkText(string text, int maxWords = 90, int overlapWords = 15)
    {
        var words = text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        if (words.Length <= maxWords) return [string.Join(' ', words)];

        var chunks = new List<string>();
        var step = Math.Max(1, maxWords - overlapWords);
        for (var i = 0; i < words.Length; i += step)
        {
            var slice = words.Skip(i).Take(maxWords).ToArray();
            chunks.Add(string.Join(' ', slice));
            if (i + maxWords >= words.Length) break;
        }
        return chunks;
    }

    public static float[] ComputeEmbedding(string text)
    {
        var vec = new float[EmbeddingDimensions];
        var normalized = text.ToLowerInvariant();
        var tokens = normalized.Split([' ', '\r', '\n', '\t', '.', ',', ':', ';', '!', '?', '(', ')', '-', '/'],
            StringSplitOptions.RemoveEmptyEntries);

        foreach (var token in tokens)
        {
            AddHashedFeature(vec, token, 1.0f);
            if (token.Length >= 3)
            {
                for (var i = 0; i <= token.Length - 3; i++)
                {
                    AddHashedFeature(vec, token.Substring(i, 3), 0.5f);
                }
            }
        }

        var norm = MathF.Sqrt(vec.Sum(x => x * x));
        if (norm > 0f)
        {
            for (var i = 0; i < vec.Length; i++) vec[i] /= norm;
        }
        return vec;
    }

    private static void AddHashedFeature(float[] vec, string feature, float weight)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var ch in feature)
            {
                hash ^= ch;
                hash *= 16777619;
            }
            var idx = (int)(hash % (uint)vec.Length);
            vec[idx] += weight;
        }
    }

    private static float[] DeserializeEmbedding(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<float[]>(json) ?? new float[EmbeddingDimensions];
        }
        catch
        {
            return new float[EmbeddingDimensions];
        }
    }

    public static double CosineSimilarity(float[] a, float[] b)
    {
        var len = Math.Min(a.Length, b.Length);
        if (len == 0) return 0;
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < len; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom == 0 ? 0 : dot / denom;
    }
}
