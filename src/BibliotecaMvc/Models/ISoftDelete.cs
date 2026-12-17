namespace BibliotecaMvc.Models;

public interface ISoftDelete
{
    EstadoRegistro Estado { get; set; }
    DateTime? EliminadoEn { get; set; }
}
