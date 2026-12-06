using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Staff;

public class ItemClaimsModel : PageModel
{
    public string LoggedInStaff { get; set; } = "Staff Member";

    public List<ClaimItem> Claims { get; set; } = new();

    public string? StatusMessage { get; set; }

    public void OnGet()
    {
        LoadSampleData();
    }

    public IActionResult OnPostVerifyDecision(string claimId, string decision)
    {
        LoadSampleData();

        var target = Claims.FirstOrDefault(c => c.ClaimId == claimId);
        if (target != null)
        {
            target.Status = decision switch
            {
                "approve" => "approved",
                "escalate" => "escalated",
                "review" => "under_review",
                _ => "under_review"
            };

            StatusMessage = $"Claim {claimId} ({target.FoundItem}) updated to '{target.Status}'.";
        }

        return Page();
    }

    private void LoadSampleData()
    {
        Claims = new List<ClaimItem>
        {
            new() { ClaimId = "CL-1001", FoundItem = "Black leather wallet", Claimant = "John Doe", ClaimDate = "29 Oct 2026", DateGroup = "oct-2026", Status = "pending", Notes = "Matches leather texture and card slot layout reported in Main Library." },
            new() { ClaimId = "CL-1002", FoundItem = "Blue water bottle", Claimant = "Jane Smith", ClaimDate = "30 Oct 2026", DateGroup = "oct-2026", Status = "under_review", Notes = "Claimant described sticker placement; awaiting photo check." },
            new() { ClaimId = "CL-1003", FoundItem = "Silver laptop", Claimant = "Robert Lee", ClaimDate = "31 Oct 2026", DateGroup = "oct-2026", Status = "escalated", Notes = "Serial number verification requested with security desk." },
            new() { ClaimId = "CL-1004", FoundItem = "Student ID card", Claimant = "Emily Davis", ClaimDate = "01 Nov 2026", DateGroup = "nov-2026", Status = "pending", Notes = "Found near Gate 2; claimant provided student number." },
            new() { ClaimId = "CL-1005", FoundItem = "Grey backpack", Claimant = "Maya Hassan", ClaimDate = "02 Nov 2026", DateGroup = "nov-2026", Status = "under_review", Notes = "Checking zipper tag details from Student Center report." },
            new() { ClaimId = "CL-1006", FoundItem = "Wireless earbuds case", Claimant = "Liam Connor", ClaimDate = "03 Nov 2026", DateGroup = "nov-2026", Status = "escalated", Notes = "Two claimants submitted similar descriptions." },
            new() { ClaimId = "CL-1007", FoundItem = "Blue university textbook", Claimant = "Nadia Mansour", ClaimDate = "04 Nov 2026", DateGroup = "nov-2026", Status = "pending", Notes = "Course code written inside front cover." },
            new() { ClaimId = "CL-1008", FoundItem = "Black umbrella", Claimant = "Omar Farouk", ClaimDate = "05 Nov 2026", DateGroup = "nov-2026", Status = "under_review", Notes = "Awaiting verification of wooden handle detail." }
        };
    }

    public class ClaimItem
    {
        public string ClaimId { get; set; } = string.Empty;
        public string FoundItem { get; set; } = string.Empty;
        public string Claimant { get; set; } = string.Empty;
        public string ClaimDate { get; set; } = string.Empty;
        public string DateGroup { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public string Notes { get; set; } = string.Empty;
    }
}