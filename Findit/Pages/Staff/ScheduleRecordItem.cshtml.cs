using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class ScheduleRecordItemModel : PageModel
{
    private readonly string _connectionString;

    public ScheduleRecordItemModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    public List<ApprovedClaimReturnRow> ApprovedClaims { get; set; } = new();
    public List<UserOption> RegisteredUsers { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public int SelectedClaimId { get; set; }

    public string SelectedClaimLabel { get; set; } = string.Empty;

    [BindProperty]
    public DateTime ScheduledCollectionDate { get; set; }

    [BindProperty]
    public string CollectionLocation { get; set; } = string.Empty;

    [BindProperty]
    public int RecipientUserId { get; set; }

    [BindProperty]
    public DateTime ReturnDate { get; set; }

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public void OnGet()
    {
        var now = DateTime.Now;
        var cleanNow = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        ScheduledCollectionDate = cleanNow.AddDays(1);
        ReturnDate = cleanNow;

        LoadPageData(applySelectedReturnValues: true);
    }

    public IActionResult OnPostSelectClaim(int claimId)
    {
        SelectedClaimId = claimId;
        ModelState.Clear();
        LoadPageData(applySelectedReturnValues: true);
        return Page();
    }

    public IActionResult OnPostScheduleCollection()
    {
        if (SelectedClaimId <= 0 || string.IsNullOrWhiteSpace(CollectionLocation))
        {
            ErrorMessage = "Please select an approved claim and enter a collection location.";
            LoadPageData();
            return Page();
        }

        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            if (!IsActiveStaff(con, StaffUserId))
            {
                ErrorMessage = "Only an active Staff Member can schedule item collections.";
                LoadPageData();
                return Page();
            }

            using var tx = con.BeginTransaction();

            const string claimLookupSql = @"
                SELECT c.claim_id, c.claim_status, c.claimant_user_id, fr.item_name
                FROM dbo.claim c
                INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
                WHERE c.claim_id = @claim_id;";

            int claimantUserId;
            string claimStatus;
            string itemName;

            using (var cmd = new SqlCommand(claimLookupSql, con, tx))
            {
                cmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                {
                    tx.Rollback();
                    ErrorMessage = $"Claim #{SelectedClaimId} was not found.";
                    LoadPageData();
                    return Page();
                }

                claimStatus = reader["claim_status"]?.ToString() ?? "";
                claimantUserId = Convert.ToInt32(reader["claimant_user_id"]);
                itemName = reader["item_name"]?.ToString() ?? "item";
            }

            if (!string.Equals(claimStatus, "approved", StringComparison.OrdinalIgnoreCase))
            {
                tx.Rollback();
                ErrorMessage = $"Claim #{SelectedClaimId} must be approved before scheduling a return.";
                LoadPageData();
                return Page();
            }

            var effectiveRecipientId = RecipientUserId > 0 ? RecipientUserId : claimantUserId;
            var cleanLocation = CollectionLocation.Trim();

            const string existsReturnSql = @"
                SELECT return_id, return_date
                FROM dbo.item_return
                WHERE claim_id = @claim_id;";

            int? existingReturnId = null;
            bool isAlreadyReturned = false;

            using (var checkCmd = new SqlCommand(existsReturnSql, con, tx))
            {
                checkCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                using var checkReader = checkCmd.ExecuteReader();
                if (checkReader.Read())
                {
                    existingReturnId = Convert.ToInt32(checkReader["return_id"]);
                    isAlreadyReturned = checkReader["return_date"] != DBNull.Value;
                }
            }

            if (isAlreadyReturned)
            {
                tx.Rollback();
                ErrorMessage = $"Claim #{SelectedClaimId} already has a completed return recorded.";
                LoadPageData();
                return Page();
            }

            if (existingReturnId.HasValue)
            {
                const string updateScheduleSql = @"
                    UPDATE dbo.item_return
                    SET scheduled_collection_date = @scheduled_date,
                        collection_location = @collection_location,
                        staff_user_id = @staff_user_id,
                        recipient_user_id = @recipient_user_id
                    WHERE claim_id = @claim_id;";

                using var updCmd = new SqlCommand(updateScheduleSql, con, tx);
                updCmd.Parameters.Add("@scheduled_date", System.Data.SqlDbType.DateTime).Value = ScheduledCollectionDate;
                updCmd.Parameters.Add("@collection_location", System.Data.SqlDbType.VarChar, 200).Value = cleanLocation;
                updCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                updCmd.Parameters.Add("@recipient_user_id", System.Data.SqlDbType.Int).Value = effectiveRecipientId;
                updCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                updCmd.ExecuteNonQuery();
            }
            else
            {
                const string insertReturnSql = @"
                    INSERT INTO dbo.item_return (
                        return_id,
                        scheduled_collection_date,
                        collection_location,
                        return_date,
                        claim_id,
                        staff_user_id,
                        recipient_user_id
                    )
                    VALUES (
                        (SELECT ISNULL(MAX(return_id), 0) + 1 FROM dbo.item_return WITH (UPDLOCK, HOLDLOCK)),
                        @scheduled_date,
                        @collection_location,
                        NULL,
                        @claim_id,
                        @staff_user_id,
                        @recipient_user_id
                    );";

                using var insCmd = new SqlCommand(insertReturnSql, con, tx);
                insCmd.Parameters.Add("@scheduled_date", System.Data.SqlDbType.DateTime).Value = ScheduledCollectionDate;
                insCmd.Parameters.Add("@collection_location", System.Data.SqlDbType.VarChar, 200).Value = cleanLocation;
                insCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                insCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                insCmd.Parameters.Add("@recipient_user_id", System.Data.SqlDbType.Int).Value = effectiveRecipientId;
                insCmd.ExecuteNonQuery();
            }

            const string insertNotifSql = @"
                INSERT INTO dbo.notification (
                    notification_id,
                    type,
                    message,
                    sent_on,
                    user_id
                )
                VALUES (
                    (SELECT ISNULL(MAX(notification_id), 0) + 1 FROM dbo.notification WITH (UPDLOCK, HOLDLOCK)),
                    'collection',
                    @message,
                    GETDATE(),
                    @user_id
                );";

            var notifMessage = $"Collection for '{itemName}' (Claim #{SelectedClaimId}) scheduled for {ScheduledCollectionDate:dd MMM yyyy HH:mm} at {cleanLocation}.";
            using (var notifCmd = new SqlCommand(insertNotifSql, con, tx))
            {
                notifCmd.Parameters.Add("@message", System.Data.SqlDbType.VarChar, 500).Value = notifMessage;
                notifCmd.Parameters.Add("@user_id", System.Data.SqlDbType.Int).Value = effectiveRecipientId;
                notifCmd.ExecuteNonQuery();
            }

            tx.Commit();
            StatusMessage = $"Collection scheduled for Claim #{SelectedClaimId} ({itemName}).";
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadPageData();
        return Page();
    }

    public IActionResult OnPostConfirmHandover()
    {
        if (SelectedClaimId <= 0 || RecipientUserId <= 0)
        {
            ErrorMessage = "Please select an approved claim and a valid recipient user.";
            LoadPageData();
            return Page();
        }

        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            if (!IsActiveStaff(con, StaffUserId))
            {
                ErrorMessage = "Only an active Staff Member can confirm item handovers.";
                LoadPageData();
                return Page();
            }

            using var tx = con.BeginTransaction();

            const string lookupSql = @"
                SELECT c.found_id, c.claim_status, fr.item_name
                FROM dbo.claim c
                INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
                WHERE c.claim_id = @claim_id;";

            int foundId;
            string claimStatus;
            string itemName;

            using (var lookupCmd = new SqlCommand(lookupSql, con, tx))
            {
                lookupCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                using var reader = lookupCmd.ExecuteReader();
                if (!reader.Read())
                {
                    tx.Rollback();
                    ErrorMessage = $"Claim #{SelectedClaimId} was not found.";
                    LoadPageData();
                    return Page();
                }

                foundId = Convert.ToInt32(reader["found_id"]);
                claimStatus = reader["claim_status"]?.ToString() ?? "";
                itemName = reader["item_name"]?.ToString() ?? "item";
            }

            if (!string.Equals(claimStatus, "approved", StringComparison.OrdinalIgnoreCase))
            {
                tx.Rollback();
                ErrorMessage = $"Claim #{SelectedClaimId} must be approved before confirming handover.";
                LoadPageData();
                return Page();
            }

            var effectiveReturnDate = ReturnDate == default ? DateTime.Now : ReturnDate;
            var fallbackLocation = string.IsNullOrWhiteSpace(CollectionLocation)
                ? "Lost & Found Office"
                : CollectionLocation.Trim();

            const string updateReturnSql = @"
                UPDATE dbo.item_return
                SET return_date = @return_date,
                    staff_user_id = @staff_user_id,
                    recipient_user_id = @recipient_user_id
                WHERE claim_id = @claim_id;";

            int rowsAffected;
            using (var updCmd = new SqlCommand(updateReturnSql, con, tx))
            {
                updCmd.Parameters.Add("@return_date", System.Data.SqlDbType.DateTime).Value = effectiveReturnDate;
                updCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                updCmd.Parameters.Add("@recipient_user_id", System.Data.SqlDbType.Int).Value = RecipientUserId;
                updCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                rowsAffected = updCmd.ExecuteNonQuery();
            }

            if (rowsAffected == 0)
            {
                const string insertReturnSql = @"
                    INSERT INTO dbo.item_return (
                        return_id,
                        scheduled_collection_date,
                        collection_location,
                        return_date,
                        claim_id,
                        staff_user_id,
                        recipient_user_id
                    )
                    VALUES (
                        (SELECT ISNULL(MAX(return_id), 0) + 1 FROM dbo.item_return WITH (UPDLOCK, HOLDLOCK)),
                        @scheduled_date,
                        @collection_location,
                        @return_date,
                        @claim_id,
                        @staff_user_id,
                        @recipient_user_id
                    );";

                using var insCmd = new SqlCommand(insertReturnSql, con, tx);
                insCmd.Parameters.Add("@scheduled_date", System.Data.SqlDbType.DateTime).Value = effectiveReturnDate;
                insCmd.Parameters.Add("@collection_location", System.Data.SqlDbType.VarChar, 200).Value = fallbackLocation;
                insCmd.Parameters.Add("@return_date", System.Data.SqlDbType.DateTime).Value = effectiveReturnDate;
                insCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = SelectedClaimId;
                insCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                insCmd.Parameters.Add("@recipient_user_id", System.Data.SqlDbType.Int).Value = RecipientUserId;
                insCmd.ExecuteNonQuery();
            }

            const string updateFoundSql = @"
                UPDATE dbo.found_report
                SET report_status = 'returned'
                WHERE found_id = @found_id;";

            using (var foundCmd = new SqlCommand(updateFoundSql, con, tx))
            {
                foundCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = foundId;
                foundCmd.ExecuteNonQuery();
            }

            tx.Commit();
            StatusMessage = $"Handover confirmed for Claim #{SelectedClaimId} ({itemName}). Found item marked as 'returned'.";
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadPageData();
        return Page();
    }

    private bool IsActiveStaff(SqlConnection con, int userId)
    {
        const string sql = @"
            SELECT u.name
            FROM dbo.users u
            INNER JOIN dbo.role r ON u.role_id = r.role_id
            WHERE u.user_id = @user_id
              AND u.account_status = 'active'
              AND r.role_name = 'Staff Member';";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@user_id", System.Data.SqlDbType.Int).Value = userId;
        var name = cmd.ExecuteScalar()?.ToString();

        if (!string.IsNullOrWhiteSpace(name))
        {
            LoggedInStaff = name;
            return true;
        }

        return false;
    }

    private void LoadPageData(bool applySelectedReturnValues = false)
    {
        ApprovedClaims.Clear();
        RegisteredUsers.Clear();

        using var con = new SqlConnection(_connectionString);
        con.Open();

        IsActiveStaff(con, StaffUserId);

        const string usersSql = @"
            SELECT u.user_id, u.name
            FROM dbo.users u
            INNER JOIN dbo.role r ON u.role_id = r.role_id
            WHERE u.account_status = 'active'
              AND r.role_name = 'Registered User'
            ORDER BY u.name ASC;";

        using (var usersCmd = new SqlCommand(usersSql, con))
        using (var usersReader = usersCmd.ExecuteReader())
        {
            while (usersReader.Read())
            {
                RegisteredUsers.Add(new UserOption
                {
                    UserId = Convert.ToInt32(usersReader["user_id"]),
                    Name = usersReader["name"]?.ToString() ?? ""
                });
            }
        }

        const string claimsSql = @"
            SELECT
                c.claim_id,
                c.claim_status,
                c.claimant_user_id,
                fr.item_name,
                fr.report_status AS found_status,
                u.name AS claimant_name,
                ir.return_id,
                ir.scheduled_collection_date,
                ir.collection_location,
                ir.return_date,
                ir.recipient_user_id
            FROM dbo.claim c
            INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
            INNER JOIN dbo.users u ON c.claimant_user_id = u.user_id
            LEFT JOIN dbo.item_return ir ON c.claim_id = ir.claim_id
            WHERE c.claim_status = 'approved'
            ORDER BY c.claim_id DESC;";

        using (var cmd = new SqlCommand(claimsSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var claimId = Convert.ToInt32(reader["claim_id"]);
                var itemName = reader["item_name"]?.ToString() ?? "";
                var claimantName = reader["claimant_name"]?.ToString() ?? "";
                var claimantUserId = Convert.ToInt32(reader["claimant_user_id"]);
                var foundStatus = reader["found_status"]?.ToString() ?? "";

                DateTime? schedDate = reader["scheduled_collection_date"] is DateTime sd ? sd : null;
                var location = reader["collection_location"]?.ToString();
                DateTime? retDate = reader["return_date"] is DateTime rd ? rd : null;
                int? recUserId = reader["recipient_user_id"] != DBNull.Value
                    ? Convert.ToInt32(reader["recipient_user_id"])
                    : null;

                string collectionSummary;
                if (retDate.HasValue)
                {
                    collectionSummary = $"Returned {retDate.Value:dd MMM yyyy, HH:mm}";
                }
                else if (schedDate.HasValue)
                {
                    collectionSummary = string.IsNullOrWhiteSpace(location)
                        ? $"{schedDate.Value:dd MMM yyyy, HH:mm}"
                        : $"{schedDate.Value:dd MMM yyyy, HH:mm} · {location}";
                }
                else
                {
                    collectionSummary = "Not scheduled";
                }

                ApprovedClaims.Add(new ApprovedClaimReturnRow
                {
                    ClaimId = claimId,
                    ClaimCode = $"CL-{claimId:D4}",
                    ItemName = itemName,
                    ClaimantName = claimantName,
                    ClaimantUserId = claimantUserId,
                    ClaimStatus = reader["claim_status"]?.ToString() ?? "approved",
                    FoundStatus = foundStatus,
                    CollectionSummary = collectionSummary,
                    ScheduledDate = schedDate,
                    CollectionLocation = location ?? string.Empty,
                    ReturnDate = retDate,
                    RecipientUserId = recUserId
                });
            }
        }

        if (ApprovedClaims.Count > 0)
        {
            var selected = ApprovedClaims.FirstOrDefault(x => x.ClaimId == SelectedClaimId) ?? ApprovedClaims[0];
            SelectedClaimId = selected.ClaimId;
            SelectedClaimLabel = $"{selected.ClaimCode} — {selected.ItemName} ({selected.ClaimantName})";

            if (RecipientUserId <= 0 || applySelectedReturnValues)
            {
                RecipientUserId = selected.RecipientUserId ?? selected.ClaimantUserId;
            }

            if (applySelectedReturnValues)
            {
                if (selected.ScheduledDate.HasValue)
                {
                    ScheduledCollectionDate = selected.ScheduledDate.Value;
                }

                if (!string.IsNullOrWhiteSpace(selected.CollectionLocation))
                {
                    CollectionLocation = selected.CollectionLocation;
                }

                if (selected.ReturnDate.HasValue)
                {
                    ReturnDate = selected.ReturnDate.Value;
                }
                var now = DateTime.Now;
                var cleanNow = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);

                ScheduledCollectionDate = selected.ScheduledDate ?? cleanNow.AddDays(1);
                ReturnDate = selected.ReturnDate ?? cleanNow;
                CollectionLocation = selected.CollectionLocation;
            }
        }
    }

    public class ApprovedClaimReturnRow
    {
        public int ClaimId { get; set; }
        public string ClaimCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string ClaimantName { get; set; } = string.Empty;
        public int ClaimantUserId { get; set; }
        public string ClaimStatus { get; set; } = "approved";
        public string FoundStatus { get; set; } = string.Empty;
        public string CollectionSummary { get; set; } = "Not scheduled";
        public DateTime? ScheduledDate { get; set; }
        public string CollectionLocation { get; set; } = string.Empty;
        public DateTime? ReturnDate { get; set; }
        public int? RecipientUserId { get; set; }
    }

    public class UserOption
    {
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}