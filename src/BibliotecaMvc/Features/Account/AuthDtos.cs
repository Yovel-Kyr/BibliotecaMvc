using System.ComponentModel.DataAnnotations;

namespace BibliotecaMvc.Features.Account;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record LoginResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc, string Email, string[] Roles);
