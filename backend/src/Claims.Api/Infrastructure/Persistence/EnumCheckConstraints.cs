using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Claims.Api.Infrastructure.Persistence;

/// <summary>
/// Adds a CHECK constraint for every enum column stored as text, so the database rejects values the
/// application doesn't know about (DESIGN §3.5).
/// </summary>
internal static class EnumCheckConstraints
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned() && e.GetTableName() is not null))
        {
            var table = entityType.GetTableName()!;
            var storeObject = StoreObjectIdentifier.Table(table, entityType.GetSchema());

            foreach (var property in entityType.GetProperties())
            {
                var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (!enumType.IsEnum) continue;

                var column = property.GetColumnName(storeObject);
                var values = string.Join(", ", Enum.GetNames(enumType).Select(n => $"'{n}'"));
                entityType.AddCheckConstraint($"ck_{table}_{column}", $"\"{column}\" IN ({values})");
            }
        }
    }
}
