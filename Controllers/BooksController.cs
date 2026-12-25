using BookApp.Data;
using BookApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookApp.Controllers;

public class BooksController : Controller
{
    private readonly AppDbContext _db;
    public BooksController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? search)
    {
        var query = _db.Books.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(b => b.Title.ToLower().Contains(term) || b.Author.ToLower().Contains(term));
        }

        var books = await query.OrderByDescending(b => b.Id).ToListAsync();
        ViewData["Search"] = search;
        return View(books);
    }

    public async Task<IActionResult> Details(int id)
    {
        var book = await _db.Books.FindAsync(id);
        if (book is null) return NotFound();
        return View(book);
    }

    [Authorize]
    [HttpGet]
    public IActionResult Create() => View();

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Book book)
    {
        if (!ModelState.IsValid) return View(book);
        _db.Books.Add(book);
        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"បានបន្ថែមសៀវភៅ \"{book.Title}\" ដោយជោគជ័យ!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var book = await _db.Books.FindAsync(id);
        return book is null ? NotFound() : View(book);
    }

    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Book book)
    {
        if (!ModelState.IsValid) return View(book);
        _db.Books.Update(book);
        await _db.SaveChangesAsync();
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
}