namespace CinemaWebsite.DAL.Storage;

public sealed class MinioOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = "http://aistor:9000";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
}
