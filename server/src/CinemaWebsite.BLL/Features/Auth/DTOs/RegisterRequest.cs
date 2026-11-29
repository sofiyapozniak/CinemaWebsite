
using System.ComponentModel.DataAnnotations;

namespace CinemaWebsite.BLL.Features.Auth.DTOs;

public class RegisterRequest
{
    [Required(ErrorMessage = "Имя обязательно для заполнения.")]
    [MaxLength(100)]
    [RegularExpression(
        @"^[A-Za-zА-Яа-яЁё]+$",
        ErrorMessage = "Имя должно содержать только русские или английские буквы.")]
    public string FirstName { get; set; } = null!;

    [Required(ErrorMessage = "Фамилия обязательна для заполнения.")]
    [MaxLength(100)]
    [RegularExpression(
        @"^[A-Za-zА-Яа-яЁё]+$",
        ErrorMessage = "Фамилия должна содержать только русские или английские буквы.")]
    public string LastName { get; set; } = null!;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; set; } = null!;

    [Phone]
    [MaxLength(20)]
    public string? Phone { get; set; }

    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string Password { get; set; } = null!;
}
