# Procedure: deduplicate imported (CAD) categories in Revit via rvt-mcp

Symptom: V/G > "Imported Categories" tab lists the same DWG name several times (with/without `.dwg`, repeated identical names), while Manage Links looks fine.
Cause: orphan import categories left behind by deleted/re-linked CAD files.

## Pitfalls learned (read first)
- **`doc.Settings.Categories` hides same-name duplicates.** It is keyed by name, so it returns ONE category per name. Probing only that list shows e.g. 20 categories while V/G shows 27+ rows. Never use it as the full list.
- **Enumerate via GraphicsStyle instead:** for each `GraphicsStyle` in the doc, take `GraphicsStyleCategory`, climb to `Parent` if not null, keep `CategoryType == Model && !AllowsBoundParameters && Id.IntegerValue > 0`. Collect distinct ids, names, and style counts. This reveals all duplicates.
- First write call returns `TARGET_UNCONFIRMED` until you run `revit_switch_target(version="pid:<n>", verify=true)`. Do that up front.
- `doc.Title` has no `.rvt` and may differ from the user's shorthand (user said "PGK-HRR-O-01"; title was `AXZ-XX-NW-GKGS-PGK-KWM-PGK_HRR_O_01`). Check with `Contains`/exact full title from `app.Application.Documents`. Several docs are open (some are links); only work in the one the user named.
- The user will push back if you stop at "only one candidate". Dedupe means: for each normalized name (trim, strip trailing `.dwg`, case-insensitive) exactly one category survives.

## Steps
1. **Pick document.** Confirm model with user, switch target, and in every script check `doc.Title` equals the expected full title; re-check right before writing.
2. **Probe (read-only), in `revit_send_code_to_revit` (`doc`, `app`):**
   - all import categories via the GraphicsStyle method above (id, name, style count);
   - every `ImportInstance` (id, `Category` id/name, `IsLinked`, type name);
   - every `CADLinkType` (id, name, `Category` id/name).
3. **Stop on nulls.** If any instance has `Category == null`, delete nothing; report and have the user reload the link.
4. **Keep set:** categories referenced by `ImportInstance.Category` or `CADLinkType.Category`. **Candidates:** all other import categories. Group by normalized name; each group must keep exactly the in-use id. Abort if a candidate is in the keep set.
5. **Show list and confirm** (id, name, style count; kept vs deleted). If the user already said "dedupe everything", proceed without re-asking, but still mention that Undo is the only rollback and to save/sync.
6. **Apply.** One transaction named "Remove unused import categories"; re-check in-use/null guards inside the script; `doc.Delete` each id in try/catch. Large deletes return `REVIT_OPERATION_TIMED_OUT` while still running: do NOT retry, poll `revit_get_operation_status(operationId, waitSeconds=90)`. The delete cascades to hundreds of sub-category elements and modifies views/viewports that reference them; that is expected.
7. **Verify.** Re-run the GraphicsStyle probe: category count equals the number of CAD link types, distinct names equals count, null instances = 0, key view/sheets still exist. Ask the user to Cancel and reopen V/G (stale dialog).
8. **If wrong,** stop writes, tell the user what was deleted and where, ask for Ctrl+Z of "Remove unused import categories" if nothing was done since; otherwise reload/re-link the CAD files.
