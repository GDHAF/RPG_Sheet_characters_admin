using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using System.Data;
using System.Text.Json;
using RPG_Sheet_characters_admin.Helpers;
using RPG_Sheet_characters_admin.Models;

namespace RPG_Sheet_characters_admin.Controllers
{
    [Authorize]
    public class AgentesController : Controller
    {
        private readonly ScareContext _context;

        public AgentesController(ScareContext context)
        {
            _context = context;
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
                ModelState.AddModelError(string.Empty, $"Erro ao listar Agentes: {ex.Message}");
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
            var model = new CriarFichaModel();

            try
            {
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "SELECT fn_buscar_personagem(@p_id_personagem)::text;";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();
                    comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, id));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                    {
                        await comando.Connection.OpenAsync();
                    }

                    var jsonResult = await comando.ExecuteScalarAsync() as string;
                    if (string.IsNullOrWhiteSpace(jsonResult))
                    {
                        return NotFound();
                    }

                    using var doc = JsonDocument.Parse(jsonResult);
                    var root = doc.RootElement;

                    // ============================================================
                    // 1. DADOS PRINCIPAIS + PERSONAGEM_INFO
                    // ============================================================
                    if (!root.TryGetProperty("personagem", out var pEl) || pEl.ValueKind != JsonValueKind.Object)
                    {
                        return NotFound();
                    }

                    model.Id = GetInt(pEl, "id");
                    model.Jogador = GetString(pEl, "jogador");
                    model.Cod_Agente = GetString(pEl, "cod_agente");
                    model.Nome = GetString(pEl, "nome") ?? string.Empty;
                    model.Nivel_Fis = GetInt(pEl, "nivel_fisico");
                    model.Nivel_Psi = GetInt(pEl, "nivel_psi");
                    model.Origem = GetString(pEl, "origem");
                    model.Idade = GetInt(pEl, "idade");
                    model.Classe = GetString(pEl, "classe");
                    model.Patente = GetString(pEl, "patente");
                    model.Equipe = GetString(pEl, "equipe");
                    model.Status = GetString(pEl, "estatus");
                    model.Descricao = GetString(pEl, "descricao");
                    model.Historia = GetString(pEl, "historia");
                    model.Notes = GetString(pEl, "notes");
                    model.Infracoes = GetString(pEl, "infra");
                    model.Armadura = GetString(pEl, "armadura");
                    model.Arma = GetString(pEl, "arma");
                    model.Def_arma = GetInt(pEl, "def_arma");
                    model.Alcance = GetInt(pEl, "alcance");
                    model.Esquivar = GetString(pEl, "esquivar");
                    model.Atacar = GetString(pEl, "atacar");
                    model.Interromper = GetString(pEl, "interromper");
                    model.Dano = GetString(pEl, "dano");
                    model.Oficio = GetString(pEl, "oficios");
                    model.Proficiencia = GetString(pEl, "proficiencias");
                    model.Image_Name = GetString(pEl, "image_name");

                    var imageBase64 = GetString(pEl, "image_data_base64");
                    model.Image_Data = string.IsNullOrWhiteSpace(imageBase64)
                        ? null
                        : Convert.FromBase64String(imageBase64);

                    // ============================================================
                    // 2. ATRIBUTOS
                    // ============================================================
                    foreach (var el in GetArray(root, "atributos"))
                    {
                        model.Atributos.Add(new AtributoFormItem
                        {
                            Atributo = GetString(el, "atributo"),
                            Pontos = GetInt(el, "pontos")
                        });
                    }

                    // ============================================================
                    // 3. RECURSOS VITAIS
                    // ============================================================
                    foreach (var el in GetArray(root, "recursos_vitais"))
                    {
                        model.Recursos.Add(new RecursoFormItem
                        {
                            TipoRecurso = GetString(el, "tipo_recurso"),
                            Maximo = GetInt(el, "maximo"),
                            Atual = GetInt(el, "atual")
                        });
                    }

                    // ============================================================
                    // 4. ATAQUES
                    // ============================================================
                    foreach (var el in GetArray(root, "ataques"))
                    {
                        model.Ataques.Add(new AtaquesFormItem
                        {
                            Categoria = GetString(el, "categoria"),
                            Tipo = GetString(el, "tipo"),
                            Bonus = GetInt(el, "bonus"),
                            Extra = GetString(el, "extra")
                        });
                    }

                    // ============================================================
                    // 5. PERÍCIAS
                    // ============================================================
                    foreach (var el in GetArray(root, "pericias"))
                    {
                        model.Pericias.Add(new PericiaFormItem
                        {
                            Pericia = GetString(el, "pericia"),
                            Outros = GetInt(el, "outros"),
                            Treinado = GetBool(el, "treinado")
                        });
                    }

                    // ============================================================
                    // 6. EMOÇÕES
                    // ============================================================
                    foreach (var el in GetArray(root, "emocoes"))
                    {
                        model.Emocoes.Add(new EmocoesFormItem
                        {
                            Emocao = GetString(el, "emocao"),
                            Ranking = GetString(el, "ranking")
                        });
                    }

                    // ============================================================
                    // 7 e 8. INVENTÁRIO E EQUIPAMENTOS
                    // ============================================================
                    AddItensFromArray(root, "inventario", model.Itens);
                    AddItensFromArray(root, "equipamentos", model.Itens);

                    // ============================================================
                    // 9. SANIDADE / SITUAÇÕES
                    // ============================================================
                    foreach (var el in GetArray(root, "sanidade"))
                    {
                        model.Sanidades.Add(new SituacoesFormItem
                        {
                            Situacao = GetString(el, "situacao"),
                            Nivel = GetString(el, "nivel")
                        });
                    }

                    // ============================================================
                    // 10. HABILIDADES
                    // ============================================================
                    foreach (var el in GetArray(root, "habilidades"))
                    {
                        model.Habilidades.Add(new HabilidadeFormItem
                        {
                            Id = GetInt(el, "id_hability") ?? 0,
                            Habilidade = GetString(el, "habilidade"),
                            Custo = GetInt(el, "custo"),
                            Alcance = GetInt(el, "alcance"),
                            Aprimorado = GetBool(el, "aprimorar"),
                            Efeito = GetString(el, "efeito"),
                            Arma = GetBool(el, "arma"),
                            Acao = GetBool(el, "acao")
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(
                    string.Empty,
                    $"Erro ao buscar Agente: {ex.Message}"
                );

                return View("Dossie", model);
            }

            return View("Dossie", model);
        }

        [HttpPut]
        [Route("Agentes/Atualizar")]
        public async Task<IActionResult> Atualizar([FromBody] CriarFichaModel model)
        {
            if (model == null)
            {
                var formatErrors = string.Join(" | ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return BadRequest($"Falha na estrutura dos dados JSON recebidos. Detalhes: {formatErrors}");
            }

            if (model.Id == null || model.Id == 0)
            {
                return BadRequest("ID do personagem inválido.");
            }

            try
            {

                if (!ModelState.IsValid)
                {
                    return RedirectToAction("Agente", model.Id);
                }

                byte[]? imageData = model.Image_Data;
                string? imageName = model.Image_Name;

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
                return NotFound(ex.MessageText);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Erro interno ao atualizar a ficha: {ex.Message}");
            }
        }

        ////////////////////////////////////
        ///  Adição de Itens e Habilidade
        ///////////////////////////////////

        [HttpPost]
        [Route("Agentes/AdicionarItem/{idPersonagem}")]
        public async Task<IActionResult> AdicionarItem(int idPersonagem, [FromBody] ItensFormItem model)
        {
            if (idPersonagem <= 0 || string.IsNullOrEmpty(model.Item))
                return BadRequest("Dados inválidos ou Personagem não salvo.");

            try
            {
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    // Chamando a Stored Procedure de Item
                    comando.CommandText = "CALL sp_add_item(@p_id_personagem, @p_tipo, @p_item, @p_qtd)";
                    comando.CommandType = CommandType.Text;
                    comando.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                    comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, idPersonagem));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_tipo", NpgsqlDbType.Varchar, model.Tipo));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_item", NpgsqlDbType.Varchar, model.Item));
                    comando.Parameters.Add(PostgresParamHelper.Create("p_qtd", NpgsqlDbType.Integer, model.Qtd));

                    if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
                        await comando.Connection.OpenAsync();

                    // Executa a Procedure
                    await comando.ExecuteNonQueryAsync();

                    // Pega o ID gerado na sessão atual pelo PostgreSQL para devolver ao JavaScript
                    comando.CommandText = "SELECT lastval();";
                    comando.CommandType = CommandType.Text;
                    comando.Parameters.Clear();
                    var newId = Convert.ToInt32(await comando.ExecuteScalarAsync());

                    return Ok(new { id = newId, message = "Adicionado com sucesso" });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Erro ao inserir item: {ex.Message}");
            }
        }

        [HttpPost]
        [Route("Agentes/AdicionarHabilidade/{idPersonagem}")]
        public async Task<IActionResult> AdicionarHabilidade(int idPersonagem, [FromBody] HabilidadeFormItem model)
        {
            if (idPersonagem <= 0 || string.IsNullOrEmpty(model.Habilidade))
                return BadRequest("Dados inválidos ou Personagem não salvo.");

            try
            {
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    // Chamando a Stored Procedure de Habilidade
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

                    // Executa a Procedure
                    await comando.ExecuteNonQueryAsync();

                    // Pega o ID gerado na sessão atual pelo PostgreSQL para devolver ao JavaScript
                    comando.CommandText = "SELECT lastval();";
                    comando.CommandType = CommandType.Text;
                    comando.Parameters.Clear();
                    var newId = Convert.ToInt32(await comando.ExecuteScalarAsync());

                    return Ok(new { id = newId, message = "Adicionado com sucesso" });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Erro ao inserir habilidade: {ex.Message}");
            }
        }

        [HttpPut]
        [Route("Agentes/EditarItem/{idItem}")]
        public async Task<IActionResult> EditarItem(int idItem, [FromBody] ItensFormItem model)
        {
            if (idItem <= 0 || string.IsNullOrEmpty(model.Item))
                return BadRequest("Dados de edição inválidos.");

            try
            {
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
                return StatusCode(500, $"Erro ao atualizar item: {ex.Message}");
            }
        }

        [HttpPut]
        [Route("Agentes/EditarHabilidade/{idHabilidade}")]
        public async Task<IActionResult> EditarHabilidade(int idHabilidade, [FromBody] HabilidadeFormItem model)
        {
            if (idHabilidade <= 0 || string.IsNullOrEmpty(model.Habilidade))
                return BadRequest("Dados de edição inválidos.");

            try
            {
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
                return StatusCode(500, $"Erro ao atualizar habilidade: {ex.Message}");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarItem/{idItem}")]
        public async Task<IActionResult> DeletarItem(int idItem)
        {
            if (idItem <= 0)
                return BadRequest("ID do item inválido.");

            try
            {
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
                return StatusCode(500, $"Erro ao excluir item: {ex.Message}");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarHabilidade/{idHabilidade}")]
        public async Task<IActionResult> DeletarHabilidade(int idHabilidade)
        {
            if (idHabilidade <= 0)
                return BadRequest("ID da habilidade inválido.");

            try
            {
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
                return StatusCode(500, $"Erro ao excluir habilidade: {ex.Message}");
            }
        }

        [HttpDelete]
        [Route("Agentes/DeletarAgente/{idPersonagem}")]
        public async Task<IActionResult> Deletar(int idPersonagem)
        {
            try
            {
                using (var comando = _context.Database.GetDbConnection().CreateCommand())
                {
                    comando.CommandText = "CALL sp_deletar_personagem(@p_id_personagem)";
                    comando.CommandType = CommandType.Text;

                    comando.Transaction =
                        _context.Database.CurrentTransaction?.GetDbTransaction();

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
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    $"Erro ao excluir personagem: {ex.Message}"
                );
            }
        }

        private static IEnumerable<JsonElement> GetArray(JsonElement root, string propertyName)
        {
            if (root.TryGetProperty(propertyName, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                return arr.EnumerateArray();
            }
            return Enumerable.Empty<JsonElement>();
        }

        private static void AddItensFromArray(JsonElement root, string propertyName, List<ItensFormItem> destino)
        {
            foreach (var el in GetArray(root, propertyName))
            {
                destino.Add(new ItensFormItem
                {
                    Id = GetInt(el, "id_item") ?? 0,
                    Tipo = GetString(el, "tipo"),
                    Item = GetString(el, "item"),
                    Qtd = GetInt(el, "qtd")
                });
            }
        }

        private static string? GetString(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            return val.ValueKind == JsonValueKind.String ? val.GetString() : val.ToString();
        }

        private static int? GetInt(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var num))
                return num;
            return int.TryParse(val.ToString(), out var parsed) ? parsed : null;
        }

        private static bool? GetBool(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            if (val.ValueKind == JsonValueKind.True) return true;
            if (val.ValueKind == JsonValueKind.False) return false;
            return bool.TryParse(val.ToString(), out var parsed) ? parsed : null;
        }

    }
}
