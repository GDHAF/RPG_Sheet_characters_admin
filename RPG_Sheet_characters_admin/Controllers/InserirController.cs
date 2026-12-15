using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using RPG_Sheet_characters_admin.Dto;
using RPG_Sheet_characters_admin.Helpers;
using RPG_Sheet_characters_admin.Models;
using System.Data;

namespace RPG_Sheet_characters_admin.Controllers
{
    [Authorize]
    public class InserirController : Controller
    {
        private readonly ScareContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<InserirController> _logger;

        public InserirController(
            ScareContext context,
            IWebHostEnvironment environment,
            ILogger<InserirController> logger)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
        }

        // Atualização de personagem com proteção contra SQL Injection e verificação de posse/Mestre
        [HttpPut("atualizar/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AtualizarPersonagem(int id, [FromBody] AtualizarPersonagemDto? dto)
        {
            if (dto == null || id <= 0 || id != dto.Id)
            {
                return BadRequest("Os dados fornecidos são inválidos ou os IDs não coincidem.");
            }

            try
            {
                using var doc = await CharacterAuthorizationHelper.LoadCharacterJsonAsync(_context, id);
                if (doc == null)
                {
                    return NotFound(new { mensagem = "Personagem não encontrado." });
                }

                var owner = CharacterAuthorizationHelper.ExtractOwner(doc.RootElement);
                if (!CharacterAuthorizationHelper.CanAccessCharacter(User, owner))
                {
                    return Forbid();
                }

                string imageName = dto.ImageName;
                if (dto.ImageData != null && dto.ImageData.Length > 0)
                {
                    if (!ImageValidationHelper.TryValidate(dto.ImageData, out var imgError))
                    {
                        return BadRequest(new { mensagem = imgError });
                    }

                    imageName = ImageValidationHelper.SanitizeFileName(dto.ImageName);
                }

                // Configurando estritamente todos os parâmetros conforme a assinatura da procedure PostgreSQL
                var parametros = new[]
                {
                    PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, dto.Id),
                    PostgresParamHelper.Create("p_nome", NpgsqlDbType.Varchar, dto.Nome),
                    PostgresParamHelper.Create("p_cod_agente", NpgsqlDbType.Varchar, null),
                    PostgresParamHelper.Create("p_nivel_fis", NpgsqlDbType.Integer, dto.NivelFis),
                    PostgresParamHelper.Create("p_nivel_psi", NpgsqlDbType.Integer, dto.NivelPsi),
                    PostgresParamHelper.Create("p_origem", NpgsqlDbType.Varchar, dto.Origem),
                    PostgresParamHelper.Create("p_idade", NpgsqlDbType.Integer, dto.Idade),
                    PostgresParamHelper.Create("p_classe", NpgsqlDbType.Varchar, dto.Classe),
                    PostgresParamHelper.Create("p_patente", NpgsqlDbType.Varchar, dto.Patente),
                    PostgresParamHelper.Create("p_equipe", NpgsqlDbType.Varchar, null),
                    PostgresParamHelper.Create("p_estatus", NpgsqlDbType.Varchar, null),

                    // personagem_info
                    PostgresParamHelper.Create("p_descricao", NpgsqlDbType.Text, dto.Descricao),
                    PostgresParamHelper.Create("p_historia", NpgsqlDbType.Text, dto.Historia),
                    PostgresParamHelper.Create("p_notes", NpgsqlDbType.Text, dto.Notes),
                    PostgresParamHelper.Create("p_infra", NpgsqlDbType.Text, null),
                    PostgresParamHelper.Create("p_armadura", NpgsqlDbType.Varchar, dto.Armadura),
                    PostgresParamHelper.Create("p_arma", NpgsqlDbType.Varchar, dto.Arma),
                    PostgresParamHelper.Create("p_def_arma", NpgsqlDbType.Integer, dto.DefArma),
                    PostgresParamHelper.Create("p_alcance", NpgsqlDbType.Integer, dto.Alcance),
                    PostgresParamHelper.Create("p_esquivar", NpgsqlDbType.Varchar, dto.Esquivar),
                    PostgresParamHelper.Create("p_atacar", NpgsqlDbType.Varchar, dto.Atacar),
                    PostgresParamHelper.Create("p_interromper", NpgsqlDbType.Varchar, dto.Interromper),
                    PostgresParamHelper.Create("p_dano", NpgsqlDbType.Varchar, dto.Dano),
                    PostgresParamHelper.Create("p_oficios", NpgsqlDbType.Text, dto.Oficios),
                    PostgresParamHelper.Create("p_proficiencias", NpgsqlDbType.Text, dto.Proficiencias),
                    PostgresParamHelper.Create("p_image_name", NpgsqlDbType.Varchar, imageName),
                    PostgresParamHelper.Create("p_image_data", NpgsqlDbType.Bytea, dto.ImageData),

                    // Serialização das listas em JSONB para o PostgreSQL interpretar via jsonb_array_elements
                    PostgresParamHelper.Jsonb("p_pericias", dto.Pericias?.Select(x => new { pericia = x.Pericia, outros = x.Outros, treinado = x.Treinado })),
                    PostgresParamHelper.Jsonb("p_recursos_vitais", dto.RecursosVitais?.Select(x => new { tipo_recurso = x.TipoRecurso, maximo = x.Maximo, atual = x.Atual })),
                    PostgresParamHelper.Jsonb("p_atributos", dto.Atributos?.Select(x => new { atributo = x.Atributo, pontos = x.Pontos })),
                    PostgresParamHelper.Jsonb("p_ataques", dto.Ataques?.Select(x => new { categoria = x.Categoria, tipo = x.Tipo, bonus = x.Bonus, extra = x.Extra })),
                    PostgresParamHelper.Jsonb("p_emocoes", dto.Emocoes?.Select(x => new { emocao = x.Emocao, ranking = x.Ranking })),
                    PostgresParamHelper.Jsonb("p_sanidade", dto.Sanidade?.Select(x => new { situacao = x.Situacao, nivel = x.Nivel }))
                };

                await _context.Database.ExecuteSqlRawAsync(
                    "CALL sp_atualizar_personagem(@p_id_personagem, @p_nome, @p_cod_agente, @p_nivel_fis, @p_nivel_psi, @p_origem, @p_idade, @p_classe, @p_patente, @p_equipe, @p_estatus, " +
                    "@p_descricao, @p_historia, @p_notes, @p_infra, @p_armadura, @p_arma, @p_def_arma, @p_alcance, @p_esquivar, @p_atacar, @p_interromper, @p_dano, " +
                    "@p_oficios, @p_proficiencias, @p_image_name, @p_image_data, @p_pericias, @p_recursos_vitais, @p_atributos, @p_ataques, @p_emocoes, @p_sanidade)",
                    parametros);

                return NoContent();
            }
            catch (PostgresException ex) when (ex.SqlState == "P0001")
            {
                _logger.LogWarning(ex, "Personagem {PersonagemId} não encontrado ao atualizar via DTO.", id);
                return NotFound(new { mensagem = "Personagem não encontrado." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha crítica ao atualizar ficha {PersonagemId} pelo usuário {Usuario}.", id, User.Identity?.Name);
                return StatusCode(500, new { mensagem = "Falha crítica ao executar a atualização da ficha." });
            }
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("CriarFicha", new CriarFichaModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CriarFichaModel model)
        {
            if (!ModelState.IsValid)
            {
                return View("CriarFicha", model);
            }

            // Definição e validação da Imagem
            string imageName = "Gamma_Future_Simbolo.png";
            byte[]? image = null;

            if (model.Imagem != null && model.Imagem.Length > 0)
            {
                if (model.Imagem.Length > ImageValidationHelper.MaxImageBytes)
                {
                    ModelState.AddModelError(string.Empty, "A imagem excede o limite máximo permitido de 5 MB.");
                    return View("CriarFicha", model);
                }

                imageName = ImageValidationHelper.SanitizeFileName(model.Imagem.FileName, imageName);

                using (var memoryStream = new MemoryStream())
                {
                    await model.Imagem.CopyToAsync(memoryStream);
                    image = memoryStream.ToArray();
                }

                if (!ImageValidationHelper.TryValidate(image, out var imgError))
                {
                    ModelState.AddModelError(string.Empty, imgError);
                    return View("CriarFicha", model);
                }
            }
            else
            {
                var defaultImagePath = Path.Combine(
                    _environment.WebRootPath,
                    "img",
                    "Gamma_Future_Simbolo.png"
                );

                await using var fileStream = new FileStream(
                    defaultImagePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read
                );

                using var memoryStream = new MemoryStream();
                await fileStream.CopyToAsync(memoryStream);
                image = memoryStream.ToArray();
            }

            // Parâmetro de Saída (INOUT) da Procedure
            var outIdParam = new NpgsqlParameter("p_id_personagem", NpgsqlDbType.Integer)
            {
                Direction = ParameterDirection.InputOutput,
                Value = DBNull.Value
            };

            var parametros = new[]
            {
                // Personagem
                PostgresParamHelper.Create("p_jogador", NpgsqlDbType.Varchar, User.Identity?.Name ?? string.Empty),
                PostgresParamHelper.Create("p_nome", NpgsqlDbType.Varchar, model.Nome),
                PostgresParamHelper.Create("p_origem", NpgsqlDbType.Varchar, model.Origem),
                PostgresParamHelper.Create("p_idade", NpgsqlDbType.Integer, model.Idade),
                PostgresParamHelper.Create("p_classe", NpgsqlDbType.Varchar, model.Classe),

                // Personagem_Info
                PostgresParamHelper.Create("p_descricao", NpgsqlDbType.Text, model.Descricao),
                PostgresParamHelper.Create("p_historia", NpgsqlDbType.Text, model.Historia),
                PostgresParamHelper.Create("p_armadura", NpgsqlDbType.Varchar, model.Armadura),
                PostgresParamHelper.Create("p_arma", NpgsqlDbType.Varchar, model.Arma),
                PostgresParamHelper.Create("p_def_arma", NpgsqlDbType.Integer, model.Def_arma),
                PostgresParamHelper.Create("p_alcance", NpgsqlDbType.Integer, model.Alcance),
                PostgresParamHelper.Create("p_esquivar", NpgsqlDbType.Varchar, model.Esquivar),
                PostgresParamHelper.Create("p_atacar", NpgsqlDbType.Varchar, model.Atacar),
                PostgresParamHelper.Create("p_interromper", NpgsqlDbType.Varchar, model.Interromper),
                PostgresParamHelper.Create("p_dano", NpgsqlDbType.Varchar, model.Dano),
                PostgresParamHelper.Create("p_oficios", NpgsqlDbType.Text, model.Oficio),
                PostgresParamHelper.Create("p_proficiencias", NpgsqlDbType.Text, model.Proficiencia),

                // Imagem
                PostgresParamHelper.Create("p_image_name", NpgsqlDbType.Varchar, imageName),
                PostgresParamHelper.Create("p_image_data", NpgsqlDbType.Bytea, image),

                // Listas JSONB
                PostgresParamHelper.Jsonb("p_pericias", model.Pericias.Count > 0 ? model.Pericias : null),
                PostgresParamHelper.Jsonb("p_recursos_vitais", model.Recursos.Count > 0 ? model.Recursos : null),
                PostgresParamHelper.Jsonb("p_atributos", model.Atributos.Count > 0 ? model.Atributos : null),
                PostgresParamHelper.Jsonb("p_ataques", model.Ataques.Count > 0 ? model.Ataques : null),
                PostgresParamHelper.Jsonb("p_emocoes", model.Emocoes.Count > 0 ? model.Emocoes : null),
                PostgresParamHelper.Jsonb("p_sanidade", model.Sanidades.Count > 0 ? model.Sanidades : null),
                outIdParam
            };

            try
            {
                object? id_pers;
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText =
                        "CALL sp_criar_personagem(" +
                        "@p_jogador, @p_nome, @p_origem, @p_idade, @p_classe, " +
                        "@p_descricao, @p_historia, @p_armadura, @p_arma, @p_def_arma, @p_alcance, " +
                        "@p_esquivar, @p_atacar, @p_interromper, @p_dano, @p_oficios, @p_proficiencias, " +
                        "@p_image_name, @p_image_data, " +
                        "@p_pericias, @p_recursos_vitais, @p_atributos, @p_ataques, @p_emocoes, @p_sanidade, " +
                        "@p_id_personagem)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    foreach (var parametro in parametros)
                    {
                        comando.Parameters.Add(parametro);
                    }

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                    {
                        await comando.Connection.OpenAsync();
                    }

                    await comando.ExecuteNonQueryAsync();

                    id_pers = outIdParam.Value;
                }

                return RedirectToAction("Agente", "Agentes", new { id = id_pers });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao criar personagem para o usuário {Usuario}.", User.Identity?.Name);
                ModelState.AddModelError(string.Empty, "Não foi possível criar o personagem. Tente novamente.");
                return View("CriarFicha", model);
            }
        }
    }
}
