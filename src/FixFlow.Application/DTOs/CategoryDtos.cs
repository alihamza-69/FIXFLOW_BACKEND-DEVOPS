using System.ComponentModel.DataAnnotations;

namespace FixFlow.Application.DTOs;

public record CategoryDto(
    Guid Id,
    string Name,
    string Description,
    bool IsActive,
    DateTime CreatedAt);

public record CreateCategoryDto(
    [Required, MinLength(2), MaxLength(80)] string Name,
    [MaxLength(300)] string Description);

public record UpdateCategoryDto(
    [Required, MinLength(2), MaxLength(80)] string Name,
    [MaxLength(300)] string Description,
    bool IsActive);
