using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookApp.Models;

public class Book
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Title { get; set; } = "";

    [Required, StringLength(80)]
    public string Author { get; set; } = "";

    [Column(TypeName = "decimal(10,2)")]
    [Range(1, 500)]
    public decimal Price { get; set; }

    public BookFile? BookFile { get; set; }
}