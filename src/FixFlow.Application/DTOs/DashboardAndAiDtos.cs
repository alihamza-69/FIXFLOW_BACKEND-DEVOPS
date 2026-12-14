using FixFlow.Domain.Enums;

namespace FixFlow.Application.DTOs;

public record DashboardStatsDto(
    int TotalRequests,
    int PendingCount,
    int AssignedCount,
    int InProgressCount,
    int ResolvedCount,
    int ClosedCount,
    int CriticalCount,
    int ActiveTechnicians,
    double ResolutionRatePercent,
    IReadOnlyList<CategoryStatDto> ByCategory,
    IReadOnlyList<StatusStatDto> ByStatus,
    IReadOnlyList<PriorityStatDto> ByPriority,
    DateTime GeneratedAtUtc);

public record CategoryStatDto(string CategoryName, int Count);
public record StatusStatDto(RequestStatus Status, string Label, int Count);
public record PriorityStatDto(RequestPriority Priority, string Label, int Count);

public record NotificationDto(
    Guid Id,
    Guid UserId,
    Guid? RequestId,
    string Title,
    string Message,
    bool IsRead,
    DateTime CreatedAt);

public record AiQueryDto(
    string Question,
    int TopK = 4);

public record AiCitationDto(
    string Title,
    string SourceType,
    double Score,
    string Snippet);

public record AiResponseDto(
    string Answer,
    string Provider,
    IReadOnlyList<AiCitationDto> Citations,
    DateTime GeneratedAtUtc);

public record IngestDocumentDto(
    string Title,
    string Content,
    string SourceType = "Documentation",
    string RequiredRole = "All");
