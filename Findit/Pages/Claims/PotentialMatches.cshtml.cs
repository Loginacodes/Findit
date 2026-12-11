using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class PotentialMatchesModel : PageModel
    {
        private readonly IConfiguration _config;

        public PotentialMatchesModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public int LostId { get; set; }

        public bool ReportFound { get; set; }
        public string LostItemName { get; set; } = "";
        public string LostDescription { get; set; } = "";
        public string LostMeta { get; set; } = "";
        public string LostStatus { get; set; } = "";

        public List<MatchItem> MatchesList { get; set; } = new();

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (LostId <= 0) LostId = 101;

            LoadLostReportAndMatches();
            return Page();
        }

        private void LoadLostReportAndMatches()
        {
            int userId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bengeeb el lost report bta3 el user
            using (var cmd = new SqlCommand(@"
                SELECT lr.item_name, ISNULL(lr.description, '') AS description, lr.color,
                       lr.date_lost, lr.report_status, c.name AS cat_name, l.building, l.room
                FROM lost_report lr
                JOIN category c ON lr.category_id = c.category_id
                JOIN location l ON lr.location_id = l.location_id
                WHERE lr.lost_id = @lid AND lr.user_id = @uid", conn))
            {
                cmd.Parameters.AddWithValue("@lid", LostId);
                cmd.Parameters.AddWithValue("@uid", userId);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    ReportFound = true;
                    LostItemName = reader["item_name"].ToString() ?? "";
                    LostDescription = reader["description"].ToString() ?? "";
                    LostStatus = reader["report_status"].ToString() ?? "";
                    string dateTxt = Convert.ToDateTime(reader["date_lost"]).ToString("dd MMM yyyy");
                    LostMeta = $"{reader["cat_name"]} • {reader["building"]} ({reader["room"]}) • Lost on {dateTxt}";
                }
            }

            if (!ReportFound) return;

            // bengeeb el found reports elly et3mlaha match m3 el lost report da
            using (var mCmd = new SqlCommand(@"
                SELECT m.found_id, m.match_status, m.match_date,
                       f.item_name, ISNULL(f.description, '') AS description, f.date_found,
                       c.name AS cat_name, l.building, l.room,
                       (SELECT TOP 1 image_url FROM found_item_image i WHERE i.found_id = f.found_id ORDER BY i.image_no) AS img
                FROM matches m
                JOIN found_report f ON m.found_id = f.found_id
                JOIN category c ON f.category_id = c.category_id
                JOIN location l ON f.location_id = l.location_id
                WHERE m.lost_id = @lid AND m.match_status IN ('suggested', 'confirmed')
                ORDER BY m.match_date DESC", conn))
            {
                mCmd.Parameters.AddWithValue("@lid", LostId);

                using var r = mCmd.ExecuteReader();
                while (r.Read())
                {
                    string dateFound = Convert.ToDateTime(r["date_found"]).ToString("dd MMM yyyy");
                    MatchesList.Add(new MatchItem
                    {
                        FoundId = Convert.ToInt32(r["found_id"]),
                        ItemName = r["item_name"].ToString() ?? "",
                        Description = r["description"].ToString() ?? "",
                        Meta = $"{r["cat_name"]} • {r["building"]} ({r["room"]}) • Found on {dateFound}",
                        MatchStatus = r["match_status"].ToString() ?? "",
                        ImageUrl = r["img"] == DBNull.Value ? null : r["img"].ToString()
                    });
                }
            }
        }

        public class MatchItem
        {
            public int FoundId { get; set; }
            public string ItemName { get; set; } = "";
            public string Description { get; set; } = "";
            public string Meta { get; set; } = "";
            public string MatchStatus { get; set; } = "";
            public string? ImageUrl { get; set; }
        }
    }
}
