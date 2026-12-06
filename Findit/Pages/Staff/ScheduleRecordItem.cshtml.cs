using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Staff;

public class ScheduleRecordItemModel : PageModel
{
    public string LoggedInStaff { get; set; } = "Staff Member";

    public List<ApprovedClaimRow> ApprovedClaims { get; set; } = new();

    [BindProperty]
    public string SelectedClaimId { get; set; } = "CL-1001";

    [BindProperty]
    public string ScheduledDate { get; set; } = DateTime.Now.AddDays(1).ToString("yyyy-MM-ddTHH:mm");

    [BindProperty]
    public string CollectionLocation { get; set; } = string.Empty;

    [BindProperty]
    public string ReceivedByUser { get; set; } = string.Empty;

    [BindProperty]
    public string ReturnDate { get; set; } = DateTime.Now.ToString("yyyy-MM-ddTHH:mm");

    public string? StatusMessage { get; set; }

    public void OnGet()
    {
        LoadSampleData();
        if (ApprovedClaims.Count > 0)
        {
            SelectedClaimId = ApprovedClaims[0].ClaimId;
            ReceivedByUser = ApprovedClaims[0].Claimant;
        }
    }

    public IActionResult OnPostSchedule()
    {
        LoadSampleData();
        var claim = ApprovedClaims.FirstOrDefault(c => c.ClaimId == SelectedClaimId) ?? ApprovedClaims.First();
        var whenText = DateTime.TryParse(ScheduledDate, out var dt) ? dt.ToString("dd MMM yyyy, HH:mm") : ScheduledDate;
        var whereText = string.IsNullOrWhiteSpace(CollectionLocation) ? "Lost & Found office" : CollectionLocation;

        StatusMessage = $"Collection scheduled for {claim.ClaimId} ({claim.Item}) on {whenText} at {whereText}. Claimant notified.";
        return Page();
    }

    public IActionResult OnPostHandover()
    {
        LoadSampleData();
        var claim = ApprovedClaims.FirstOrDefault(c => c.ClaimId == SelectedClaimId) ?? ApprovedClaims.First();
        var recipient = string.IsNullOrWhiteSpace(ReceivedByUser) ? claim.Claimant : ReceivedByUser;

        StatusMessage = $"Handover confirmed for {claim.ClaimId} ({claim.Item}) to {recipient} by {LoggedInStaff}. Found report marked as returned.";
        return Page();
    }

    private void LoadSampleData()
    {
        ApprovedClaims = new List<ApprovedClaimRow>
        {
            new("CL-1001", "Black leather wallet", "John Doe", "approved", "Not scheduled"),
            new("CL-1002", "Silver laptop", "Robert Lee", "approved", "08 Dec 2026, 10:30 · Lost & Found office"),
            new("CL-1003", "Grey backpack", "Maya Hassan", "approved", "09 Dec 2026, 14:00 · Student Center Desk")
        };
    }

    public record ApprovedClaimRow(string ClaimId, string Item, string Claimant, string ClaimStatus, string Collection);
}