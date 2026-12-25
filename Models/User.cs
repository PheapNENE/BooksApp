using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class User
{
    public int Id { get; set; }

    [Required]
    [StringLength(80)]
    public string FullName { get; set; } = "";

    [Required]
    [EmailAddress]
    [StringLength(120)]
    public string Email { get; set; } = "";

    [Required]
    [StringLength(255)]
    public string PasswordHash { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
