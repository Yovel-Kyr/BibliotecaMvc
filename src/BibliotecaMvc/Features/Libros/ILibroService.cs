using Microsoft.AspNetCore.Mvc.Rendering;

namespace BibliotecaMvc.Features.Libros;

public enum RestoreResult { Ok, NoEncontrado, IsbnDuplicado, AutorEliminado, AutorInactivo }

public record LibroQuery(string? Search, int? AutorId, string? Sort, int Page, int PageSize, bool SoloActivos = false);

public interface ILibroService
{
    Task<PaginatedList<Libro>> ListAsync(LibroQuery query);
    Task<Libro?> GetAsync(int id);
    Task<Libro> CreateAsync(LibroInput input);
    Task<bool> UpdateAsync(int id, LibroInput input);

    Task<bool> ActivarAsync(int id);

    Task<bool> DeleteAsync(int id);
    Task<ResumenEliminacion> DeleteManyAsync(IEnumerable<int> ids);

    Task<List<Libro>> ListDeletedAsync();

    Task<RestoreResult> RestoreAsync(int id);

    /// <summary>DELETE físico; solo afecta a libros en la papelera.</summary>
    Task<bool> EliminarPermanenteAsync(int id);

    Task<Dictionary<string, string>> ValidateBusinessRulesAsync(LibroInput input, int? excludeId);

    Task<SelectList> AutoresSelectListAsync(int? selectedId = null, bool soloActivos = true);
}