using Npgsql;
using NpgsqlTypes;
using System.Text.Json;

namespace RPG_Sheet_characters_admin.Helpers
{
    /// <summary>
    /// Helper para criação de parâmetros Npgsql tipados com tratamento seguro de nulos e JSONB.
    /// </summary>
    internal static class PostgresParamHelper
    {
        public static NpgsqlParameter Create(string name, NpgsqlDbType dbType, object? value) =>
            new(name, dbType) { Value = value ?? DBNull.Value };

        public static NpgsqlParameter Jsonb(string name, object? value) =>
            new(name, NpgsqlDbType.Jsonb)
            {
                Value = value is null ? DBNull.Value : JsonSerializer.Serialize(value)
            };
    }
}
