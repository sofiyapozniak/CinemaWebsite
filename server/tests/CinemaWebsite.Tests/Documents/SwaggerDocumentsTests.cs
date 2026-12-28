using System.Net;
using System.Text.Json;
using CinemaWebsite.Api.Controllers.Documents;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;

namespace CinemaWebsite.Tests.Documents;

public sealed class SwaggerDocumentsTests
{
    [Fact]
    public async Task SwaggerDescribesDocumentUploadAsMultipartFile()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(DocumentsController).Assembly);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.AddAuthorization();
        builder.Services.AddSwaggerGen(options =>
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "CinemaWebsite API", Version = "v1" }));

        await using var app = builder.Build();
        app.UseSwagger();
        app.UseSwaggerUI();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(addresses.Addresses)) };
        var ui = await client.GetStringAsync("/swagger/index.html");
        Assert.Contains("Swagger UI", ui);
        Assert.Contains("src=\"index.js\"", ui);
        var initializer = await client.GetStringAsync("/swagger/index.js");
        Assert.Contains("v1/swagger.json", initializer);

        using var document = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = document.RootElement.GetProperty("paths");
        var upload = paths.GetProperty("/api/documents/movie/{movieId}").GetProperty("post");
        var fields = upload.GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data")
            .GetProperty("schema").GetProperty("properties");
        Assert.Equal("string", fields.GetProperty("file").GetProperty("type").GetString());
        Assert.Equal("binary", fields.GetProperty("file").GetProperty("format").GetString());
        Assert.Equal("string", fields.GetProperty("documentType").GetProperty("type").GetString());

        using var request = new MultipartFormDataContent();
        using var response = await client.PostAsync("/api/documents/movie/1", request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
