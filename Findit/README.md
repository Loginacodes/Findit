# FindIt — Staff & Admin Module

This module contains the Razor Pages for **Staff Member** and **Administrator** workflows in the **FindIt** Lost & Found web application.

---

## Project Layout

```text
Findit/
├── Pages/
│   ├── Models/
│   │   └── DB.cs                         # SQL Server connection wrapper (TODO on merge: switch to Findit.Data)
│   ├── Shared/
│   │   └── _Layout.cshtml                # Top navigation bar (Light Mode default)
│   └── Staff/
│       ├── StaffHome.cshtml              # Staff dashboard (KPIs, open assigned claims, items waiting for storage)
│       ├── StaffHome.cshtml.cs
│       ├── RecordRecievedItem.cshtml     # Record initial storage ('approved') or relocate ('in_storage')
│       ├── RecordRecievedItem.cshtml.cs
│       ├── UnclaimedItems.cshtml         # Unclaimed stored items (>14/30/60 days) with category/location filters & archive
│       ├── UnclaimedItems.cshtml.cs
│       ├── ScheduleRecordItem.cshtml     # Schedule collection & confirm handover for approved claims
│       ├── ScheduleRecordItem.cshtml.cs
│       ├── FoundReportHistory.cshtml     # Full audit history (storage, claims, verification, admin review, return, timeline)
│       ├── FoundReportHistory.cshtml.cs
│       ├── EscalatedClaims.cshtml        # Admin view for deciding escalated claims & viewing recent decisions
│       └── EscalatedClaims.cshtml.cs
├── Database/
│   └── demo_data.sql                     # Idempotent seed script for testing all workflows
└── README.md
```

---

## Pages Overview

| Page | Role | Nav Tab (`ViewData["Active"]`) | Purpose |
| :--- | :--- | :--- | :--- |
| `/Staff/StaffHome` | Staff Member | `Home` | Displays KPI counts (`Items to store`, `Open assigned claims`, `Returns scheduled`, `Unclaimed (>30 days)`), assigned claims, and approved items waiting for storage. |
| `/Staff/UnclaimedItems` | Staff Member | `Storage` | Filters `in_storage` items with no active/approved claims by age, category, and location; supports archiving to `archived`. |
| `/Staff/RecordRecievedItem` | Staff Member | `Receive` | Records initial storage (`approved` → `in_storage`) or relocates already stored items (`in_storage` → new `storage_record`). |
| `/Staff/EscalatedClaims` | Administrator | `Escalated` | Displays `escalated` claims with verification history and competing-claim counts. Approving marks the item `claimed`, rejects competing open claims, and notifies all affected claimants. |
| `/Staff/ScheduleRecordItem` | Staff Member | `Returns` | Step 1 schedules collection (and notifies the claimant); Step 2 confirms handover, sets `found_report` to `returned`, and marks matched `lost_report` rows as `resolved`. |
| `/Staff/FoundReportHistory` | Staff Member | `Storage` | Full lifecycle view for a `found_id`: item summary, storage records, claims, verification records, admin reviews, item return, and status timeline. |

---

## Database Setup (`demo_data.sql`)

1. Ensure the base FindIt schema exists in SQL Server (`dbo.role`, `dbo.users`, `dbo.category`, `dbo.location`, `dbo.found_report`, `dbo.lost_report`, `dbo.storage_record`, `dbo.matches`, `dbo.claim`, `dbo.verification_record`, `dbo.admin_review`, `dbo.item_return`, `dbo.notification`).
2. Make sure `dbo.users` has at least:
   - **1 active `Staff Member`**
   - **1 active `Registered User`** *(2 recommended to test competing claims on `Portable SSD Drive`)*
   - **1 active `Administrator`** *(optional for seeding, required to decide escalated claims)*
3. Execute `database/demo_data.sql` in SQL Server Management Studio (SSMS). The script is **idempotent**—it only reads existing users/roles, reuses existing categories/locations, and skips rows that already exist.

### What `demo_data.sql` seeds
- **Ready for Initial Storage (`approved`):** `Titanium Mechanical Pencil`, `Canvas Messenger Bag`
- **Ready for Relocation (`in_storage`):** `USB-C Docking Hub`
- **Unclaimed Aging Buckets (archivable):** `Insulated Steel Thermos` (80 days), `Casio Scientific Calculator` (45 days), `Navy Knit Beanie` (20 days)
- **Escalated Claims:** `Portable SSD Drive` (with competing pending claim if 2 users exist), `Stainless Smartwatch`
- **Returns Workflow:** `Leather Cardholder` (ready to schedule), `Wireless Earbuds Case` (scheduled), `Blue Lab Coat` (completed/locked)

---

## Merge & Integration Checklist

- **Namespace:** Replace `using Findit.Pages.Models;` with `using Findit.Data;` in all 6 `.cshtml.cs` files when merging with the shared `DB.cs`.
- **Auth Guards:** Uncomment the `Access.RequireRole(...)` and `Access.GetUserId(HttpContext)` blocks marked `// TODO (on merge with Access.cs):` and filter `ResolveActiveStaff` / `ResolveActiveAdmin` by `@staff_user_id` / `@admin_user_id`.
- **Assigned Claims Links:** `StaffHome.cshtml` links the **Open assigned claims** KPI card and **View all claims** link to `/Claims/AssignedClaims` (to be connected once that branch is merged).
- **Layout Keys:** Confirm `ViewData["Active"]` and `ViewData["Role"]` match the shared `Pages/Shared/_Layout.cshtml`.

---

## Quick Notes from Review

- **`EscalatedClaims.cshtml` & `.cshtml.cs`:** Clean implementation—uses `UPDLOCK, HOLDLOCK` transactions, validates `claim_status = 'escalated'` and `found_report.report_status IN ('approved', 'in_storage')`, rejects competing claims on approval, and sends notifications.
- **`UnclaimedItems` & `StaffHome`:** Item age is currently computed from the latest `storage_record` (`ORDER BY s.stored_on DESC`), so relocating an older unclaimed item resets its displayed age to 0 days. Switch the age calculation to `MIN(stored_on)` if you want relocation to preserve the original storage date.