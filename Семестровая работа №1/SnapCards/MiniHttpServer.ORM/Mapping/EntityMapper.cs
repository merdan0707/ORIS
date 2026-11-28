using System.Data;
using System.Reflection;

namespace MiniHttpServer.ORM.Mapping;

/// <summary>
/// Сопоставляет строки SQL-запроса со свойствами объекта модели.
/// </summary>
public class EntityMapper
{
    public static bool TryMap<T>(IDataReader reader, out T? entity)
        where T : class, new()
    {
        entity = null;

        if (!reader.Read())
            return false;

        entity = new T();

        var properties = GetWritableProperties(typeof(T));
        var columns = GetColumnIndices(reader);

        foreach (var propertyInfo in properties)
        {
            string propertyName = NormalizeName(propertyInfo.Name);

            if (!columns.TryGetValue(propertyName, out int ordinal))
                continue;

            propertyInfo.SetValue(
                entity,
                ReadValue(reader, ordinal, propertyInfo.PropertyType));
        }

        return true;
    }

    public static IReadOnlyList<T> MapAll<T>(IDataReader reader)
        where T : class, new()
    {
        var result = new List<T>();

        while (TryMap(reader, out T? entity) && entity != null)
            result.Add(entity);

        return result;
    }

    private static PropertyInfo[] GetWritableProperties(Type type)
    {
        return type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p is { CanWrite: true, SetMethod.IsPublic: true })
            .ToArray();
    }

    private static Dictionary<string, int> GetColumnIndices(IDataReader reader)
    {
        var columns = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < reader.FieldCount; i++)
        {
            string columnName = NormalizeName(reader.GetName(i));
            columns[columnName] = i;
        }

        return columns;
    }

    private static string NormalizeName(string name)
    {
        return name.Replace("_", "");
    }

    private static object? ReadValue(
        IDataReader reader,
        int ordinal,
        Type targetType)
    {
        if (reader.IsDBNull(ordinal))
        {
            if (!targetType.IsValueType ||
                Nullable.GetUnderlyingType(targetType) != null)
            {
                return null;
            }

            return Activator.CreateInstance(targetType);
        }

        object dbValue = reader.GetValue(ordinal);
        Type underlyingType =
            Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (underlyingType.IsInstanceOfType(dbValue))
            return dbValue;

        if (underlyingType.IsEnum)
            return Enum.ToObject(underlyingType, dbValue);

        return Convert.ChangeType(dbValue, underlyingType);
    }
}