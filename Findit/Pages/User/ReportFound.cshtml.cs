using System.ComponentModel.DataAnnotations;
using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.User
{
    public class ReportFoundModel : PageModel
    {
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;     // gives us the path of the wwwroot folder

        // rules for the optional photos
        private const int MaxImages = 4;
        private const long MaxImageBytes = 5 * 1024 * 1024;   // 5 MB each
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        public ReportFoundModel(IConfiguration config, IWebHostEnvironment env)
        {
            _config = config;
            _env = env;
        }

        // ---------- form fields ----------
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
        [Required(ErrorMessage = "Date found is required.")]
        public DateTime? DateFound { get; set; } = DateTime.Today;

        [BindProperty]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a building and a floor / room.")]
        public int LocationId { get; set; }

        [BindProperty]
        public List<IFormFile> Images { get; set; } = new();     // optional photos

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

            // ignore empty file slots
            var files = Images.Where(f => f.Length > 0).ToList();

            // extra rules that data annotations cannot express
            if (DateFound.HasValue && DateFound.Value.Date > DateTime.Today)
                ModelState.AddModelError(nameof(DateFound), "Date found cannot be in the future.");
            if (CategoryId > 0 && !Categories.Any(c => c.Id == CategoryId))
                ModelState.AddModelError(nameof(CategoryId), "Please select a valid category.");
            if (LocationId > 0 && !Locations.Any(l => l.Id == LocationId))
                ModelState.AddModelError(nameof(LocationId), "Please select a valid location.");

            if (files.Count > MaxImages)
                ModelState.AddModelError(nameof(Images), $"You can upload at most {MaxImages} images.");
            foreach (var f in files)
            {
                string ext = Path.GetExtension(f.FileName).ToLowerInvariant();
                if (!AllowedExtensions.Contains(ext))
                    ModelState.AddModelError(nameof(Images), $"'{f.FileName}' is not an image (use jpg, png, gif or webp).");
                else if (f.Length > MaxImageBytes)
                    ModelState.AddModelError(nameof(Images), $"'{f.FileName}' is larger than 5 MB.");
            }

            if (!ModelState.IsValid)
                return Page();

            int userId = Access.GetUserId(HttpContext)!.Value;

            // 1) save the photos on disk (wwwroot/uploads/found) and remember their URLs
            var savedUrls = SaveImages(files);

            // 2) save the report + one found_item_image row per photo in ONE transaction
            //    (if anything fails nothing is stored)
            using var conn = ReportHelpers.Connect(_config);
            using var tx = conn.BeginTransaction();
            try
            {
                int newId = ReportHelpers.NextId(conn, tx, "found_report", "found_id");

                using (var cmd = new SqlCommand(@"
                    INSERT INTO found_report (found_id, item_name, description, color, date_found, report_status, user_id, category_id, location_id)
                    VALUES (@id, @name, @desc, @color, @date, 'pending_review', @uid, @cat, @loc)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@id", newId);
                    cmd.Parameters.AddWithValue("@name", ItemName.Trim());
                    cmd.Parameters.AddWithValue("@desc", ReportHelpers.ToDb(Description));
                    cmd.Parameters.AddWithValue("@color", ReportHelpers.ToDb(Color));
                    cmd.Parameters.AddWithValue("@date", DateFound!.Value.Date);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@cat", CategoryId);
                    cmd.Parameters.AddWithValue("@loc", LocationId);
                    cmd.ExecuteNonQuery();
                }

                // found_item_image is a weak entity: its key is (found_id, image_no)
                for (int i = 0; i < savedUrls.Count; i++)
                {
                    using var imgCmd = new SqlCommand(
                        "INSERT INTO found_item_image (found_id, image_no, image_url) VALUES (@fid, @no, @url)", conn, tx);
                    imgCmd.Parameters.AddWithValue("@fid", newId);
                    imgCmd.Parameters.AddWithValue("@no", i + 1);
                    imgCmd.Parameters.AddWithValue("@url", savedUrls[i]);
                    imgCmd.ExecuteNonQuery();
                }

                tx.Commit();

                TempData["SuccessMessage"] = $"Found report FR-{newId} submitted. Please hand the item to the Lost & Found office.";
                return RedirectToPage("/Claims/MyReports", new { tab = "found" });
            }
            catch (SqlException)
            {
                tx.Rollback();
                DeleteFiles(savedUrls);      // do not leave orphan photos on disk
                ModelState.AddModelError("", "Something went wrong while saving your report. Please try again.");
                return Page();
            }
        }

        // copies each uploaded photo to wwwroot/uploads/found under a random name; returns the URLs
        private List<string> SaveImages(List<IFormFile> files)
        {
            var urls = new List<string>();
            if (files.Count == 0) return urls;

            string folder = Path.Combine(_env.WebRootPath, "uploads", "found");
            Directory.CreateDirectory(folder);

            foreach (var f in files)
            {
                // random file name so two people can upload "photo.jpg" without overwriting each other
                string fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(f.FileName).ToLowerInvariant();
                using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create);
                f.CopyTo(stream);
                urls.Add("/uploads/found/" + fileName);
            }
            return urls;
        }

        private void DeleteFiles(List<string> urls)
        {
            foreach (var url in urls)
            {
                string path = Path.Combine(_env.WebRootPath, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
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
