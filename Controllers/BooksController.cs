using BookApp.Data;
using BookApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookApp.Controllers;

public class BooksController : Controller
{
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
            query = query.Where(b => b.Title.ToLower().Contains(term) || b.Author.ToLower().Contains(term));
        }

        var books = await query.OrderByDescending(b => b.Id).ToListAsync();
        ViewData["Search"] = search;
        return View(books);
    }

    public async Task<IActionResult> Details(int id, int? page)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (book is null) return NotFound();

        // Automatically attach Phka Srapoun PDF if the book matches "ផ្កាស្រពោន" and has no file yet
        if (book.BookFile is null && book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            book.BookFile = new BookFile
            {
                BookId = book.Id,
                FileName = "ប្រលោមលោក រឿងផ្កាស្រពោន - នូ ហាច.pdf",
                FilePath = "/books/phka-srapoun.pdf",
                TotalPages = 60,
                ViewCount = 1,
                UploadedAt = DateTime.UtcNow
            };
            _db.BookFiles.Add(book.BookFile);
            await _db.SaveChangesAsync();
        }
        else if (book.BookFile is not null)
        {
            book.BookFile.ViewCount++;
            await _db.SaveChangesAsync();
        }

        ViewData["InitialPage"] = page is > 0 ? page.Value : 1;
        return View(book);
    }

    [Authorize]
    [HttpGet]
    public IActionResult Create() => View();

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Book book, IFormFile? pdfFile)
    {
        if (pdfFile is { Length: > 0 } && !Path.GetExtension(pdfFile.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("pdfFile", "សូមជ្រើសរើសតែឯកសារប្រភេទ PDF ប៉ុណ្ណោះ (.pdf)។");
        }

        if (!ModelState.IsValid) return View(book);

        _db.Books.Add(book);
        await _db.SaveChangesAsync();

        if (pdfFile is { Length: > 0 })
        {
            var savedPath = await SavePdfFileAsync(pdfFile);
            _db.BookFiles.Add(new BookFile
            {
                BookId = book.Id,
                FileName = Path.GetFileName(pdfFile.FileName),
                FilePath = savedPath,
                TotalPages = 0,
                ViewCount = 0,
                UploadedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }
        else if (book.Title.Contains("ផ្កាស្រពោន", StringComparison.OrdinalIgnoreCase))
        {
            _db.BookFiles.Add(new BookFile
            {
                BookId = book.Id,
                FileName = "ប្រលោមលោក រឿងផ្កាស្រពោន - នូ ហាច.pdf",
                FilePath = "/books/phka-srapoun.pdf",
                TotalPages = 60,
                ViewCount = 0,
                UploadedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        TempData["SuccessMessage"] = $"បានបន្ថែមសៀវភៅ \"{book.Title}\" ដោយជោគជ័យ!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var book = await _db.Books
            .Include(b => b.BookFile)
            .FirstOrDefaultAsync(b => b.Id == id);
        return book is null ? NotFound() : View(book);
    }

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Book book, IFormFile? pdfFile)
    {
        if (pdfFile is { Length: > 0 } && !Path.GetExtension(pdfFile.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("pdfFile", "សូមជ្រើសរើសតែឯកសារប្រភេទ PDF ប៉ុណ្ណោះ (.pdf)។");
        }

        if (!ModelState.IsValid)
        {
            book.BookFile = await _db.BookFiles.AsNoTracking().FirstOrDefaultAsync(bf => bf.BookId == book.Id);
            return View(book);
        }

        _db.Books.Update(book);
        await _db.SaveChangesAsync();

        if (pdfFile is { Length: > 0 })
        {
            var savedPath = await SavePdfFileAsync(pdfFile);
            var existing = await _db.BookFiles.FirstOrDefaultAsync(bf => bf.BookId == book.Id);
            if (existing is null)
            {
                _db.BookFiles.Add(new BookFile
                {
                    BookId = book.Id,
                    FileName = Path.GetFileName(pdfFile.FileName),
                    FilePath = savedPath,
                    TotalPages = 0,
                    ViewCount = 0,
                    UploadedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.FileName = Path.GetFileName(pdfFile.FileName);
                existing.FilePath = savedPath;
                existing.UploadedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync();
        }

        TempData["SuccessMessage"] = $"បានកែប្រែព័ត៌មានសៀវភៅ \"{book.Title}\" ដោយជោគជ័យ!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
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

    private async Task<string> SavePdfFileAsync(IFormFile pdfFile)
    {
        var booksDir = Path.Combine(_env.WebRootPath, "books");
        Directory.CreateDirectory(booksDir);

        var uniqueName = $"book-{Guid.NewGuid():N}.pdf";
        var fullPath = Path.Combine(booksDir, uniqueName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await pdfFile.CopyToAsync(stream);

        return $"/books/{uniqueName}";
    }
}
