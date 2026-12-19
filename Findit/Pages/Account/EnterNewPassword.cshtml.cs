using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Findit.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Account;

public class EnterNewPasswordModel : PageModel
{
    private readonly DB _db;
    public EnterNewPasswordModel(DB db) => _db = db;

    [BindProperty] public string NewPassword { get; set; } = "";
    [BindProperty] public string ConfirmPassword { get; set; } = "";
    public string? ErrorMessage { get; set; }

    public IActionResult OnGet()
    {
        if (HttpContext.Session.GetString("ResetVerified") != "true")
            return RedirectToPage("/Account/ForgotPassword");
        return Page();
    }

    public IActionResult OnPost()
    {
        var email = HttpContext.Session.GetString("ResetEmail");
        if (string.IsNullOrEmpty(email) || HttpContext.Session.GetString("ResetVerified") != "true")
            return RedirectToPage("/Account/ForgotPassword");

        if (string.IsNullOrWhiteSpace(NewPassword))
        {
            ErrorMessage = "Please enter a new password.";
            return Page();
        }

        if (NewPassword.Length < 8 || !Regex.IsMatch(NewPassword, "[A-Za-z]") || !Regex.IsMatch(NewPassword, "[0-9]"))
        {
            ErrorMessage = "Password must be at least 8 characters and contain letters and numbers.";
            return Page();
        }

        if (NewPassword != ConfirmPassword)
        {
            ErrorMessage = "Passwords do not match.";
            return Page();
        }
        // Update the password in the database
        _db.ExecuteNonQuery(
            "UPDATE users SET password_hash = @hash WHERE email = @email",
            new SqlParameter("@hash", DB.HashPassword(NewPassword)),
            new SqlParameter("@email", email));

        HttpContext.Session.Remove("ResetEmail");
        HttpContext.Session.Remove("ResetCode");
        HttpContext.Session.Remove("ResetVerified");

        return RedirectToPage("/Account/SignIn");
    }
}