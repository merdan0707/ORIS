namespace MiniHttpServer.ORM;

/// <summary>
/// Определяет контракт для выполнения базовых
/// CRUD-операций с реляционной базой данных.
/// </summary>
/// <remarks>
/// Поддерживает получение, добавление, изменение
/// и удаление записей с преобразованием между
/// строками таблиц и объектами .NET.
/// </remarks>
public interface IOrmContext
{
    /// <summary>
    /// Асинхронно получает все записи указанной таблицы.
    /// </summary>
    /// <typeparam name="T">
    /// Тип модели, в которую преобразуются записи.
    /// </typeparam>
    /// <param name="tableName">
    /// Имя таблицы базы данных.
    /// </param>
    /// <param name="cancellationToken">
    /// Токен отмены операции.
    /// </param>
    /// <returns>
    /// Коллекция объектов типа <typeparamref name="T"/>.
    /// Если таблица пуста, возвращается пустая коллекция.
    /// </returns>
    Task<IReadOnlyList<T>> GetAllAsync<T>(
        string tableName,
        CancellationToken cancellationToken = default)
        where T : class, new();

    /// <summary>
    /// Асинхронно получает запись по первичному ключу указанной таблицы.
    /// </summary>
    /// <param name="tableName">Имя таблицы базы данных.</param>
    /// <param name="id">Значение первичного ключа Id.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <typeparam name="T">Тип модели, в которую преобразуется запись.</typeparam>
    /// <returns>Объект типа <typeparamref name="T"/>.
    /// Если запись не найдена, возвращается null.</returns>
    Task<T?> GetByIdAsync<T>(
        string tableName,
        int id,
        CancellationToken cancellationToken = default)
        where T : class, new();
 
    /// <summary>
    /// Асинхронно добавляет запись в указанную таблицу.
    /// </summary>
    /// <typeparam name="T">
    /// Тип добавляемой модели.
    /// </typeparam>
    /// <param name="tableName">
    /// Имя таблицы базы данных.
    /// </param>
    /// <param name="entity">
    /// Объект, содержащий значения новой записи.
    /// </param>
    /// <param name="cancellationToken">
    /// Токен отмены операции.
    /// </param>
    /// <returns>
    /// Количество добавленных записей.
    /// </returns>
    Task<int> InsertAsync<T>(
        string tableName,
        T entity,
        CancellationToken cancellationToken = default)
        where T : class;
 
    /// <summary>
    /// Асинхронно изменяет существующую запись.
    /// </summary>
    /// <typeparam name="T">
    /// Тип модели с обновлёнными значениями.
    /// </typeparam>
    /// <param name="tableName">
    /// Имя таблицы базы данных.
    /// </param>
    /// <param name="id">
    /// Значение первичного ключа Id.
    /// </param>
    /// <param name="entity">
    /// Объект с новыми значениями полей.
    /// </param>
    /// <param name="cancellationToken">
    /// Токен отмены операции.
    /// </param>
    /// <returns>
    /// Количество изменённых записей.
    /// </returns>
    Task<int> UpdateAsync<T>(
        string tableName,
        int id,
        T entity,
        CancellationToken cancellationToken = default)
        where T : class;
 
    /// <summary>
    /// Асинхронно удаляет запись по первичному ключу.
    /// </summary>
    /// <param name="tableName">
    /// Имя таблицы базы данных.
    /// </param>
    /// <param name="id">
    /// Значение первичного ключа Id.
    /// </param>
    /// <param name="cancellationToken">
    /// Токен отмены операции.
    /// </param>
    /// <returns>
    /// Количество удалённых записей.
    /// </returns>
    Task<int> DeleteAsync(
        string tableName,
        int id,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Асинхронно выполняет параметризованный SELECT-запрос
    /// и преобразует строки результата в объекты типа <typeparamref name="T"/>.
    /// </summary>
    /// <param name="sql">
    /// SQL-запрос с параметрами вида <c>@name</c>.
    /// </param>
    /// <param name="parameters">
    /// Значения параметров: ключ — имя без <c>@</c>, значение — значение параметра.
    /// Может быть <c>null</c>, если параметров нет.
    /// </param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <typeparam name="T">Тип модели, в которую преобразуются строки.</typeparam>
    /// <returns>Коллекция объектов типа <typeparamref name="T"/>.</returns>
    Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
        where T : class, new();

    /// <summary>
    /// Асинхронно выполняет параметризованный запрос,
    /// не возвращающий строки (INSERT, UPDATE, DELETE).
    /// </summary>
    /// <param name="sql">
    /// SQL-запрос с параметрами вида <c>@name</c>.
    /// </param>
    /// <param name="parameters">
    /// Значения параметров: ключ — имя без <c>@</c>, значение — значение параметра.
    /// Может быть <c>null</c>, если параметров нет.
    /// </param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Количество затронутых строк.</returns>
    Task<int> ExecuteAsync(
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default);
    
    Task<T> ExecuteInTransactionAsync<T>(
        Func<IOrmTransaction, Task<T>> operation,
        CancellationToken cancellationToken = default);
}