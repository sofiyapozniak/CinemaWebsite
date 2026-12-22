using CinemaWebsite.BLL.Services.Documents;
using CinemaWebsite.DAL.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CinemaWebsite.Api.Controllers.Documents;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(DocumentsService documents, IObjectStorage storage) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("movie/{movieId:long}")]
    public async Task<IActionResult> List(long movieId, CancellationToken token) => Ok(await documents.ListAsync(movieId, token));

    [Authorize(Roles = "admin")]
    [HttpPost("movie/{movieId:long}")]
    [RequestSizeLimit(530_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 530_000_000)]
    public async Task<IActionResult> Upload(long movieId, [FromForm] IFormFile file, [FromForm] string documentType, CancellationToken token) =>
        Ok(await documents.UploadAsync(movieId, file, documentType, token));

    [Authorize(Roles = "admin")]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken token) => await documents.DeleteAsync(id, token) ? NoContent() : NotFound();

    [AllowAnonymous]
    [HttpGet("{id:long}/content")]
    [HttpHead("{id:long}/content")]
    public async Task<IActionResult> Content(long id, CancellationToken token)
    {
        var document = await documents.FindAsync(id, token);
        if (document == null) return NotFound();
        long start = 0, end = document.SizeBytes - 1;
        var partial = false;
        if (Request.Headers.ContainsKey("Range"))
        {
            if (!RangeHeaderValue.TryParse(Request.Headers.Range.ToString(), out var range) || range.Unit != "bytes" || range.Ranges.Count != 1)
                return InvalidRange(document.SizeBytes);
            var item = range.Ranges.Single();
            if (item.From.HasValue) { start = item.From.Value; end = Math.Min(item.To ?? end, end); }
            else { if (item.To is null or <= 0) return InvalidRange(document.SizeBytes); start = Math.Max(0, document.SizeBytes - item.To.Value); }
            if (start > end || start >= document.SizeBytes) return InvalidRange(document.SizeBytes);
            partial = true;
        }
        using var content = HttpMethods.IsHead(Request.Method) ? null : await storage.GetAsync(document.BucketName, document.ObjectKey, partial ? start : null, partial ? end : null, token);
        Response.StatusCode = partial ? 206 : 200;
        Response.ContentType = document.ContentType;
        Response.ContentLength = end - start + 1;
        Response.Headers.AcceptRanges = "bytes";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "no-cache";
        if (partial) Response.Headers.ContentRange = $"bytes {start}-{end}/{document.SizeBytes}";
        if (content != null) await content.Content.CopyToAsync(Response.Body, token);
        return new EmptyResult();
    }

    private IActionResult InvalidRange(long size)
    {
        Response.Headers.ContentRange = $"bytes */{size}";
        return StatusCode(416);
    }
}
