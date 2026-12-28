using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class BookFileContent
{
    public int Id { get; set; }

    [Required]
    public int BookId { get; set; }

    [Required, StringLength(100)]
    public string ContentType { get; set; } = "application/pdf";

    [Required]
    public byte[] FileData { get; set; } = [];

    public Book? Book { get; set; }
}
