using System.ComponentModel.DataAnnotations;

namespace BookApp.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "សូមបញ្ចូលអ៊ីមែលរបស់អ្នក (Email is required)")]
    [EmailAddress(ErrorMessage = "ទម្រង់អ៊ីមែលមិនត្រឹមត្រូវទេ (Invalid email format)")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "សូមបញ្ចូលពាក្យសម្ងាត់ (Password is required)")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "សូមបញ្ចូលឈ្មោះពេញរបស់អ្នក (Full name is required)")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "ឈ្មោះត្រូវមានចន្លោះពី 2 ទៅ 80 តួអក្សរ")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "សូមបញ្ចូលអ៊ីមែល (Email is required)")]
    [EmailAddress(ErrorMessage = "ទម្រង់អ៊ីមែលមិនត្រឹមត្រូវទេ (Invalid email format)")]
    [StringLength(120)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "សូមបញ្ចូលពាក្យសម្ងាត់ (Password is required)")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "ពាក្យសម្ងាត់ត្រូវមានយ៉ាងតិច 6 តួអក្សរ")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "សូមបញ្ជាក់ពាក្យសម្ងាត់ម្ដងទៀត")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "ពាក្យសម្ងាត់ទាំងពីរមិនដូចគ្នាទេ (Passwords do not match)")]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}
