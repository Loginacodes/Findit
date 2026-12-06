using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class VerifyClaimModel : PageModel
    {
        private readonly IConfiguration _config;

        public VerifyClaimModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public int ClaimId { get; set; }

        [BindProperty]
        public string VerificationResult { get; set; } = "approved";

        [BindProperty]
        public string? Notes { get; set; }

        public bool ClaimFound { get; set; }
        public string ClaimStatus { get; set; } = "";
        public string ClaimDateText { get; set; } = "";
        public string ClaimDetails { get; set; } = "";
        public int ClaimantUserId { get; set; }
        public string ClaimantName { get; set; } = "";
        public string ClaimantEmail { get; set; } = "";
        public string ClaimantPhone { get; set; } = "";

        public int FoundId { get; set; }
        public string FoundItemName { get; set; } = "";
        public string StorageLocation { get; set; } = "Not in storage yet";
        public string? FoundImageUrl { get; set; }

        public List<HistoryRow> History { get; set; } = new();

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleStaffMember);
            if (guard != null) return guard;

            if (ClaimId <= 0) ClaimId = 301;

            LoadClaimData();
            return Page();
        }

        // 7efz el verification record w ta7deeth el claim w el notification
        public IActionResult OnPostSave()
        {
            var guard = Access.RequireRole(this, Access.RoleStaffMember);
            if (guard != null) return guard;

            string[] validResults = { "approved", "rejected", "escalated", "more_info_needed" };
            if (!validResults.Contains(VerificationResult))
            {
                TempData["ErrorMessage"] = "Invalid verification result.";
                return RedirectToPage(new { claimId = ClaimId });
            }

            LoadClaimData();
            if (!ClaimFound) return RedirectToPage("/Claims/AssignedClaims");

            int staffId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();
            using var tx = conn.BeginTransaction();

            try
            {
                // 1) insert fel verification_record
                int nextVerId;
                using (var idCmd = new SqlCommand("SELECT ISNULL(MAX(verification_id), 400) + 1 FROM verification_record", conn, tx))
                    nextVerId = Convert.ToInt32(idCmd.ExecuteScalar());

                using (var insVer = new SqlCommand(@"
                    INSERT INTO verification_record (verification_id, result, notes, claim_id, staff_user_id)
                    VALUES (@vid, @res, @notes, @cid, @sid)", conn, tx))
                {
                    insVer.Parameters.AddWithValue("@vid", nextVerId);
                    insVer.Parameters.AddWithValue("@res", VerificationResult);
                    insVer.Parameters.AddWithValue("@notes", string.IsNullOrWhiteSpace(Notes) ? DBNull.Value : Notes.Trim());
                    insVer.Parameters.AddWithValue("@cid", ClaimId);
                    insVer.Parameters.AddWithValue("@sid", staffId);
                    insVer.ExecuteNonQuery();
                }

                // 2) update el claim_status (more_info_needed -> under_review)
                string newClaimStatus = VerificationResult == "more_info_needed" ? "under_review" : VerificationResult;
                using (var upClaim = new SqlCommand(
                    "UPDATE claim SET claim_status = @st, assigned_staff_id = @sid WHERE claim_id = @cid", conn, tx))
                {
                    upClaim.Parameters.AddWithValue("@st", newClaimStatus);
                    upClaim.Parameters.AddWithValue("@sid", staffId);
                    upClaim.Parameters.AddWithValue("@cid", ClaimId);
                    upClaim.ExecuteNonQuery();
                }

                // 3) law approved n7adeth el found_report yeb2a claimed
                if (VerificationResult == "approved")
                {
                    using var upFound = new SqlCommand(
                        "UPDATE found_report SET report_status = 'claimed' WHERE found_id = @fid", conn, tx);
                    upFound.Parameters.AddWithValue("@fid", FoundId);
                    upFound.ExecuteNonQuery();
                }

                // 4) neb3at notification lel claimant
                int nextNotifId;
                using (var nidCmd = new SqlCommand("SELECT ISNULL(MAX(notification_id), 500) + 1 FROM notification", conn, tx))
                    nextNotifId = Convert.ToInt32(nidCmd.ExecuteScalar());

                string notifMsg = $"Update on your claim CL-{ClaimId} ({FoundItemName}): {VerificationResult}.";
                using (var insNotif = new SqlCommand(@"
                    INSERT INTO notification (notification_id, type, message, sent_on, user_id)
                    VALUES (@nid, 'claim_decision', @msg, GETDATE(), @uid)", conn, tx))
                {
                    insNotif.Parameters.AddWithValue("@nid", nextNotifId);
                    insNotif.Parameters.AddWithValue("@msg", notifMsg);
                    insNotif.Parameters.AddWithValue("@uid", ClaimantUserId);
                    insNotif.ExecuteNonQuery();
                }

                tx.Commit();
                TempData["SuccessMessage"] = $"Verification saved ({VerificationResult}).";
            }
            catch
            {
                tx.Rollback();
                TempData["ErrorMessage"] = "Could not save verification result.";
            }

            return RedirectToPage(new { claimId = ClaimId });
        }

        private void LoadClaimData()
        {
            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bengeeb bayanat el claim w el claimant w el found item
            using (var cmd = new SqlCommand(@"
                SELECT cl.claim_id, cl.claim_date, cl.claim_details, cl.claim_status,
                       cl.claimant_user_id, u.name AS claimant_name, u.email, ISNULL(u.phone, '') AS phone,
                       f.found_id, f.item_name,
                       (SELECT TOP 1 image_url FROM found_item_image i WHERE i.found_id = f.found_id ORDER BY i.image_no) AS img,
                       (SELECT TOP 1 l.building + ' - ' + ISNULL(l.room, '')
                        FROM storage_record sr
                        JOIN location l ON sr.location_id = l.location_id
                        WHERE sr.found_id = f.found_id
                        ORDER BY sr.stored_on DESC) AS storage_loc
                FROM claim cl
                JOIN users u ON cl.claimant_user_id = u.user_id
                JOIN found_report f ON cl.found_id = f.found_id
                WHERE cl.claim_id = @cid", conn))
            {
                cmd.Parameters.AddWithValue("@cid", ClaimId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    ClaimFound = true;
                    ClaimStatus = r["claim_status"].ToString() ?? "";
                    ClaimDateText = Convert.ToDateTime(r["claim_date"]).ToString("dd MMM yyyy");
                    ClaimDetails = r["claim_details"].ToString() ?? "";
                    ClaimantUserId = Convert.ToInt32(r["claimant_user_id"]);
                    ClaimantName = r["claimant_name"].ToString() ?? "";
                    ClaimantEmail = r["email"].ToString() ?? "";
                    ClaimantPhone = r["phone"].ToString() ?? "";
                    FoundId = Convert.ToInt32(r["found_id"]);
                    FoundItemName = r["item_name"].ToString() ?? "";
                    FoundImageUrl = r["img"] == DBNull.Value ? null : r["img"].ToString();
                    if (r["storage_loc"] != DBNull.Value)
                        StorageLocation = r["storage_loc"].ToString() ?? StorageLocation;
                }
            }

            if (!ClaimFound) return;

            // bengeeb el verification history bta3 el claim da
            using (var hCmd = new SqlCommand(@"
                SELECT v.verification_id, u.name AS staff_name, v.result, ISNULL(v.notes, '') AS notes
                FROM verification_record v
                JOIN users u ON v.staff_user_id = u.user_id
                WHERE v.claim_id = @cid
                ORDER BY v.verification_id DESC", conn))
            {
                hCmd.Parameters.AddWithValue("@cid", ClaimId);
                using var hr = hCmd.ExecuteReader();
                while (hr.Read())
                {
                    History.Add(new HistoryRow
                    {
                        VerificationId = Convert.ToInt32(hr["verification_id"]),
                        StaffName = hr["staff_name"].ToString() ?? "",
                        Result = hr["result"].ToString() ?? "",
                        Notes = hr["notes"].ToString() ?? ""
                    });
                }
            }
        }

        public class HistoryRow
        {
            public int VerificationId { get; set; }
            public string StaffName { get; set; } = "";
            public string Result { get; set; } = "";
            public string Notes { get; set; } = "";
        }
    }
}
