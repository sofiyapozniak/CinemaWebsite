namespace CinemaWebsite.DAL.Abstractions;

public interface IObjectStorage
{
    Task PutAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken);
    Task<StoredObject> GetAsync(string bucket, string key, long? start, long? end, CancellationToken cancellationToken);
    Task DeleteAsync(string bucket, string key, CancellationToken cancellationToken);
}

public sealed class StoredObject(Stream content, IDisposable owner) : IDisposable
{
    public Stream Content { get; } = content;
    public void Dispose() => owner.Dispose();
}

public sealed class StorageUnavailableException() : Exception("Хранилище файлов временно недоступно.");
