using BibliotecaMvc.Models;
using BibliotecaMvc.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BibliotecaMvc.Services;

public enum RestoreResult { Ok, NoEncontrado, IsbnDuplicado, AutorEliminado }

public record LibroQuery(string? Search, int? AutorId, string? Sort, int Page, int PageSize);

public interface ILibroService
{
    Task<PaginatedList<Libro>> ListAsync(LibroQuery query);
    Task<Libro?> GetAsync(int id);
    Task<Libro> CreateAsync(LibroInput input);
    Task<bool> UpdateAsync(int id, LibroInput input);
    Task<bool> DeleteAsync(int id);

    Task<List<Libro>> ListDeletedAsync();

    Task<RestoreResult> RestoreAsync(int id);

    Task<Dictionary<string, string>> ValidateBusinessRulesAsync(LibroInput input, int? excludeId);

    Task<SelectList> AutoresSelectListAsync(int? selectedId = null);
}
