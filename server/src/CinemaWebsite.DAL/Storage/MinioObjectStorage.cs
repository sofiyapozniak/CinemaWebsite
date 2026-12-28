using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CinemaWebsite.DAL.Abstractions;
using Microsoft.Extensions.Options;

namespace CinemaWebsite.DAL.Storage;

public sealed class MinioObjectStorage(IOptions<MinioOptions> options) : IObjectStorage, IDisposable
{
    private AmazonS3Client? client;
    private AmazonS3Client Client
    {
        get
        {
            var settings = options.Value;
            if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.AccessKey) || string.IsNullOrWhiteSpace(settings.SecretKey))
                throw new StorageUnavailableException();
            return client ??= new AmazonS3Client(new BasicAWSCredentials(settings.AccessKey, settings.SecretKey),
                new AmazonS3Config { ServiceURL = settings.Endpoint, ForcePathStyle = true, AuthenticationRegion = "us-east-1", Timeout = TimeSpan.FromMinutes(10), MaxErrorRetry = 2 });
        }
    }

    public async Task PutAsync(string bucket, string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        try
        {
            await Client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = content,
                ContentType = contentType, AutoCloseStream = false }, cancellationToken);
        }
        catch (AmazonS3Exception) { throw new StorageUnavailableException(); }
        catch (HttpRequestException) { throw new StorageUnavailableException(); }
    }

    public async Task<StoredObject> GetAsync(string bucket, string key, long? start, long? end, CancellationToken cancellationToken)
    {
        try
        {
            var request = new GetObjectRequest { BucketName = bucket, Key = key };
            if (start.HasValue && end.HasValue) request.ByteRange = new ByteRange(start.Value, end.Value);
            var response = await Client.GetObjectAsync(request, cancellationToken);
            return new StoredObject(response.ResponseStream, response);
        }
        catch (AmazonS3Exception error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
        { throw new KeyNotFoundException("Файл не найден в хранилище."); }
        catch (AmazonS3Exception) { throw new StorageUnavailableException(); }
        catch (HttpRequestException) { throw new StorageUnavailableException(); }
    }

    public async Task DeleteAsync(string bucket, string key, CancellationToken cancellationToken)
    {
        try { await Client.DeleteObjectAsync(bucket, key, cancellationToken); }
        catch (AmazonS3Exception) { throw new StorageUnavailableException(); }
        catch (HttpRequestException) { throw new StorageUnavailableException(); }
    }

    public void Dispose() => client?.Dispose();
}
