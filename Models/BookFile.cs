using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class BookFile
{
    public int Id { get; set; }

    [Required]
    public int BookId { get; set; }

    [Required, StringLength(200)]
    public string FileName { get; set; } = "";

    [Required, StringLength(300)]
    public string FilePath { get; set; } = "";

    public int TotalPages { get; set; }

    public int ViewCount { get; set; }

    public bool HasStoredData { get; set; }

    public long FileSize { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Book? Book { get; set; }
}
