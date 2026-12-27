namespace BibliotecaMvc.Security;

public static class SesionConstantes
{
    public const string Sid = "sid";

    public static readonly TimeSpan DuracionCookie = TimeSpan.FromHours(8);

    public const string EsquemaHibrido = "CookieOJwt";
    public const string PoliticaLogin = "login";
}