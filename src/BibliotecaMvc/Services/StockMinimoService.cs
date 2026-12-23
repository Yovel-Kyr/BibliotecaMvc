using BibliotecaMvc.Data;
using BibliotecaMvc.Models;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Services;

public class StockMinimoService
{
    private readonly ApplicationDbContext _db;
    public StockMinimoService(ApplicationDbContext db) => _db = db;

    public async Task<int> ObtenerAsync() =>
        await _db.PoliticasInventario.Where(p => p.Id == 1)
            .Select(p => (int?)p.StockMinimo).FirstOrDefaultAsync() ?? 10;

    public async Task GuardarAsync(int valor, string? usuario)
    {
        var politica = await _db.PoliticasInventario.FindAsync(1);
        if (politica is null)
            _db.PoliticasInventario.Add(politica = new PoliticaInventario { Id = 1 });

        politica.StockMinimo = Math.Max(0, valor);
        politica.ActualizadoEn = DateTime.UtcNow;
        politica.ActualizadoPor = usuario;
        await _db.SaveChangesAsync();
    }
}