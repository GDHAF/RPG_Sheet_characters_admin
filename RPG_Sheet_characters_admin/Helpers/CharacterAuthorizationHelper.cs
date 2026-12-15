using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NpgsqlTypes;
using RPG_Sheet_characters_admin.Models;
using System.Data;
using System.Security.Claims;
using System.Text.Json;

namespace RPG_Sheet_characters_admin.Helpers
{
    /// <summary>
    /// Helper centralizado para carregamento seguro e verificação de autorização (dono ou Mestre) de personagens.
    /// </summary>
    internal static class CharacterAuthorizationHelper
    {
        public const string RoleMestre = "Mestre";
        public const string RoleJogador = "Jogador";

        public static bool IsMestre(ClaimsPrincipal user) =>
            user.IsInRole(RoleMestre);

        public static bool CanAccessCharacter(ClaimsPrincipal user, string? ownerUsername)
        {
            if (IsMestre(user))
            {
                return true;
            }

            var currentUser = user.Identity?.Name;
            return !string.IsNullOrWhiteSpace(currentUser) &&
                   !string.IsNullOrWhiteSpace(ownerUsername) &&
                   string.Equals(ownerUsername, currentUser, StringComparison.Ordinal);
        }

        public static async Task<JsonDocument?> LoadCharacterJsonAsync(
            ScareContext context,
            int characterId,
            CancellationToken cancellationToken = default)
        {
            if (characterId <= 0)
            {
                return null;
            }

            using var comando = context.Database.GetDbConnection().CreateCommand();
            comando.CommandText = "SELECT fn_buscar_personagem(@p_id_personagem)::text;";
            comando.CommandType = CommandType.Text;
            comando.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            comando.Parameters.Add(PostgresParamHelper.Create("p_id_personagem", NpgsqlDbType.Integer, characterId));

            if (comando.Connection != null && comando.Connection.State != ConnectionState.Open)
            {
                await comando.Connection.OpenAsync(cancellationToken);
            }

            var jsonResult = await comando.ExecuteScalarAsync(cancellationToken) as string;
            if (string.IsNullOrWhiteSpace(jsonResult))
            {
                return null;
            }

            var doc = JsonDocument.Parse(jsonResult);
            if (!doc.RootElement.TryGetProperty("personagem", out var pEl) || pEl.ValueKind != JsonValueKind.Object)
            {
                doc.Dispose();
                return null;
            }

            return doc;
        }

        public static string? ExtractOwner(JsonElement root)
        {
            if (!root.TryGetProperty("personagem", out var pEl) || pEl.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return GetString(pEl, "jogador");
        }

        public static bool ContainsItem(JsonElement root, int idItem) =>
            ContainsIdInArray(root, "inventario", "id_item", idItem) ||
            ContainsIdInArray(root, "equipamentos", "id_item", idItem);

        public static bool ContainsHability(JsonElement root, int idHabilidade) =>
            ContainsIdInArray(root, "habilidades", "id_hability", idHabilidade);

        public static IEnumerable<JsonElement> GetArray(JsonElement root, string propertyName)
        {
            if (root.TryGetProperty(propertyName, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                return arr.EnumerateArray();
            }

            return Enumerable.Empty<JsonElement>();
        }

        public static string? GetString(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            return val.ValueKind == JsonValueKind.String ? val.GetString() : val.ToString();
        }

        public static int? GetInt(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var num))
                return num;
            return int.TryParse(val.ToString(), out var parsed) ? parsed : null;
        }

        public static bool? GetBool(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val) || val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return null;
            if (val.ValueKind == JsonValueKind.True) return true;
            if (val.ValueKind == JsonValueKind.False) return false;
            return bool.TryParse(val.ToString(), out var parsed) ? parsed : null;
        }

        private static bool ContainsIdInArray(JsonElement root, string arrayProperty, string idProperty, int targetId)
        {
            foreach (var item in GetArray(root, arrayProperty))
            {
                if (GetInt(item, idProperty) == targetId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
