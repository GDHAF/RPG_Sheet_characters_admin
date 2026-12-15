using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using RPG_Sheet_characters_admin.Helpers;
using RPG_Sheet_characters_admin.Models;
using System.Data;
using System.Text.Json;

namespace RPG_Sheet_characters_admin.Controllers
{
    [Authorize]
    public class AgentesController : Controller
    {
        private readonly ScareContext _context;
        private readonly ILogger<AgentesController> _logger;

        public AgentesController(ScareContext context, ILogger<AgentesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // =-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        //          Banco de Agentes
        // =-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-
        public IActionResult Banco_Agentes()
        {
            return View("Banco-de-Agentes", new List<CriarFichaModel>());
        }

        [HttpGet]
        public async Task<IActionResult> Listagem()
        {
            var agentes = new List<CriarFichaModel>();

            try
            {
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "SELECT id, nome, cod_agente, patente, estatus, image_name, image_data FROM fn_listar_agentes(@p_jogador);";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();
                    comando.Parameters.Add(PostgresParamHelper.Create("p_jogador", NpgsqlDbType.Varchar, User.Identity?.Name ?? string.Empty));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                    {
                        await comando.Connection.OpenAsync();
                    }

                    using (var reader = await comando.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            var agente = new CriarFichaModel
                            {
                                Id = reader.GetInt32(reader.GetOrdinal("id")),
                                Nome = reader.IsDBNull(reader.GetOrdinal("nome")) ? string.Empty : reader.GetString(reader.GetOrdinal("nome")),
                                Cod_Agente = reader.IsDBNull(reader.GetOrdinal("cod_agente")) ? null : reader.GetString(reader.GetOrdinal("cod_agente")),
                                Patente = reader.IsDBNull(reader.GetOrdinal("patente")) ? null : reader.GetString(reader.GetOrdinal("patente")),
                                Status = reader.IsDBNull(reader.GetOrdinal("estatus")) ? null : reader.GetString(reader.GetOrdinal("estatus")),
                                Image_Name = reader.IsDBNull(reader.GetOrdinal("image_name")) ? null : reader.GetString(reader.GetOrdinal("image_name")),
                                Image_Data = reader.IsDBNull(reader.GetOrdinal("image_data")) ? null : (byte[])reader["image_data"]
                            };
                            agentes.Add(agente);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao listar agentes para o usuário {Usuario}.", User.Identity?.Name);
                ModelState.AddModelError(string.Empty, "Não foi possível carregar a listagem de agentes.");
                return View("Banco-de-Agentes", agentes);
            }

            return View("Banco-de-Agentes", agentes);
        }

        // =-=-=-==-=-=-=-=-=-=-=-=-=-=-=-=-=-
        //               Ficha
        // =-=-=-==-=-=-=-=-=-=-=-=-=-=-=-=-=-

        [HttpGet]
        public async Task<IActionResult> Agente(int id)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            var model = new CriarFichaModel();

            try
            {
                using var doc = await CharacterAuthorizationHelper.LoadCharacterJsonAsync(_context, id);
                if (doc == null)
                {
                    return NotFound();
                }

                var root = doc.RootElement;
                var owner = CharacterAuthorizationHelper.ExtractOwner(root);
                if (!CharacterAuthorizationHelper.CanAccessCharacter(User, owner))
                {
                    return Forbid();
                }

                var pEl = root.GetProperty("personagem");

                model.Id = CharacterAuthorizationHelper.GetInt(pEl, "id");
                model.Jogador = owner;
                model.Cod_Agente = CharacterAuthorizationHelper.GetString(pEl, "cod_agente");
                model.Nome = CharacterAuthorizationHelper.GetString(pEl, "nome") ?? string.Empty;
                model.Nivel_Fis = CharacterAuthorizationHelper.GetInt(pEl, "nivel_fisico");
                model.Nivel_Psi = CharacterAuthorizationHelper.GetInt(pEl, "nivel_psi");
                model.Origem = CharacterAuthorizationHelper.GetString(pEl, "origem");
                model.Idade = CharacterAuthorizationHelper.GetInt(pEl, "idade");
                model.Classe = CharacterAuthorizationHelper.GetString(pEl, "classe");
                model.Patente = CharacterAuthorizationHelper.GetString(pEl, "patente");
                model.Equipe = CharacterAuthorizationHelper.GetString(pEl, "equipe");
                model.Status = CharacterAuthorizationHelper.GetString(pEl, "estatus");
                model.Descricao = CharacterAuthorizationHelper.GetString(pEl, "descricao");
                model.Historia = CharacterAuthorizationHelper.GetString(pEl, "historia");
                model.Notes = CharacterAuthorizationHelper.GetString(pEl, "notes");
                model.Infracoes = CharacterAuthorizationHelper.GetString(pEl, "infra");
                model.Armadura = CharacterAuthorizationHelper.GetString(pEl, "armadura");
                model.Arma = CharacterAuthorizationHelper.GetString(pEl, "arma");
                model.Def_arma = CharacterAuthorizationHelper.GetInt(pEl, "def_arma");
                model.Alcance = CharacterAuthorizationHelper.GetInt(pEl, "alcance");
                model.Esquivar = CharacterAuthorizationHelper.GetString(pEl, "esquivar");
                model.Atacar = CharacterAuthorizationHelper.GetString(pEl, "atacar");
                model.Interromper = CharacterAuthorizationHelper.GetString(pEl, "interromper");
                model.Dano = CharacterAuthorizationHelper.GetString(pEl, "dano");
                model.Oficio = CharacterAuthorizationHelper.GetString(pEl, "oficios");
                model.Proficiencia = CharacterAuthorizationHelper.GetString(pEl, "proficiencias");
                model.Image_Name = CharacterAuthorizationHelper.GetString(pEl, "image_name");

                var imageBase64 = CharacterAuthorizationHelper.GetString(pEl, "image_data_base64");
                model.Image_Data = string.IsNullOrWhiteSpace(imageBase64)
                    ? null
                    : Convert.FromBase64String(imageBase64);

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "atributos"))
                {
                    model.Atributos.Add(new AtributoFormItem
                    {
                        Atributo = CharacterAuthorizationHelper.GetString(el, "atributo"),
                        Pontos = CharacterAuthorizationHelper.GetInt(el, "pontos")
                    });
                }

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "recursos_vitais"))
                {
                    model.Recursos.Add(new RecursoFormItem
                    {
                        TipoRecurso = CharacterAuthorizationHelper.GetString(el, "tipo_recurso"),
                        Maximo = CharacterAuthorizationHelper.GetInt(el, "maximo"),
                        Atual = CharacterAuthorizationHelper.GetInt(el, "atual")
                    });
                }

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "ataques"))
                {
                    model.Ataques.Add(new AtaquesFormItem
                    {
                        Categoria = CharacterAuthorizationHelper.GetString(el, "categoria"),
                        Tipo = CharacterAuthorizationHelper.GetString(el, "tipo"),
                        Bonus = CharacterAuthorizationHelper.GetInt(el, "bonus"),
                        Extra = CharacterAuthorizationHelper.GetString(el, "extra")
                    });
                }

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "pericias"))
                {
                    model.Pericias.Add(new PericiaFormItem
                    {
                        Pericia = CharacterAuthorizationHelper.GetString(el, "pericia"),
                        Outros = CharacterAuthorizationHelper.GetInt(el, "outros"),
                        Treinado = CharacterAuthorizationHelper.GetBool(el, "treinado")
                    });
                }

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "emocoes"))
                {
                    model.Emocoes.Add(new EmocoesFormItem
                    {
                        Emocao = CharacterAuthorizationHelper.GetString(el, "emocao"),
                        Ranking = CharacterAuthorizationHelper.GetString(el, "ranking")
                    });
                }

                AddItensFromArray(root, "inventario", model.Itens);
                AddItensFromArray(root, "equipamentos", model.Itens);

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "sanidade"))
                {
                    model.Sanidades.Add(new SituacoesFormItem
                    {
                        Situacao = CharacterAuthorizationHelper.GetString(el, "situacao"),
                        Nivel = CharacterAuthorizationHelper.GetString(el, "nivel")
                    });
                }

                foreach (var el in CharacterAuthorizationHelper.GetArray(root, "habilidades"))
                {
                    model.Habilidades.Add(new HabilidadeFormItem
                    {
                        Id = CharacterAuthorizationHelper.GetInt(el, "id_hability") ?? 0,
                        Habilidade = CharacterAuthorizationHelper.GetString(el, "habilidade"),
                        Custo = CharacterAuthorizationHelper.GetInt(el, "custo"),
                        Alcance = CharacterAuthorizationHelper.GetInt(el, "alcance"),
                        Aprimorado = CharacterAuthorizationHelper.GetBool(el, "aprimorar"),
                        Efeito = CharacterAuthorizationHelper.GetString(el, "efeito"),
                        Arma = CharacterAuthorizationHelper.GetBool(el, "arma"),
                        Acao = CharacterAuthorizationHelper.GetBool(el, "acao")
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao carregar agente {PersonagemId} para o usuário {Usuario}.", id, User.Identity?.Name);
                ModelState.AddModelError(string.Empty, "Erro ao buscar dados do agente.");
                return View("Dossie", model);
            }

            return View("Dossie", model);
        }

        [HttpPut]
        [Route("Agentes/Atualizar")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Atualizar([FromBody] CriarFichaModel? model)
        {
            if (model == null)
            {
                return BadRequest("Falha na estrutura dos dados JSON recebidos.");
            }

            if (model.Id == null || model.Id <= 0)
            {
                return BadRequest("ID do personagem inválido.");
            }

            if (!ModelState.IsValid)
            {
                return BadRequest("Dados inválidos para atualizar a ficha.");
            }

            try
            {
                var accessDenied = await EnsureCharacterAccessAsync(model.Id.Value);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                byte[]? imageData = model.Image_Data;
                string? imageName = model.Image_Name;

                if (imageData != null && imageData.Length > 0)
                {
                    if (!ImageValidationHelper.TryValidate(imageData, out var imgError))
                    {
                        return BadRequest(imgError);
                    }

                    imageName = ImageValidationHelper.SanitizeFileName(imageName);
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText =
                        "CALL sp_atualizar_personagem(" +
                        "@p_id_personagem, @p_nome, @p_cod_agente, @p_nivel_fis, @p_nivel_psi, " +
                        "@p_origem, @p_idade, @p_classe, @p_patente, @p_equipe, @p_estatus, " +
                        "@p_descricao, @p_historia, @p_notes, @p_infra, @p_armadura, @p_arma, " +
                        "@p_def_arma, @p_alcance, @p_esquivar, @p_atacar, @p_interromper, @p_dano, " +
                        "@p_oficios, @p_proficiencias, @p_image_name, @p_image_data, " +
                        "@p_pericias, @p_recursos_vitais, @p_atributos, @p_ataques, @p_emocoes, @p_sanidade)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    // Parâmetros Básicos
                    comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, model.Id));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_nome", NpgsqlDbType.Varchar, model.Nome));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_cod_agente", NpgsqlDbType.Varchar, model.Cod_Agente));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_nivel_fis", NpgsqlDbType.Integer, model.Nivel_Fis));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_nivel_psi", NpgsqlDbType.Integer, model.Nivel_Psi));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_origem", NpgsqlDbType.Varchar, model.Origem));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_idade", NpgsqlDbType.Integer, model.Idade));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_classe", NpgsqlDbType.Varchar, model.Classe));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_patente", NpgsqlDbType.Varchar, model.Patente));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_equipe", NpgsqlDbType.Varchar, model.Equipe));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_estatus", NpgsqlDbType.Varchar, model.Status));

                    // Informações do Personagem
                    comando.Parameters.Add(PostgresParamHelper.Create("p_descricao", NpgsqlDbType.Text, model.Descricao ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_historia", NpgsqlDbType.Text, model.Historia ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_notes", NpgsqlDbType.Text, model.Notes ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_infra", NpgsqlDbType.Text, model.Infracoes ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_armadura", NpgsqlDbType.Varchar, model.Armadura ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_arma", NpgsqlDbType.Varchar, model.Arma ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_def_arma", NpgsqlDbType.Integer, model.Def_arma));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_alcance", NpgsqlDbType.Integer, model.Alcance));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_esquivar", NpgsqlDbType.Varchar, model.Esquivar ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_atacar", NpgsqlDbType.Varchar, model.Atacar ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_interromper", NpgsqlDbType.Varchar, model.Interromper ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_dano", NpgsqlDbType.Varchar, model.Dano ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_oficios", NpgsqlDbType.Text, model.Oficio ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_proficiencias", NpgsqlDbType.Text, model.Proficiencia ?? string.Empty));

                    // Imagens
                    comando.Parameters.Add(PostgresParamHelper.Create("p_image_name", NpgsqlDbType.Varchar, imageName));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_image_data", NpgsqlDbType.Bytea, imageData));

                    // Parâmetros JSONB (Listas Relacionais)
                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_pericias", model.Pericias.Select(x => new {
                        pericia = x.Pericia,
                        outros = x.Outros,
                        treinado = x.Treinado
                    })));

                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_recursos_vitais", model.Recursos.Select(x => new {
                        tipo_recurso = x.TipoRecurso,
                        maximo = x.Maximo,
                        atual = x.Atual
                    })));

                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_atributos", model.Atributos.Select(x => new {
                        atributo = x.Atributo,
                        pontos = x.Pontos
                    })));

                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_ataques", model.Ataques.Select(x => new {
                        categoria = x.Categoria,
                        tipo = x.Tipo,
                        bonus = x.Bonus,
                        extra = x.Extra
                    })));

                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_emocoes", model.Emocoes.Select(x => new {
                        emocao = x.Emocao,
                        ranking = x.Ranking
                    })));

                    comando.Parameters.Add(PostgresParamHelper.Jsonb("p_sanidade", model.Sanidades.Select(x => new {
                        situacao = x.Situacao,
                        nivel = x.Nivel
                    })));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                    {
                        await comando.Connection.OpenAsync();
                    }

                    await comando.ExecuteNonQueryAsync();
                }

                return Ok(new { message = "Ficha salva com sucesso!" });
            }
            catch (PostgresException ex) when (ex.SqlState == "P0001")
            {
                _logger.LogWarning(ex, "Personagem {PersonagemId} não encontrado ao atualizar.", model.Id);
                return NotFound("Personagem não encontrado.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao atualizar ficha {PersonagemId} pelo usuário {Usuario}.", model.Id, User.Identity?.Name);
                return StatusCode(500, "Erro interno ao atualizar a ficha.");
            }
        }

        ////////////////////////////////////
        ///  Adição de Itens e Habilidade
        ///////////////////////////////////

        [HttpPost]
        [Route("Agentes/AdicionarItem/{idPersonagem}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdicionarItem(int idPersonagem, [FromBody] ItensFormItem? model)
        {
            if (idPersonagem <= 0 || model == null || string.IsNullOrWhiteSpace(model.Item))
                return BadRequest("Dados inválidos ou Personagem não salvo.");

            try
            {
                var accessDenied = await EnsureCharacterAccessAsync(idPersonagem);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_add_item(@p_id_personagem, @p_tipo, @p_item, @p_qtd)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, idPersonagem));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_tipo", NpgsqlDbType.Varchar, model.Tipo));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_item", NpgsqlDbType.Varchar, model.Item));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_qtd", NpgsqlDbType.Integer, model.Qtd));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    comando.CommandText = "SELECT lastval();";
                    comando.CommandType = CommandType.Text;
                    comando.Parameters.Clear();
                    var newId = Convert.ToInt32(await comando.ExecuteScalarAsync());

                    return Ok(new { id = newId, message = "Adicionado com sucesso" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao inserir item no personagem {PersonagemId}.", idPersonagem);
                return StatusCode(500, "Erro ao inserir item.");
            }
        }

        [HttpPost]
        [Route("Agentes/AdicionarHabilidade/{idPersonagem}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdicionarHabilidade(int idPersonagem, [FromBody] HabilidadeFormItem? model)
        {
            if (idPersonagem <= 0 || model == null || string.IsNullOrWhiteSpace(model.Habilidade))
                return BadRequest("Dados inválidos ou Personagem não salvo.");

            try
            {
                var accessDenied = await EnsureCharacterAccessAsync(idPersonagem);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_add_hability(@p_id_personagem, @p_habilidade, @p_custo, @p_alcance, @p_aprimorar, @p_efeito, @p_arma, @p_acao)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, idPersonagem));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_habilidade", NpgsqlDbType.Varchar, model.Habilidade));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_custo", NpgsqlDbType.Integer, model.Custo));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_alcance", NpgsqlDbType.Integer, model.Alcance));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_aprimorar", NpgsqlDbType.Boolean, model.Aprimorado));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_efeito", NpgsqlDbType.Text, model.Efeito ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_arma", NpgsqlDbType.Boolean, model.Arma));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_acao", NpgsqlDbType.Boolean, model.Acao));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    comando.CommandText = "SELECT lastval();";
                    comando.CommandType = CommandType.Text;
                    comando.Parameters.Clear();
                    var newId = Convert.ToInt32(await comando.ExecuteScalarAsync());

                    return Ok(new { id = newId, message = "Adicionado com sucesso" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao inserir habilidade no personagem {PersonagemId}.", idPersonagem);
                return StatusCode(500, "Erro ao inserir habilidade.");
            }
        }

        [HttpPut]
        [Route("Agentes/EditarItem/{idItem}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarItem(int idItem, [FromQuery] int idPersonagem, [FromBody] ItensFormItem? model)
        {
            if (idItem <= 0 || idPersonagem <= 0 || model == null || string.IsNullOrWhiteSpace(model.Item))
                return BadRequest("Dados de edição inválidos.");

            try
            {
                var accessDenied = await EnsureCharacterChildAccessAsync(idPersonagem, idItem, isHability: false);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_edit_item(@p_id, @p_tipo, @p_item, @p_qtd)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id", NpgsqlDbType.Integer, idItem));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_tipo", NpgsqlDbType.Varchar, model.Tipo));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_item", NpgsqlDbType.Varchar, model.Item));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_qtd", NpgsqlDbType.Integer, model.Qtd));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    return Ok(new { message = "Item atualizado com sucesso" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao atualizar item {ItemId} do personagem {PersonagemId}.", idItem, idPersonagem);
                return StatusCode(500, "Erro ao atualizar item.");
            }
        }

        [HttpPut]
        [Route("Agentes/EditarHabilidade/{idHabilidade}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarHabilidade(int idHabilidade, [FromQuery] int idPersonagem, [FromBody] HabilidadeFormItem? model)
        {
            if (idHabilidade <= 0 || idPersonagem <= 0 || model == null || string.IsNullOrWhiteSpace(model.Habilidade))
                return BadRequest("Dados de edição inválidos.");

            try
            {
                var accessDenied = await EnsureCharacterChildAccessAsync(idPersonagem, idHabilidade, isHability: true);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_edit_hability(@p_id, @p_habilidade, @p_custo, @p_alcance, @p_aprimorar, @p_efeito, @p_arma, @p_acao)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id", NpgsqlDbType.Integer, idHabilidade));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_habilidade", NpgsqlDbType.Varchar, model.Habilidade));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_custo", NpgsqlDbType.Integer, model.Custo));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_alcance", NpgsqlDbType.Integer, model.Alcance));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_aprimorar", NpgsqlDbType.Boolean, model.Aprimorado));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_efeito", NpgsqlDbType.Text, model.Efeito ?? string.Empty));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_arma", NpgsqlDbType.Boolean, model.Arma));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_acao", NpgsqlDbType.Boolean, model.Acao));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    return Ok(new { message = "Habilidade atualizada com sucesso" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao atualizar habilidade {HabilidadeId} do personagem {PersonagemId}.", idHabilidade, idPersonagem);
                return StatusCode(500, "Erro ao atualizar habilidade.");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarItem/{idItem}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletarItem(int idItem, [FromQuery] int idPersonagem)
        {
            if (idItem <= 0 || idPersonagem <= 0)
                return BadRequest("Dados de exclusão inválidos.");

            try
            {
                var accessDenied = await EnsureCharacterChildAccessAsync(idPersonagem, idItem, isHability: false);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_del_item(@p_id)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id", NpgsqlDbType.Integer, idItem));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    return Ok(new { message = "Item excluído com sucesso." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao excluir item {ItemId} do personagem {PersonagemId}.", idItem, idPersonagem);
                return StatusCode(500, "Erro ao excluir item.");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarHabilidade/{idHabilidade}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletarHabilidade(int idHabilidade, [FromQuery] int idPersonagem)
        {
            if (idHabilidade <= 0 || idPersonagem <= 0)
                return BadRequest("Dados de exclusão inválidos.");

            try
            {
                var accessDenied = await EnsureCharacterChildAccessAsync(idPersonagem, idHabilidade, isHability: true);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_del_hability(@p_id)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id", NpgsqlDbType.Integer, idHabilidade));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    await comando.ExecuteNonQueryAsync();

                    return Ok(new { message = "Habilidade excluída com sucesso." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao excluir habilidade {HabilidadeId} do personagem {PersonagemId}.", idHabilidade, idPersonagem);
                return StatusCode(500, "Erro ao excluir habilidade.");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarAgente/{idPersonagem}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deletar(int idPersonagem)
        {
            if (idPersonagem <= 0)
            {
                return BadRequest("ID do personagem inválido.");
            }

            try
            {
                var accessDenied = await EnsureCharacterAccessAsync(idPersonagem);
                if (accessDenied != null)
                {
                    return accessDenied;
                }

                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_deletar_personagem(@p_id_personagem)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(
                        PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, idPersonagem)
                    );

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                    {
                        await comando.Connection.OpenAsync();
                    }

                    await comando.ExecuteNonQueryAsync();
                }

                return Ok(new
                {
                    sucesso = true,
                    mensagem = "Personagem excluído com sucesso."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao excluir personagem {PersonagemId} pelo usuário {Usuario}.", idPersonagem, User.Identity?.Name);
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Erro ao excluir personagem."
                );
            }
        }

        private async Task<IActionResult?> EnsureCharacterAccessAsync(int idPersonagem)
        {
            using var doc = await CharacterAuthorizationHelper.LoadCharacterJsonAsync(_context, idPersonagem);
            if (doc == null)
            {
                return NotFound("Personagem não encontrado.");
            }

            var owner = CharacterAuthorizationHelper.ExtractOwner(doc.RootElement);
            if (!CharacterAuthorizationHelper.CanAccessCharacter(User, owner))
            {
                return Forbid();
            }

            return null;
        }

        private async Task<IActionResult?> EnsureCharacterChildAccessAsync(int idPersonagem, int childId, bool isHability)
        {
            using var doc = await CharacterAuthorizationHelper.LoadCharacterJsonAsync(_context, idPersonagem);
            if (doc == null)
            {
                return NotFound("Personagem não encontrado.");
            }

            var owner = CharacterAuthorizationHelper.ExtractOwner(doc.RootElement);
            if (!CharacterAuthorizationHelper.CanAccessCharacter(User, owner))
            {
                return Forbid();
            }

            var belongs = isHability
                ? CharacterAuthorizationHelper.ContainsHability(doc.RootElement, childId)
                : CharacterAuthorizationHelper.ContainsItem(doc.RootElement, childId);

            if (!belongs)
            {
                return Forbid();
            }

            return null;
        }

        private static void AddItensFromArray(JsonElement root, string propertyName, List<ItensFormItem> destino)
        {
            foreach (var el in CharacterAuthorizationHelper.GetArray(root, propertyName))
            {
                destino.Add(new ItensFormItem
                {
                    Id = CharacterAuthorizationHelper.GetInt(el, "id_item") ?? 0,
                    Tipo = CharacterAuthorizationHelper.GetString(el, "tipo"),
                    Item = CharacterAuthorizationHelper.GetString(el, "item"),
                    Qtd = CharacterAuthorizationHelper.GetInt(el, "qtd")
                });
            }
        }
    }
}
