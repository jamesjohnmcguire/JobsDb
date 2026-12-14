# Open Tasks

Open work only. Each item names its type and the result to deliver. The [architecture](Architecture.md) and [database workflow](sqlFirstWorkflow.md) record the decisions behind these tasks.

## Database and data access

- [ ] **Refactor** — Extract the data-access DLL. Decide ownership of shared models and interfaces first, then move EF contexts, mappings, and repository implementations behind them.
- [ ] **Bug** — Make missing records explicit in repository contracts that can return null. Update callers to handle absence.
- [ ] **Design** — Define job field and search filter rules before imposing constraints. Cover salary, priority, status, timestamps, and saved-search source selection. Start with an explicit list when a search targets multiple sources. Decide what omitting the source should mean.

## Dashboard

- [ ] **Feature (High priority)** - Add nullable `reviewRank` to the canonical SQL schema, the ordered upgrade, and EF mappings. Verify that existing postings remain unranked on upgrade.
- [ ] **Feature (High priority)** - Implement atomic moves within a reviewed priority in the library. Preserve rank during acquisition and application updates. Clear it when hiding a posting or changing its priority tab.
- [ ] **Feature** - Add compact **Up** and **Down** buttons within each reviewed priority tab. Use the stored rank and disable moves at the list boundaries.

- [ ] **Feature** - Add a top-level **Purge** command with a confirmation dialog and an optional **From date** filter. Show what will be removed before confirming.
- [ ] **Feature** - Size the listing viewport to show whole rows at the bottom when resizing the window or dragging the splitter.

- [ ] **Feature** — Filter the job collection using explicit lead criteria and show why listings match. Add pagination when list size warrants it.
- [ ] **Feature** - Hide the Location column when the dashboard grid is narrow. Keep the location accessible in the selected posting details.
- [ ] **Bug** - Align dashboard column headers with their cell text. Add horizontal padding to Source, Posted, and Applied.
- [ ] **Feature** — Save later application stages and notes through library operations.
- [ ] **Feature (Low priority)** - Record **Interviewed** after at least one interview has taken place. Define how it relates to the existing **Interviewing** application status.
- [ ] **Feature** - Place a **Pull Information** button immediately above the description. Fetch and save available posting details from its URL through the library, then refresh the pane.
- [ ] **Feature** — Add **Quick Apply** for the selected posting. Initially map it to LinkedIn's own quick-apply option. Enable it only when that option is confirmed, and show why it is disabled otherwise.
- [ ] **Feature** — Add **Refresh Db** once the acquisition bugs below are addressed. Await the library refresh, reload the list, and report partial failures in the status line.
- [ ] **Feature** — Offer optional UTM removal when opening a posting. Preserve query parameters needed to identify or access the job.
- [ ] **Feature** - Add a macOS desktop client. Prototype the existing dashboard in Avalonia using the shared JobsDb library. Verify SQLite initialization, posting review, browser links, and packaging on macOS before deciding whether to share the desktop UI with Windows.

## Email import

- [ ] **Feature** — Add plain-text fallback for LinkedIn .eml messages with no usable HTML body.
- [ ] **Feature (High priority)** - Add the first Dice job-alert parser when representative .eml alerts are available. The current eight messages are recruiter or campaign mail and do not expose stable Dice posting IDs.
- [ ] **Feature** - Evaluate Remogu, DTCC, DirectlyApply, and additional digest and recruiter templates in small batches. The current DirectlyApply exports contain opaque tracking links. Use samples that expose stable posting IDs. Add Indeed match and sponsored listings when a stable posting ID can be recovered.
- [ ] **Feature** — Add email provenance with a reviewed SQL upgrade. Store source identity, fingerprints, parser versions, and outcomes. Link each message to its jobs and record when a posting date came from the email.
- [ ] **Feature** — Add bounded retention for email content and stale postings. Base expiry on successful source checks and preserve application history and notes.
- [ ] **Feature** — Enrich leads from full postings as needed. Preserve known values during partial updates and replace estimated dates when a reliable posting date is available.

## Acquisition and credentials

- [ ] **Refactor** — Review the scrapers for duplicated code and consolidate shared behavior where it can be reused without coupling providers.
- [ ] **Refactor** — If browser sessions are still needed, extract reusable cookie persistence and expiration checks to WebTools. Keep Selenium-specific capture and restore in a browser adapter. Keep the storage location and expiration policy configurable, and check compatibility with existing JobsDb cookie files.
- [ ] **Feature** - Record acquisition transport, such as email import or web scrape, separately from the posting provider. Preserve provider job identity when a lead arrives through multiple transports.
- [ ] **Design** - Move scrapers to opt-in plugins. Define the provider contract, discovery, version compatibility, and failure handling. Keep validation and persistence in JobsDb, and provide a small example for third-party providers.
- [ ] **Bug** — Remove random source IDs from TokyoDev acquisition. Use a stable posting ID or canonical URL and report listings whose identity cannot be established.
- [ ] **Bug** — Preserve known details during partial scraper refreshes. Report per-item failures and partial success accurately before exposing refresh in the dashboard.
- [ ] **Refactor** — Verify the merged TokyoDev scraper against representative listing and detail pages. Prefer plain HTTP if TokyoDev makes those pages available to the client.
- [ ] **Refactor · Deferred** — Default acquisition to public or guest access. Switch LinkedIn to unauthenticated public listings and verify coverage and stable identifiers against representative guest-page fixtures.
- [ ] **Security · Deferred** — Allow authenticated access only when a provider requires it and the user opts in. Read credentials from documented, provider-specific environment variables. Report missing variable names without logging their values. Retire the hard-coded password and stored credentials, and plan cleanup of existing SQLite records, plaintext configuration, and saved sessions.
- [ ] **Security** — Review the API key formerly documented in `Support/JobsDbNotes.txt` and revoke or rotate it if it is still usable.

## Diagnostics and tests

- [ ] **Refactor (Low priority)** - Convert single-line, single-operation getters in properties with setters to expression-bodied accessors in small batches. Preserve setter behavior.

- [ ] **Refactor** — Put each class in its own source file, including nested helper classes such as `CookieData`. Preserve their intended visibility.
- [ ] **Refactor** - Review JobsDb namespaces and align them with project and feature boundaries in small batches. Align the EF context namespaces during the data-access extraction.
- [ ] **Refactor** — Address remaining build warnings in small batches, starting with nullability and resource lifetime. Review submodule warnings separately.
- [ ] **Test** — Verify database tests use fresh mutable fixtures.

Review OnModelCreating
Remove: Support/JobsDbNotes.txt (Support/JobsDbNotes.txt:11) contains a literal API key in an HTTP header example.
Ignored 00000000A45886A902B9E044977F9E53108E433C04D82900: added 0, updated 0, unchanged 0  Unsupported LinkedIn sender.
Review and Improve Importing
Move Scrapers to PlugIns
