using FixFlow.Application.Common;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Exceptions;

namespace FixFlow.Application.Services;

public sealed class CategoryService
{
    private readonly ICategoryRepository _categories;
    private readonly ICacheService _cache;

    public CategoryService(ICategoryRepository categories, ICacheService cache)
    {
        _categories = categories;
        _cache = cache;
    }

    public Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var key = includeInactive ? CacheKeys.CategoriesAll : CacheKeys.CategoriesActive;
        return _cache.GetOrCreateAsync(key, CacheKeys.CategoryTtl, async token =>
        {
            var items = await _categories.GetAllAsync(includeInactive, token);
            return (IReadOnlyList<CategoryDto>)items.Select(ToDto).ToList();
        }, ct);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto, CancellationToken ct = default)
    {
        var trimmed = dto.Name.Trim();
        var existing = await _categories.GetByNameAsync(trimmed, ct);
        if (existing is not null)
        {
            throw new ConflictException($"Category '{trimmed}' already exists.");
        }

        var category = new Category
        {
            Name = trimmed,
            Description = dto.Description.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _categories.AddAsync(category, ct);
        InvalidateCategoryCache();
        return ToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryDto dto, CancellationToken ct = default)
    {
        var category = await _categories.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Category {id} not found.");

        category.Name = dto.Name.Trim();
        category.Description = dto.Description.Trim();
        category.IsActive = dto.IsActive;

        await _categories.UpdateAsync(category, ct);
        InvalidateCategoryCache();
        return ToDto(category);
    }

    private void InvalidateCategoryCache()
    {
        _cache.Remove(CacheKeys.CategoriesActive);
        _cache.Remove(CacheKeys.CategoriesAll);
        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);
    }

    private static CategoryDto ToDto(Category c) =>
        new(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt);
}
