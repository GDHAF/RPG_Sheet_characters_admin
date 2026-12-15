using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RPG_Sheet_characters_admin.Helpers;
using RPG_Sheet_characters_admin.Models;

namespace RPG_Sheet_characters_admin.Controllers
{
    [Authorize]
    public class FichaController : Controller
    {
        private readonly ScareContext _context;

        public FichaController(ScareContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Ficha(int id)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            using var doc = await CharacterAuthorizationHelper.LoadCharacterJsonAsync(_context, id);
            if (doc == null)
            {
                return NotFound();
            }

            var owner = CharacterAuthorizationHelper.ExtractOwner(doc.RootElement);
            if (!CharacterAuthorizationHelper.CanAccessCharacter(User, owner))
            {
                return Forbid();
            }

            ViewData["PersonagemId"] = id;
            return View("Ficha");
        }
    }
}
