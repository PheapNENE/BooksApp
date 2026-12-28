using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class DataProtectionKeyRecord
{
    public int Id { get; set; }

    [StringLength(200)]
    public string? FriendlyName { get; set; }

    [Required]
    public string Xml { get; set; } = "";
}
