using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using BookApp.Data;
using BookApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace BookApp.Controllers;

public partial class BooksController : Controller
{
    private const long MaxPdfUploadBytes = 104_857_600; // 100 MB
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public BooksController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<IActionResult> Index(string? search)
    {
        var query = _db.Books
            .Include(b => b.BookFile)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(b =>
                b.Title.ToLower().Contains(term) ||
                b.Author.ToLower().Contains(term) ||
                b.Language.ToLower().Contains(term));
        }

        var books = await query.OrderByDescending(b => b.Id).ToListAsync();
        var availableIds = books
            .Where(IsBookFileAvailable)
            .Select(b => b.Id)
            .ToHashSet();

        ViewData["Search"] = search;
        ViewData["AvailableFileBookIds"] = availableIds;
        return View(books);
    }

    [Authorize]
    public async Task<IActionResult> Details(int id, int? page)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book is null) return NotFound();

        // Automatically attach Phka Srapoun PDF if the book matches "ផ្កាស្រពោន" and has no file yet
        if (book.BookFile is null && book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            var pages = book.TotalPages > 1 ? book.TotalPages : 60;
            if (book.TotalPages <= 1) book.TotalPages = pages;
            book.BookFile = new BookFile
            {
                BookId = book.Id,
                FileName = "ប្រលោមលោក រឿងផ្កាស្រពោន - នូ ហាច.pdf",
                FilePath = "/books/phka-srapoun.pdf",
                TotalPages = pages,
                ViewCount = 1,
                HasStoredData = false,
                UploadedAt = DateTime.UtcNow
            };
            _db.BookFiles.Add(book.BookFile);
            await _db.SaveChangesAsync();
        }
        else if (book.BookFile is not null && IsBookFileAvailable(book))
        {
            book.BookFile.ViewCount++;
            await _db.SaveChangesAsync();
        }

        ViewData["IsFileAvailable"] = IsBookFileAvailable(book);
        ViewData["InitialPage"] = page is > 0 ? page.Value : 1;
        return View(book);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Pdf(int id, bool download = false, string? mode = null)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book is null) return NotFound();

        var fileName = !string.IsNullOrWhiteSpace(book.BookFile?.FileName)
            ? book.BookFile.FileName
            : $"{book.Title}.pdf";

        if (!fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            fileName += ".pdf";
        }

        var isRawStream = string.Equals(mode, "stream", StringComparison.OrdinalIgnoreCase);

        // 1. Serve directly from Database (BookFileContents) so deploys/restarts never break viewing
        var storedContent = await _db.BookFileContents
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.BookId == id);

        if (storedContent is { FileData.Length: > 0 })
        {
            var contentType = isRawStream
                ? "application/octet-stream"
                : (!string.IsNullOrWhiteSpace(storedContent.ContentType) ? storedContent.ContentType : "application/pdf");

            if (download)
            {
                return File(storedContent.FileData, "application/pdf", fileName);
            }

            if (!isRawStream)
            {
                SetInlineContentDisposition(fileName);
            }
            return File(storedContent.FileData, contentType, enableRangeProcessing: true);
        }

        // 2. Fallback to static/physical file in wwwroot (e.g., bundled /books/phka-srapoun.pdf)
        var candidatePath = book.BookFile?.FilePath;
        if (string.IsNullOrWhiteSpace(candidatePath) &&
            book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            candidatePath = "/books/phka-srapoun.pdf";
        }

        if (TryResolvePhysicalPath(candidatePath, out var physicalPath))
        {
            if (download)
            {
                return PhysicalFile(physicalPath, "application/pdf", fileName);
            }

            var contentType = isRawStream ? "application/octet-stream" : "application/pdf";
            if (!isRawStream)
            {
                SetInlineContentDisposition(fileName);
            }
            return PhysicalFile(physicalPath, contentType, enableRangeProcessing: true);
        }

        return NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult Create() => View();

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxPdfUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPdfUploadBytes)]
    public async Task<IActionResult> Create(Book book, IFormFile? pdfFile)
    {
        byte[]? pdfBytes = null;
        if (pdfFile is { Length: > 0 })
        {
            pdfBytes = await ReadAndValidatePdfAsync(pdfFile);
        }

        if (!ModelState.IsValid) return View(book);

        if (pdfBytes is { Length: > 0 } && book.TotalPages <= 1)
        {
            var detectedPages = TryDetectPdfPageCount(pdfBytes);
            if (detectedPages > 1)
            {
                book.TotalPages = detectedPages;
            }
        }

        _db.Books.Add(book);
        await _db.SaveChangesAsync();

        if (pdfBytes is { Length: > 0 } && pdfFile is not null)
        {
            await SavePdfToDatabaseAsync(book, Path.GetFileName(pdfFile.FileName), pdfBytes);
        }
        else if (book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            var pages = book.TotalPages > 1 ? book.TotalPages : 60;
            if (book.TotalPages <= 1)
            {
                book.TotalPages = pages;
            }
            _db.BookFiles.Add(new BookFile
            {
                BookId = book.Id,
                FileName = "ប្រលោមលោក រឿងផ្កាស្រពោន - នូ ហាច.pdf",
                FilePath = "/books/phka-srapoun.pdf",
                TotalPages = pages,
                ViewCount = 0,
                HasStoredData = false,
                UploadedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        TempData["SuccessMessage"] = $"បានបន្ថែមសៀវភៅ \"{book.Title}\" ដោយជោគជ័យ!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (book is null) return NotFound();

        ViewData["IsFileAvailable"] = IsBookFileAvailable(book);
        return View(book);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxPdfUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPdfUploadBytes)]
    public async Task<IActionResult> Edit(Book book, IFormFile? pdfFile)
    {
        byte[]? pdfBytes = null;
        if (pdfFile is { Length: > 0 })
        {
            pdfBytes = await ReadAndValidatePdfAsync(pdfFile);
        }

        if (!ModelState.IsValid)
        {
            book.BookFile = await _db.BookFiles.AsNoTracking().FirstOrDefaultAsync(bf => bf.BookId == book.Id);
            ViewData["IsFileAvailable"] = IsBookFileAvailable(book);
            return View(book);
        }

        if (pdfBytes is { Length: > 0 } && book.TotalPages <= 1)
        {
            var detectedPages = TryDetectPdfPageCount(pdfBytes);
            if (detectedPages > 1)
            {
                book.TotalPages = detectedPages;
            }
        }

        _db.Books.Update(book);
        await _db.SaveChangesAsync();

        if (pdfBytes is { Length: > 0 } && pdfFile is not null)
        {
            await SavePdfToDatabaseAsync(book, Path.GetFileName(pdfFile.FileName), pdfBytes);
        }
        else
        {
            var existingFile = await _db.BookFiles.FirstOrDefaultAsync(bf => bf.BookId == book.Id);
            if (existingFile is not null && existingFile.TotalPages != book.TotalPages)
            {
                existingFile.TotalPages = book.TotalPages;
                await _db.SaveChangesAsync();
            }
        }

        TempData["SuccessMessage"] = $"បានកែប្រែព័ត៌មានសៀវភៅ \"{book.Title}\" ដោយជោគជ័យ!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxPdfUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPdfUploadBytes)]
    public async Task<IActionResult> UploadPdf(int id, IFormFile? pdfFile)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book is null) return NotFound();

        if (pdfFile is null || pdfFile.Length == 0)
        {
            TempData["ErrorMessage"] = "សូមជ្រើសរើសឯកសារ PDF មុនពេលចុចបញ្ចូល។";
            return RedirectToAction(nameof(Details), new { id });
        }

        var pdfBytes = await ReadAndValidatePdfAsync(pdfFile);
        if (!ModelState.IsValid || pdfBytes is null)
        {
            TempData["ErrorMessage"] = "ឯកសារដែលបានជ្រើសរើសមិនមែនជាប្រភេទ PDF ត្រឹមត្រូវទេ (.pdf)។";
            return RedirectToAction(nameof(Details), new { id });
        }

        var detectedPages = TryDetectPdfPageCount(pdfBytes);
        if (detectedPages > 1 && book.TotalPages <= 1)
        {
            book.TotalPages = detectedPages;
        }

        await SavePdfToDatabaseAsync(book, Path.GetFileName(pdfFile.FileName), pdfBytes);

        TempData["SuccessMessage"] = $"បានបញ្ចូលឯកសារ PDF សម្រាប់សៀវភៅ \"{book.Title}\" រួចរាល់! ឥឡូវអ្នកអាចអានបានភ្លាមៗ។";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await _db.Books.FindAsync(id);
        if (book is null) return NotFound();
        var title = book.Title;
        _db.Books.Remove(book);
        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"បានលុបសៀវភៅ \"{title}\" រួចរាល់។";
        return RedirectToAction(nameof(Index));
    }

    private async Task<byte[]?> ReadAndValidatePdfAsync(IFormFile pdfFile)
    {
        if (!Path.GetExtension(pdfFile.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("pdfFile", "សូមជ្រើសរើសតែឯកសារប្រភេទ PDF ប៉ុណ្ណោះ (.pdf)។");
            return null;
        }

        using var ms = new MemoryStream((int)Math.Min(pdfFile.Length, MaxPdfUploadBytes));
        await pdfFile.CopyToAsync(ms);
        var bytes = ms.ToArray();

        // Check PDF magic header (%PDF-) within the first 1024 bytes
        var headerLen = Math.Min(bytes.Length, 1024);
        var headerStr = Encoding.ASCII.GetString(bytes, 0, headerLen);
        if (!headerStr.Contains("%PDF-", StringComparison.Ordinal))
        {
            ModelState.AddModelError("pdfFile", "ឯកសារនេះមិនមែនជាទម្រង់ PDF ត្រឹមត្រូវទេ។");
            return null;
        }

        return bytes;
    }

    private async Task SavePdfToDatabaseAsync(Book book, string fileName, byte[] pdfBytes)
    {
        var existingContent = await _db.BookFileContents.FirstOrDefaultAsync(c => c.BookId == book.Id);
        if (existingContent is null)
        {
            _db.BookFileContents.Add(new BookFileContent
            {
                BookId = book.Id,
                ContentType = "application/pdf",
                FileData = pdfBytes
            });
        }
        else
        {
            existingContent.ContentType = "application/pdf";
            existingContent.FileData = pdfBytes;
        }

        var existingFile = await _db.BookFiles.FirstOrDefaultAsync(bf => bf.BookId == book.Id);
        if (existingFile is null)
        {
            _db.BookFiles.Add(new BookFile
            {
                BookId = book.Id,
                FileName = fileName,
                FilePath = $"/Books/Pdf/{book.Id}",
                TotalPages = book.TotalPages,
                ViewCount = 0,
                HasStoredData = true,
                FileSize = pdfBytes.LongLength,
                UploadedAt = DateTime.UtcNow
            });
        }
        else
        {
            existingFile.FileName = fileName;
            existingFile.FilePath = $"/Books/Pdf/{book.Id}";
            existingFile.TotalPages = book.TotalPages;
            existingFile.HasStoredData = true;
            existingFile.FileSize = pdfBytes.LongLength;
            existingFile.UploadedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
    }

    private bool IsBookFileAvailable(Book book)
    {
        if (book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (book.BookFile is null)
        {
            return false;
        }

        if (book.BookFile.HasStoredData)
        {
            return true;
        }

        return TryResolvePhysicalPath(book.BookFile.FilePath, out _);
    }

    private bool TryResolvePhysicalPath(string? relativeUrlPath, out string physicalPath)
    {
        physicalPath = "";
        if (string.IsNullOrWhiteSpace(relativeUrlPath) || string.IsNullOrWhiteSpace(_env.WebRootPath))
        {
            return false;
        }

        if (relativeUrlPath.StartsWith("/Books/Pdf/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var trimmed = relativeUrlPath.Split('?', '#')[0].TrimStart('/', '\\');
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        var fullWebRoot = Path.GetFullPath(_env.WebRootPath);
        var candidate = Path.GetFullPath(Path.Combine(fullWebRoot, trimmed.Replace('/', Path.DirectorySeparatorChar)));
        if (!candidate.StartsWith(fullWebRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (System.IO.File.Exists(candidate))
        {
            physicalPath = candidate;
            return true;
        }

        return false;
    }

    private void SetInlineContentDisposition(string fileName)
    {
        var cd = new ContentDispositionHeaderValue("inline");
        cd.SetHttpFileName(fileName);
        Response.Headers[HeaderNames.ContentDisposition] = cd.ToString();
    }

    private static int TryDetectPdfPageCount(byte[] pdfBytes)
    {
        try
        {
            var rawText = Encoding.Latin1.GetString(pdfBytes);
            var detected = ExtractPageCountFromPdfText(rawText);
            if (detected > 0)
            {
                return Math.Clamp(detected, 1, 10000);
            }

            // Fallback for PDF 1.5+ compressed object streams (/ObjStm with /FlateDecode)
            var maxFromStreams = 0;
            var leafFromStreams = 0;
            foreach (Match m in PdfStreamRegex().Matches(rawText))
            {
                var start = m.Index + m.Length;
                var end = rawText.IndexOf("endstream", start, StringComparison.Ordinal);
                if (end <= start) continue;

                var streamLen = end - start;
                if (streamLen is < 8 or > 524_288) continue;

                if (TryInflatePdfStream(pdfBytes, start, streamLen, out var decompressedText))
                {
                    foreach (Match cm in PagesCountForwardRegex().Matches(decompressedText))
                    {
                        if (int.TryParse(cm.Groups[1].Value, out var c) && c > maxFromStreams)
                            maxFromStreams = c;
                    }
                    foreach (Match cm in PagesCountBackwardRegex().Matches(decompressedText))
                    {
                        if (int.TryParse(cm.Groups[1].Value, out var c) && c > maxFromStreams)
                            maxFromStreams = c;
                    }
                    leafFromStreams += SinglePageTypeRegex().Count(decompressedText);
                }
            }

            var total = Math.Max(maxFromStreams, leafFromStreams);
            return total > 0 ? Math.Clamp(total, 1, 10000) : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static int ExtractPageCountFromPdfText(string text)
    {
        var maxTreeCount = 0;
        foreach (Match m in PagesCountForwardRegex().Matches(text))
        {
            if (int.TryParse(m.Groups[1].Value, out var count) && count > maxTreeCount)
            {
                maxTreeCount = count;
            }
        }

        foreach (Match m in PagesCountBackwardRegex().Matches(text))
        {
            if (int.TryParse(m.Groups[1].Value, out var count) && count > maxTreeCount)
            {
                maxTreeCount = count;
            }
        }

        var leafCount = SinglePageTypeRegex().Count(text);
        return Math.Max(maxTreeCount, leafCount);
    }

    private static bool TryInflatePdfStream(byte[] pdfBytes, int offset, int length, out string text)
    {
        text = "";
        try
        {
            // Trim trailing CR/LF before endstream
            while (length > 0 && pdfBytes[offset + length - 1] is (byte)'\r' or (byte)'\n')
            {
                length--;
            }
            if (length <= 2) return false;

            using var input = new MemoryStream(pdfBytes, offset, length, writable: false);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            text = Encoding.Latin1.GetString(output.ToArray());
            return text.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    [GeneratedRegex(@"/Type\s*/Pages\b(?:(?!endobj)[\s\S]){0,600}?/Count\s+(\d+)")]
    private static partial Regex PagesCountForwardRegex();

    [GeneratedRegex(@"/Count\s+(\d+)(?:(?!endobj)[\s\S]){0,600}?/Type\s*/Pages\b")]
    private static partial Regex PagesCountBackwardRegex();

    [GeneratedRegex(@"/Type\s*/Page\b(?!s)")]
    private static partial Regex SinglePageTypeRegex();

    [GeneratedRegex(@"FlateDecode[\s\S]{0,240}?stream(?:\r\n|\n)")]
    private static partial Regex PdfStreamRegex();
}
