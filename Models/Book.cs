using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class Book
{
    public int Id { get; set; }

    [Required(ErrorMessage = "សូមបញ្ចូលចំណងជើងសៀវភៅ។")]
    [StringLength(100)]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "សូមបញ្ចូលឈ្មោះអ្នកនិពន្ធ។")]
    [StringLength(80)]
    public string Author { get; set; } = "";

    [Required(ErrorMessage = "សូមជ្រើសរើសភាសាសៀវភៅ។")]
    [StringLength(50)]
    public string Language { get; set; } = "ខ្មែរ";

    [Range(1, 10000, ErrorMessage = "ចំនួនទំព័រត្រូវចាប់ពី 1 ដល់ 10,000 ទំព័រ។")]
    public int TotalPages { get; set; } = 1;

    public BookFile? BookFile { get; set; }
}
