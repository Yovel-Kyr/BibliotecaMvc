using Microsoft.AspNetCore.Identity;

namespace BibliotecaMvc.Features.Account;

public enum EstadoLogin { Ok, Invalido, Bloqueado }

public record ResultadoLogin(EstadoLogin Estado, ApplicationUser? User, string Motivo);

/// <summary>Casos de uso de registro y verificación de credenciales (sin SignInManager).</summary>
public class AuthService
{
    private readonly UserManager<ApplicationUser> _users;

    public AuthService(UserManager<ApplicationUser> users) => _users = users;

    public async Task<(IdentityResult Resultado, ApplicationUser User)> RegistrarAsync(
        string email, string password, string nombreCompleto)
    {
        var user = new ApplicationUser { UserName = email, Email = email, NombreCompleto = nombreCompleto };
        var result = await _users.CreateAsync(user, password);
        if (result.Succeeded) await _users.AddToRoleAsync(user, "User");
        return (result, user);
    }

    public async Task<ResultadoLogin> ValidarCredencialesAsync(string email, string password)
    {
        var user = await _users.FindByEmailAsync(email) ?? await _users.FindByNameAsync(email);
        if (user is null) return new(EstadoLogin.Invalido, null, "usuario inexistente");

        if (await _users.IsLockedOutAsync(user)) return new(EstadoLogin.Bloqueado, null, "cuenta bloqueada");

        if (await _users.CheckPasswordAsync(user, password))
        {
            await _users.ResetAccessFailedCountAsync(user);
            return new(EstadoLogin.Ok, user, "token emitido");
        }

        await _users.AccessFailedAsync(user);
        return await _users.IsLockedOutAsync(user)
            ? new(EstadoLogin.Bloqueado, null, "cuenta bloqueada")
            : new(EstadoLogin.Invalido, null, "contraseña incorrecta");
    }
}
