using MiniHttpServer.ORM.Builders;
using MiniHttpServer.ORM.Mapping;
using Npgsql;
using System.Data;

namespace MiniHttpServer.ORM;

public class OrmContext : IOrmContext
{
    private readonly string _connectionString;

    public OrmContext(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Строка подключения пуста.", nameof(connectionString));

        _connectionString = connectionString;
    }

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(string tableName, CancellationToken cancellationToken = default)
        where T : class, new()
    {
        var query = SqlQueryBuilder.BuildSelectAll(tableName);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(query.Query, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return EntityMapper.MapAll<T>(reader);
    }

    public async Task<T?> GetByIdAsync<T>(string tableName, int id, CancellationToken cancellationToken = default)
        where T : class, new()
    {
        var query = SqlQueryBuilder.BuildSelectById(tableName, id);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(query.Query, connection);
        foreach (var param in query.Parameters)
        {
            command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return EntityMapper.TryMap<T>(reader, out T? entity) ? entity : null;
    }

    public async Task<int> InsertAsync<T>(string tableName, T entity, CancellationToken cancellationToken = default)
        where T : class
    {
        var query = SqlQueryBuilder.BuildInsert(tableName, entity);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(query.Query, connection);

        foreach (var param in query.Parameters)
        {
            command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> UpdateAsync<T>(string tableName, int id, T entity,
        CancellationToken cancellationToken = default) where T : class
    {
        var query = SqlQueryBuilder.BuildUpdate(tableName, id, entity);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(query.Query, connection);

        foreach (var param in query.Parameters)
        {
            command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> DeleteAsync(string tableName, int id, CancellationToken cancellationToken = default)
    {
        var query = SqlQueryBuilder.BuildDelete(tableName, id);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(query.Query, connection);

        foreach (var param in query.Parameters)
        {
            command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
    
    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
        where T : class, new()
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        AddParameters(command, parameters);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return EntityMapper.MapAll<T>(reader);
    }

    public async Task<int> ExecuteAsync(
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        AddParameters(command, parameters);

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Добавляет параметры в команду. Ключи в словаре задаются без '@';
    /// в SQL им соответствует @name.
    /// </summary>
    private static void AddParameters(
        NpgsqlCommand command,
        IReadOnlyDictionary<string, object?>? parameters)
    {
        if (parameters == null)
            return;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue("@" + name, value ?? DBNull.Value);
        }
    }
    
    
    
        public async Task<T> ExecuteInTransactionAsync<T>(
        Func<IOrmTransaction, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            new NpgsqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            await connection.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var ormTransaction = new OrmTransaction(
            connection,
            transaction);

        try
        {
            T result = await operation(ormTransaction);

            await transaction.CommitAsync(cancellationToken);

            return result;
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch
            {
                // Не заменяем первоначальную ошибку ошибкой отката.
            }

            throw;
        }
    }

    private sealed class OrmTransaction : IOrmTransaction
    {
        private readonly NpgsqlConnection _connection;
        private readonly NpgsqlTransaction _transaction;

        public OrmTransaction(
            NpgsqlConnection connection,
            NpgsqlTransaction transaction)
        {
            _connection = connection;
            _transaction = transaction;
        }

        public async Task<IReadOnlyList<T>> QueryAsync<T>(
            string sql,
            IReadOnlyDictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
            where T : class, new()
        {
            await using var command =
                new NpgsqlCommand(sql, _connection)
                {
                    Transaction = _transaction
                };

            AddParameters(command, parameters);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            return MiniHttpServer.ORM.Mapping.EntityMapper.MapAll<T>(reader);
        }

        public async Task<int> ExecuteAsync(
            string sql,
            IReadOnlyDictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            await using var command =
                new NpgsqlCommand(sql, _connection)
                {
                    Transaction = _transaction
                };

            AddParameters(command, parameters);

            return await command.ExecuteNonQueryAsync(cancellationToken);
        }

        private static void AddParameters(
            NpgsqlCommand command,
            IReadOnlyDictionary<string, object?>? parameters)
        {
            if (parameters == null)
                return;

            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(
                    "@" + name,
                    value ?? DBNull.Value);
            }
        }
    }
}