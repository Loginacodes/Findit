using System.ComponentModel.DataAnnotations;
using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.User
{
    public class ReportLostModel : PageModel
    {
        private readonly IConfiguration _config;

        public ReportLostModel(IConfiguration config)
        {
            _config = config;
        }

        // ---------- form fields (validated on the server with data annotations) ----------
        [BindProperty]
        [Required(ErrorMessage = "Item name is required.")]
        [StringLength(150, ErrorMessage = "Item name can be at most 150 characters.")]
        public string ItemName { get; set; } = "";

        [BindProperty]
        [StringLength(500, ErrorMessage = "Description can be at most 500 characters.")]
        public string? Description { get; set; }

        [BindProperty]
        [StringLength(50, ErrorMessage = "Color can be at most 50 characters.")]
        public string? Color { get; set; }

        [BindProperty]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
        public int CategoryId { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Date lost is required.")]
        public DateTime? DateLost { get; set; } = DateTime.Today;

        [BindProperty]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a building and a floor / room.")]
        public int LocationId { get; set; }

        // ---------- dropdown data ----------
        public List<CategoryRow> Categories { get; set; } = new();
        public List<LocationRow> Locations { get; set; } = new();

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            LoadDropdowns();
            return Page();
        }

        public IActionResult OnPost()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            LoadDropdowns();

            // extra rules that data annotations cannot express
            if (DateLost.HasValue && DateLost.Value.Date > DateTime.Today)
                ModelState.AddModelError(nameof(DateLost), "Date lost cannot be in the future.");
            if (CategoryId > 0 && !Categories.Any(c => c.Id == CategoryId))
                ModelState.AddModelError(nameof(CategoryId), "Please select a valid category.");
            if (LocationId > 0 && !Locations.Any(l => l.Id == LocationId))
                ModelState.AddModelError(nameof(LocationId), "Please select a valid location.");

            if (!ModelState.IsValid)
                return Page();      // show the form again with the error messages

            // the owner of the report is the signed-in user (never a fixed value)
            int userId = Access.GetUserId(HttpContext)!.Value;

            using var conn = ReportHelpers.Connect(_config);
            using var tx = conn.BeginTransaction();
            try
            {
                int newId = ReportHelpers.NextId(conn, tx, "lost_report", "lost_id");

                // every new report starts as pending_review until an administrator approves it
                using var cmd = new SqlCommand(@"
                    INSERT INTO lost_report (lost_id, item_name, description, color, date_lost, report_status, user_id, category_id, location_id)
                    VALUES (@id, @name, @desc, @color, @date, 'pending_review', @uid, @cat, @loc)", conn, tx);
                cmd.Parameters.AddWithValue("@id", newId);
                cmd.Parameters.AddWithValue("@name", ItemName.Trim());
                cmd.Parameters.AddWithValue("@desc", ReportHelpers.ToDb(Description));
                cmd.Parameters.AddWithValue("@color", ReportHelpers.ToDb(Color));
                cmd.Parameters.AddWithValue("@date", DateLost!.Value.Date);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@cat", CategoryId);
                cmd.Parameters.AddWithValue("@loc", LocationId);
                cmd.ExecuteNonQuery();

                tx.Commit();

                TempData["SuccessMessage"] = $"Lost report LR-{newId} submitted. An administrator will review it before it is published.";
                return RedirectToPage("/Claims/MyReports", new { tab = "lost" });
            }
            catch (SqlException)
            {
                tx.Rollback();
                ModelState.AddModelError("", "Something went wrong while saving your report. Please try again.");
                return Page();
            }
        }

        private void LoadDropdowns()
        {
            using var conn = ReportHelpers.Connect(_config);
            Categories = ReportHelpers.LoadCategories(conn);
            Locations = ReportHelpers.LoadLocations(conn);
        }
    }
}
