# Direct résumé downloads

The `/resume` page downloads a selectable-text A4 PDF directly. Every click refreshes published portfolio data before generating the file and updates the preview. The PDF code loads on demand. A refresh failure prevents downloading stale cached data.

## Browser verification

Verified in Chrome on 11 December 2026 against the Development API and the actual `ME10XPortfolioDB` database:

- Created a temporary skill through the authenticated CMS; the draft was absent from a public visitor's PDF.
- Published the skill; the next downloaded PDF contained it.
- Edited its name; the next PDF contained the new name and excluded the old name without reloading the résumé page.
- Unpublished it; the next PDF excluded it.
- Blocked the content API; the download displayed an error and did not export cached data.
- Removed all temporary records and the temporary administrator; the original 35 skills were preserved.

Downloaded files are under ignored `artifacts/resume/`. Text was checked with PyMuPDF and all pages of the current two-page résumé were rendered for visual review.

## Repeat the check

Start the normal Development backend on port 5080 and Vite on `http://localhost:5173`. Install Python `pymupdf` for PDF text extraction, then run from the repository root:

```powershell
dotnet build server/CmsBrowserSmoke -p:BuildProjectReferences=false
dotnet run --no-build --project server/CmsBrowserSmoke -- --resume
```

Build the API first if its existing build is unavailable. The harness generates a temporary account and removes its fixtures in a `finally` block. Credentials are never printed. The test uses no existing administrator credentials and changes no existing content.

## Limitations

The PDF currently uses Helvetica's Western European character set. Known decorative symbols are normalized; other unsupported characters fail the download rather than silently disappear. A multilingual embedded font would be needed for non-Latin résumés. ATS compatibility varies by vendor; the export uses real text, standard headings and a simple reading order rather than images.

## Template-inspired layout

The preview and PDF now use a slate-grey two-column editorial layout: uppercase name, contact and categorized skills sidebar, ruled section headings and a timeline-style main column. Mobile stacks the columns; PDF columns paginate independently without discarding published content. Browser publication/update tests were repeated after the redesign.
