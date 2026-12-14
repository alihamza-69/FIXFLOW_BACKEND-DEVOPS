using System.ComponentModel.DataAnnotations;
using FixFlow.Domain.Enums;

namespace FixFlow.Application.DTOs;

public record CreateServiceRequestDto(
    [Required, MinLength(4), MaxLength(150)] string Title,
    [Required, MinLength(10), MaxLength(2000)] string Description,
    [Required] Guid CategoryId,
    RequestPriority Priority = RequestPriority.Medium);

public record UpdateServiceRequestDto(
    [Required, MinLength(4), MaxLength(150)] string Title,
    [Required, MinLength(10), MaxLength(2000)] string Description,
    [Required] Guid CategoryId,
    RequestPriority Priority);

public record AssignTechnicianDto(
    [Required] Guid TechnicianId,
    [MaxLength(500)] string? Notes = null);

public record UpdateRequestStatusDto(
    [Required] RequestStatus Status,
    [MaxLength(1000)] string? Remarks = null,
    [MaxLength(2000)] string? ResolutionDetails = null);

public record AddRequestUpdateDto(
    [Required, MinLength(2), MaxLength(1000)] string Remarks,
    RequestStatus? Status = null,
    [MaxLength(2000)] string? ResolutionDetails = null);

public record RequestUpdateDto(
    Guid Id,
    Guid RequestId,
    Guid StaffId,
    string StaffName,
    RequestStatus Status,
    string Remarks,
    DateTime UpdatedAt);

public record StaffAssignmentDto(
    Guid Id,
    Guid RequestId,
    Guid StaffId,
    string StaffName,
    Guid? AssignedById,
    string? AssignedByName,
    string? Notes,
    DateTime AssignedAt);

public record ServiceRequestDto(
    Guid Id,
    Guid UserId,
    string RequesterName,
    Guid CategoryId,
    string CategoryName,
    Guid? AssignedTechnicianId,
    string? AssignedTechnicianName,
    string Title,
    string Description,
    RequestPriority Priority,
    RequestStatus Status,
    string? ResolutionDetails,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record ServiceRequestDetailDto(
    ServiceRequestDto Request,
    IReadOnlyList<StaffAssignmentDto> Assignments,
    IReadOnlyList<RequestUpdateDto> Updates);

public record RequestFilterDto(
    RequestStatus? Status = null,
    RequestPriority? Priority = null,
    Guid? CategoryId = null,
    string? Search = null,
    string? SortBy = "CreatedAt",
    bool SortDesc = true);
