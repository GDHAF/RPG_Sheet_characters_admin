using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using RPG_Sheet_characters_admin.Helpers;
using RPG_Sheet_characters_admin.Models;
using System.Diagnostics;
using System.Security.Claims;

namespace RPG_Sheet_characters_admin.Controllers
{
    public class LoginController : Controller
    {
        private readonly ScareContext _context;
        private readonly ILogger<LoginController> _logger;
        private readonly PasswordHasher<UsuarioModel> _hasher = new();

        public LoginController(ScareContext context, ILogger<LoginController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View("Login", new LoginModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login(LoginModel model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var user = await _context.Usuarios.FirstOrDefaultAsync(u => u.Usuario == model.Usuario);

                if (user == null || !VerifyPasswordSafely(user, model.Senha))
                {
                    ModelState.AddModelError(string.Empty, "Usuário ou senha inválidos.");
                    return View(model);
                }

                var role = string.Equals(user.Tipo?.Trim(), CharacterAuthorizationHelper.RoleMestre, StringComparison.OrdinalIgnoreCase)
                    ? CharacterAuthorizationHelper.RoleMestre
                    : CharacterAuthorizationHelper.RoleJogador;

                var claims = new List<Claim>
                {
                    new(ClaimTypes.Name, user.Usuario),
                    new(ClaimTypes.Email, user.Email ?? string.Empty),
                    new(ClaimTypes.Role, role)
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = false,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity),
                    authProperties);

                return RedirectToAction("Listagem", "Agentes");
            }
            catch (Exception ex)
            {
                var baseEx = ex.GetBaseException();
                var traceId = HttpContext.TraceIdentifier;
                _logger.LogError(
                    ex,
                    "Erro ao autenticar o usuário {Usuario} (TraceId: {TraceId}). Tipo: {ExceptionType}, Detalhe: {Detail}",
                    model.Usuario,
                    traceId,
                    baseEx.GetType().FullName,
                    baseEx.Message);
                ModelState.AddModelError(string.Empty, $"Não foi possível realizar o login no momento. Tente novamente. (Ref: {traceId})");
                return View(model);
            }
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Register(RegisterModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ShowRegister = true;
                return View("Login", new LoginModel());
            }

            try
            {
                var exist = await _context.Usuarios.AnyAsync(u => u.Usuario == model.Usuario || u.Email == model.Email);

                if (exist)
                {
                    ModelState.AddModelError(string.Empty, "Usuário ou e-mail já cadastrado.");
                    ViewBag.ShowRegister = true;
                    return View("Login", new LoginModel());
                }

                var senhaHash = _hasher.HashPassword(null!, model.Senha);

                var parametros = new[]
                {
                    PostgresParamHelper.Create("p_email", NpgsqlDbType.Varchar, model.Email),
                    PostgresParamHelper.Create("p_senha", NpgsqlDbType.Varchar, senhaHash),
                    PostgresParamHelper.Create("p_usuario", NpgsqlDbType.Varchar, model.Usuario)
                };

                await _context.Database.ExecuteSqlRawAsync(
                    "CALL sp_signup(@p_email, @p_senha, @p_usuario)", parametros
                );

                TempData["Mensagem"] = "Cadastro realizado! Faça login para continuar.";

                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao cadastrar agente {Usuario}.", model.Usuario);
                ModelState.AddModelError(string.Empty, "Não foi possível concluir o alistamento. Tente novamente.");
                ViewBag.ShowRegister = true;
                return View("Login", new LoginModel());
            }
        }

        private bool VerifyPasswordSafely(UsuarioModel user, string providedPassword)
        {
            if (string.IsNullOrWhiteSpace(user.Senha))
            {
                return false;
            }

            try
            {
                return _hasher.VerifyHashedPassword(user, user.Senha, providedPassword) != PasswordVerificationResult.Failed;
            }
            catch (FormatException ex)
            {
                // Evita HTTP 500 caso haja registro legado com hash fora do formato Identity.
                _logger.LogWarning(ex, "Formato de hash de senha inválido para o usuário {Usuario}.", user.Usuario);
                return false;
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", new LoginModel());
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View("Error", new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}



