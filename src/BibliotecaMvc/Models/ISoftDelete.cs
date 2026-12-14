namespace BibliotecaMvc.Models;

public interface ISoftDelete
{
    bool Eliminado { get; set; }
    DateTime? EliminadoEn { get; set; }
}
