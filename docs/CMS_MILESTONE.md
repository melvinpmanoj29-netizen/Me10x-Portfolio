# Local CMS milestone verification

Migration `014_cms_completion.sql` was applied to `ME10XPortfolioDB` on `MELDOP\MSSQLSERVER06` using the existing versioned SQL migration runner. It adds skill categories/references, certificate metadata and PDF references, contact settings, social records, enquiry status/notes and local one-time enquiry challenges. It does not replace existing records or media. All 37 original skills were preserved. This repository uses parameterized SqlClient statements, not EF Core migrations.

The CMS sidebar now includes Contact information, Social links, Enquiries and Services. Skills and categories have searchable lists, category/status filters, create/edit/delete, display ordering and publication controls. Certificates support optional issuer, type, dates, credential URL/ID, descriptions, editable learning-outcome lists, associated skill labels, image and PDF references. Empty fields are omitted publicly.

The shared media picker supports filename search, publication filtering, thumbnails, private draft previews, direct draft uploads and selection. Galleries support multiple selections. Portrait and résumé selection explicitly asks before publishing a draft. Referenced media deletion returns a conflict instead of silently removing content associations. Preview routes require administrator authorization and use no-store responses.

Local Development enquiry submission uses a database-backed single-use challenge with a two-second minimum age, fifteen-minute expiry, honeypot, validation and rate limiting. Production still requires Turnstile. No emails are sent. Enquiries can be searched, read, assigned a workflow status, annotated and deleted with confirmation.

## Verification

- Backend build: passed with zero warnings/errors.
- Frontend build/typecheck: passed.
- Unit tests: 14 passed.
- Lint: zero errors; existing router Fast Refresh warning.
- `dotnet run --project server/CmsBrowserSmoke/CmsBrowserSmoke.csproj`: real Chrome/Development API/SQL Server flow passed for login, session reload, skills/categories creation, publication, edit/delete, public updates, direct media upload, draft preview/private public denial, certificate details/zoom/Escape, referenced-media deletion rejection, contact/social publication, enquiry submission/status/notes, PDF upload, publication confirmation, résumé selection/preview/unpublish, CSRF rejection and logout.
- Test accounts and uniquely named fixtures were removed. Contact settings and résumé reference were restored.
- `node scripts/cms-public-visual.mjs`: desktop/mobile public layout and actual SQL-backed content verification. Screenshots are in `artifacts/cms`.

## Scope and limitations

The existing Development authentication contract is preserved; production remains gated. These tests do not establish production security readiness. Upload validation remains the existing signature/size validation and has no malware scanner. Upload progress is indeterminate. Media results are loaded once and progressively displayed, not server-paginated. Associated skills on certificates are editable labels rather than foreign-key associations. PDF previews open in a new tab; public originals use the existing attachment download route. No project-cover schema or service-image field was added in this milestone. The picker is integrated into existing portrait, gallery, résumé, skill and certificate media fields. Production Turnstile and deployment configuration remain separate. No public deployment was performed.

## Project and service imagery follow-up

Migration `015_content_imagery.sql` adds nullable media references for project covers and service images. The Projects panel includes a searchable Project cover images editor; Services includes the shared picker. Draft references may be saved and previewed privately, but public queries only expose published media. Covers render in featured cards, the project list and project details; service images render in the public Services section. Deletion protection includes both new references.

Upload validation now also checks filename-extension consistency, PNG chunk bounds/checksums/dimensions, JPEG terminal and scan markers, WebP container length/chunk bounds, and PDF header/trailer/catalog plus explicit active-content markers. These are structural checks, not full image decoding or malware scanning. In particular, PDF marker checks do not promise detection of obfuscated or compressed active content. Existing stored files are unchanged. The security smoke tests cover a valid PNG, truncation, corruption, extension mismatch and explicit active PDF content.

Browser verification uses temporary records and tests shared-picker cover/service selection, publication and public hiding, direct replacement upload and display, and malformed upload rejection. Temporary project/service references are removed before their test media is deleted. Run `dotnet run --project server/CmsBrowserSmoke/CmsBrowserSmoke.csproj` with the local API/frontend running to repeat these checks.
