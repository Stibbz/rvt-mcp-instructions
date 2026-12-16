# Footplate / ankergroep / poer / sloof / pile rules

Rules for aligning foundation elements to the AD-ST-xxx generic-model columns (noise barrier posts) in a linked model.
Agreed with the user during the GS02_GS03 and GS06 sessions (Dec 2026). Lengths in mm unless stated; Revit internal units are feet.

## Repo layout (instructions for a future session)

This file lives in the folder `AXZ_GKGS_Geo-Check/` of the repo, together with:
- `footplate_helpers.cs`: source of the code module `footplate_helpers` used by this ruleset (same folder as this file).
- The repo root also holds `revit-import-category-cleanup.md`: an unrelated procedure (duplicate imported CAD categories). Ignore it for the footplate audit.

Start of every session:
1. Read this file and open `footplate_helpers.cs` from the same folder.
2. Call `revit_list_code_modules`. If `footplate_helpers` is missing (e.g. on another machine), save it with `revit_save_code_module` from `footplate_helpers.cs` before running any audit. Do not rewrite the geometry code yourself.
3. The audit is read-only: report findings, select the elements in Revit, and wait for the user's decision before any change.
4. Project names, element IDs, screenshot references (S01, S02, ...) and session notes (GS02, GS06, GS23, GS07) below are examples from the original author's models. Do not assume they apply to the current model. Check worksets, family names and types in the current model first.
5. When a session produces new learnings, update this file. If `footplate_helpers.cs` changes, update it in this repo and re-save the module.

## 0. Reusable code module

A compiled helper module `footplate_helpers` is saved in rvt-mcp (`revit_list_code_modules`). Its source is `footplate_helpers.cs` in this folder. Pass `modules: ["footplate_helpers"]` to `send_code_to_revit` instead of pasting the geometry code:
- `FootplateHelper.GetFootplates(linkDoc, linkTransform, "AD-ST")` -> list of `FootplateInfo` (P in feet, plate frame, hole centres, hole radii mm, thickness/width/length mm)
- `FootplateHelper.MinRodClearanceMm(ankergroep, footplate)`
- `FootplateHelper.YawDifferenceDeg(footplate, elementTransform)`
- `FootplateHelper.TopZAt(beam, x, y)` and `FootplateHelper.UndersideZ(element, x, y)` (feet)
The repo copy `footplate_helpers.cs` is the source of truth; the runtime copy lives in rvt-mcp local storage (`%LOCALAPPDATA%\Bimwright\rvt-mcp\bake.db`). After editing the `.cs`, re-save it with `revit_save_code_module`. Runtime-verified Dec 2026 (GS06: 16 plates, GS02_GS03: 121 plates). `GetFootplates` over all links takes ~70 s: the call can time out; then use `revit_get_operation_status` with the operationId instead of resending.

## 0b. Learnings from the GS06 session (Dec 2026)

- Footplate thickness (measured): ST-032 20; ST-020/028/029/030/031/033/069/070 30 (6 holes, 450x730); ST-021-026/068 50 (8 holes, 620x730); ST-075/077 35 and ST-076 40 (4 holes). Ankergroepen only existed for ST-075/076/077 (GS06); GS02_GS03 has none yet.
- Hole pattern is not centred on the bottom-face centre P (ST-076: 2.5 mm, ST-075/077: 12.5 mm along plate Y). Ankergroep rods are centred in the holes (move XY by mean hole centre - mean rod centroid; check with `MinRodClearanceMm`), P itself stays the reference.
- Betonsloof: type `850x850`, params `Deksloof breedte/hoogte`, instance `y Offset Value` -290 shifts the section sideways (section centre is not the location curve). Measure the real section from the largest upward planar face (lateral extent), not from the curve. Shift lateral per sloof with a best-fit line through hole-row midpoints, average the shift at shared joints, unpin/re-pin. Concrete cover rule: >= 150 mm minimum from hole centre to sloof edge (850 wide gives ~175 +-16 mm).
- Sloof top Z at P was within +-2.7 mm (below the 5 mm cut rule): no height change needed after a lateral move.
- Sheet piling (`AZ 26-700d`, structural column): set via `SCHEDULE_TOP_LEVEL_OFFSET_PARAM` (Top Offset, relative to Top Level, here N.A.P. = 0) = beam underside at pile centre + 200 mm. Piles are pinned: unpin, set, re-pin. Piles with no beam under their centre (beyond sloof end or outside the sloof run) were left alone and reported.
- Transactions: `new Transaction(doc, ...)` works in this host with `fho.SetFailuresPreprocessor(new RvtMcp.Plugin.SafeFailuresPreprocessor())`; the script variable is `doc` (not `document` as in SKILL.md section 1 for older hosts).
- Ankergroep rod size is NOT a parameter: three nested families Ankergroep > `..._Ankerrij_gen_nbi` (row; `Anker Type` parameter) > `..._Anker_gen_nbi` (single rod, types M2..M42, no M48). A new rod size (M48) means: add type to Anker, load into Ankerrij and add an Ankerrij type, load into Ankergroep, add Ankergroep type with `Anker Type`, reload in project. M36 exists. `doc.EditFamily` chaining probed OK read-only, but a left-over native dialog made Revit report `REVIT_BUSY` / `waiting_for_user`; close dialogs and avoid long EditFamily scripts without Close(false) in finally.
- Changing the `Voetplaat_Dikte` of an ankergroep type does not change rod size. M48 / M36 ankergroepen for 40 / 35 mm plates were requested but not yet created (blocked by the busy dialog).

## 1. Scope and workflow

- Only consider elements in workset `320 Grondkeringen`. Elements in `999 VERVALLEN` are ignored. Elements in `999 DO 0.1` are old copies (not duplicates of 320 content).
- Work step by step: report first, select the affected elements in Revit so the user can look, ask for a decision, then change.
- Read-only by default. Never scan all parameters of all elements (crashed Revit once); use targeted collectors.
- Always call `revit_report_task_result` once after a job that changed the model.
- Do not save the model; the user does that.

## 2. The P point (reference point per column)

1. Take the footplate: the nested sub-component of the `AD-ST-xxx` instance (skip the empty `Invoegpunt`). The plate solid is the one with cylindrical faces (hole faces), `cyl >= 4` and height < ~120 mm.
2. Take its bottom planar face (normal.Z < -0.9, largest area). Use the outer loop (the loop with the longest total length; hole loops are shorter). Centre = average of the outer-loop vertices.
3. **P = bottom-face centre, 60 mm straight down in global Z** (not along the tilted plate axis).
4. Link transform must be applied to geometry if it is not identity (`RevitLinkInstance.GetTotalTransform()`).

## 3. Ankergroep

- Origin = P exactly (XYZ, including height). Verify position error is 0.00 mm after the move.
- Confirmed by user (Dec 2026): the ankergroep origin may be slightly off P in plan, so "centre of footplate" does not have to equal "centre of ankergroep". P itself (bottom-face centre, 60 mm straight down) stays the reference for poer/sloof/pile; only the ankergroep rods are centred in the holes.
- Exception (Dec 2026, user request "dead center in the holes"): the rods must sit at the hole-pattern centre. In GS06 the hole pattern is offset from P along plate Y by 2.5 mm (ST-076, 40 mm plate) and 12.5 mm (ST-075/077, 35 mm plate), so the ankergroepen were moved in XY by that amount (Z unchanged). Spacing (500 x 360) already matched the holes; only a shift was needed. Method: delta = mean hole centre - mean rod centroid.
- Hard rules (user, Dec 2026, GS23): an ankergroep is always level (no tilt, rotation about global Z only), its origin Z is exactly P.Z (bottom-face centre of the plate, 60 mm straight down), and its XY is the mean hole centre so the rods pass through the centre of every hole. Do not assume P equals the hole centre: in GS23 AD-ST-060-ST-060 and AD-ST-060-ST-052 the hole pattern is 12 mm off P. Target = (mean hole X, mean hole Y, P.Z). Verified GS23: tilt 0.0000 deg, dZ <= 0.003 mm, XY to hole centre <= 0.034 mm, rod clearance >= 0 for all 30.
- Type naming is `M<rod> 2x<X c-c> 2x<Y> t<plate>`; X c-c is the hole span along plate Y (long side), Y the span along plate X. Type parameter `Anker Type` selects the rod (Ankerrij M24 id 1924485, M30 id 1924487 in GS23). Rod from hole radius: r16 mm -> M24 (AD-ST-049, screenshot S02), r25 -> M30 (S01, S03). Existing Ankergroep family also holds rod-only types M2..M42; ignore those.
- GS23 plate map: AD-ST-048 t35 M30 530x300; AD-ST-049 t25 M24 530x300; AD-ST-050/051-060/060-052 t25 M30 230x250; AD-ST-060-060 t30 530x300 (rod unconfirmed); AD-ST-053 t35 600x300, 054 t55 600x300, 055 t40 715x300 (rods unconfirmed).
- Do not use a diagonal-angle test for yaw (the two rectangle diagonals are nearly equal); use rod-to-hole distance and `YawDifferenceDeg`.
- Script note: `doc.Regenerate()` after `tx.Commit()` throws "Modification of the document is forbidden"; regenerate inside the transaction.
- Orientation: yaw only (rotate about global Z). The ankergroep local X axis (the "2xNNN" spacing) follows the plate local Y axis (long hole row). Matching modulo 180 degrees is fine because the patterns are symmetric.
- Type name = hole pattern: `M30 2x<X c-c> <rows>x<Y spacing>`. X c-c is along plate Y, rows are along plate X.
  - 6 holes (3 rows of 150 x 560): `M30 2x550 3x150`
  - 8 holes (4 rows of 150 x 560): `M30 2x550 4x150`
  - 4 holes 150 x 450 (ST-032): `M30 2x450 2x200` (the "200" in the name is wrong, rods are 150 apart)
  - 4 holes 360 x 500 (ST-075/076/077): `M30 2x500 2x360`; use `... t35` for 35 mm plates (type parameter `Voetplaat_Dikte`)
  - 600 / 715 variants exist in other projects: `M30 2x600 2x300`, `M30 2x715 2x300` (pick by the measured hole spacing along plate Y: 600 or 715)
- Rod fit check: rod radius 15 (M30). For each rod centre find the nearest hole centre in plan; clearance = hole radius - 15 - distance. Must be >= 0. Rods are the solids with exactly 4 faces in the ankergroep geometry.
- New types: duplicate an existing `Ankergroep` type, set `X_Hart op Hart`, `Y_Hart op Hart`, `Voetplaat_Dikte` (feet!). `X_Offset` is not settable.
- Placement: family is `OneLevelBased`. `NewFamilyInstance(P, symbol, level, StructuralType.NonStructural)`, then rotate and move to P. Set workset with `ELEM_PARTITION_PARAM`.
- Pinned elements: unpin, move, re-pin. Pinned elements fail with "Can't move pinned element".
- Note: ankergroep type thickness parameter `Voetplaat_Dikte` should match the plate (20/30/35/40/50 seen).

## 4. Betonpoer

- Betonpoer (`127_SF_PTB_Fundatie_Poer`, structural framing, location point): origin = P.

## 5. Betonsloof

- Top of the sloof passes through the P points. For `126_SF_LB_Betonsloof` with Z justification `Origin` the location curve Z equals the top.
- Plan position is kept (the sloof centreline may be offset from P, e.g. ~370 mm in GS06). Only the height is adjusted.
- Concrete cover rule (Dec 2026): measured from each hole centre of each footplate (usually 4), the sloof must have at least 150 mm of concrete to its edge (minimum, not exact). GS06: 850 wide sloof centred laterally on the hole-row midpoints (best-fit line per sloof, joints averaged, Z unchanged) gives 159-190 mm per side; 800 wide would be the exact-150 variant but was not needed.
- Straight vs cut: fit one straight line through the required heights of all columns on the sloof (continuous across joined sloven: least squares over node heights). Only cut the sloof (one segment per column pair) if the maximum deviation of a straight line is larger than **5 mm**.
- Modify with `LocationCurve.Curve = Line.CreateBound(...)` with new end Z values; unpin first.
- Revit raises the warning "Beam or Brace is slightly off axis" (GUID `7cba70c0-2107-421e-9fe6-d2a2e05ead62`) for near-horizontal beams, which the MCP host rolls back. Attach an `IFailuresPreprocessor` that deletes only that warning (define the class after the `return` in the script) and set it with `tx.SetFailureHandlingOptions`.
- Measure sloof top at P with a plane evaluation of the largest upward planar face: `z = origin.Z - (n.X*(x-ox) + n.Y*(y-oy)) / n.Z`. At the ends of a sloof P may lie just outside the face edge ("top n/a"): extend the plane instead of requiring containment.

## 6. Piles and sheet piling

- A pile (structural column) must extend **50 mm** into a betonpoer or betonsloof it connects to.
- Sheet piling (structural column, type name like `AZ 26-700d`, family `303_SCO_UN_Damwand-AZ Profiel`) must extend **200 mm** into the betonbalk/sloof it connects to.
- Vibro piles: `301_SC_PTB_Vibro(combi)paal`.
- Measure at the centre of the pile in plan (bounding box centre XY), along global Z: embedment = pile top Z - underside Z of the beam at that XY. The beam underside can be angled, the pile vertical; the centre measurement is the rule.
- IMPORTANT (GS23/GS07, Dec 2026): never take the pile top from `BoundingBox.Max.Z`. The vibro pile family (`301_SC_PTB_Vibro(combi)paal`) has a bounding box 500 mm above the real solid, so piles measured at "200 mm" were really 300 mm BELOW the sloof (gap). Take the top from the solid geometry (max Z of the solid edges of the instance geometry, Fine detail) and the underside via `FootplateHelper.UndersideZ`. Check the solid vs bbox difference per family first (vibro: 500 mm constant; AZ sheet piles over a sloof: 0). The Top Offset parameter is approximately the solid top.
- Rule values: vibro piles 50 mm into the sloof/poer, sheet piles 200 mm.

### Vibro pile pitfall (documented Dec 2026, GS23/GS07 host model)
- Family `301_SC_PTB_Vibro(combi)paal` (types like `ø559/680 -1m NAP`, `-2,5m NAP`, `-21,5m NAP (4-paals poer)`): `get_BoundingBox(null).Max.Z` is exactly 500 mm above the top of the pile solid, on every instance (39 of 39 measured). A measure/fix based on the bbox top therefore leaves the real pile 500 mm too low: the "fix" to 200 mm and then to 50 mm (both bbox-based) left the piles 300 mm BELOW the sloof underside (visible gap), while the script reported success.
- Correct method: top = max Z over the edges of the solids in `p.get_Geometry(opt)` (Fine detail, recurse into GeometryInstance); embedment = that top - sloof underside at the pile centre (`FootplateHelper.UndersideZ`). Set `SCHEDULE_TOP_LEVEL_OFFSET_PARAM += target - current`. Verified: 31 vibro piles at 50.0 mm.
- Always cross-check a pile fix with a second, independent number (solid top vs bbox top vs Top Offset parameter) and with a screenshot-level sanity check on one pile; a measure that returns the same value for every pile ("exactly 555 mm", "exactly 50.0") is suspicious when the true values differ.
- Also check this per family before trusting a bbox for other columns/piles (AZ 26-700d sheet piles over a sloof: bbox top = solid top; other sheet piles: up to 1196 mm difference).
- The first GS23 model (`..._O_01`) was fixed with the bbox method too; its sheet pile numbers are probably right (bbox = solid there) but any vibro piles in a model should be re-measured with the solid top.
- Method: vertical `Line` through the pile centre intersected with the beam solid (`Solid.IntersectWithCurve`), take the minimum Z of the intersection segments as the underside. Pile top = max Z of the solid geometry edges (NOT the bounding box: see the vibro pitfall below; for AZ sheet piles the two agree).
- Tolerance used: +/-10 mm. Report piles with no beam under their centre separately.
- Raising a sloof reduces the embedment of every pile on it by the same amount: always recheck piles after a sloof height change.

## 6b. Learnings from the GS23 session (Dec 2026)

- Sheet piles (`AZ 26-700d`, workset 320) must go 200 mm (+-10) into the betonsloof (`126_SF_LB_Betonsloof`, type `850x1040`, user confirmed the sloven are fine as is). Fix = `SCHEDULE_TOP_LEVEL_OFFSET_PARAM += 200 - (pile top Z - sloof underside Z at pile centre)`. Result when applied: embedment 199.7-200.0 mm. Piles with no sloof under their centre are left alone and reported (GS23: 4).
- Changing a pile's Top Offset deletes and recreates about one nested/generated element per pile (observed 1 deleted + 3 shared modified per pile; total element count unchanged). The change report therefore lists many "deleted" ids; this is not data loss by itself. Always compare the total element count and the counts of spot elevations / dimensions / multi-category tags before and after, and roll the transaction back if the annotation counts change (pattern used in GS23).
- Before the first bulk run, test one pile and compare element counts. A first bulk run without this deleted 77 elements incl. 4 spot elevations, 1 dimension, 4 tags; the user undid it.
- Piles with dependents (Dimension, SpotDimension, IndependentTag from `GetDependentElements`) are skipped by the bulk run and handled individually. GS23: 1876606, 1876615, 1876616, 1876644, 1876687.
- Piles are pinned (81 of 85): unpin, set, re-pin.
- Sloof check (read-only): top at P deviated -46..+16 mm in GS23 but the user accepted the sloven; do not change them unless asked. Cover from hole centres 183-232 mm (rule >= 150) passes. Only the 30 plates that lie on the sloven have ankergroepen; the other plates of the link are not on any sloof in the host.
- No betonpoeren exist in GS23: skip the poer rule.
- `revit_send_code_to_revit` returns REVIT_BUSY while a native dialog is open (e.g. "Changes not synchronized with central"): ask the user to close it (`wait_for_user`), then resend.
- `revit_switch_target` needs `selector`/`version`; a DOCUMENT_CHANGED error needs `expectedDocumentId` of the active document. `revit_report_task_result` needs `task_id` and a summary of at most 120 characters.
- Hole radius -> rod: r16 -> M24, r25 -> M30 (GS23). Misreading a printed dXY of 12 mm as "0" caused a wrong status report: always read the dXY/hole-centre-offset columns before claiming alignment.

## 6c. Learnings from the GS23/GS07 end-model session (Dec 2026)

Model `...PGK_HRR_O_02_03`, plates from link `...GS23_GS07_VBW102_VBW103.rvt` (139 plates, 73 on 320 sloven) plus two copied special columns.

### Ankergroepen by plate (screenshots GS23 + GS07)
- AD-ST-048 t35 -> `M30 2x530 2x300 t35`; AD-ST-049 t25 -> `M24 2x530 2x300 t25`; AD-ST-050/051-060/060-052 (t25, 230 x 250) -> `M30 2x230 2x250 t25`; AD-ST-060-ST-060 t30 and AD-ST-051-ST-060 t30 -> existing `M30 2x530 2x300` (t30).
- GS07: AD-ST-053 (S01, 770x470, t35) -> `M36 2x600 2x300 t35`; AD-ST-054 (600 pattern, 790x490, table S04) and AD-ST-055 (715 pattern, 867x490, table S02) -> M42 with `... t55` / `... t40`. The link has these two plate thicknesses swapped against the table (S04 t40, S02 t55); the type thickness follows the link's plate. Confirm with the user when it matters.
- Hole radius -> rod: r16 M24, r18 M30 (unconfirmed), r25 M30, r28 M36, r31 M42.
- Types: duplicate `M30 2x530 2x300`, set X/Y Hart op Hart, `Voetplaat_Dikte` (feet) and `Anker Type` (take the ElementId from the matching rod-only type `M24/M36/M42` of the same family). Users may rename types (e.g. `t=35`): look up by current name before creating.
- Only workset 320 counts. 999 VERVALLEN groups are ignored. Orphan group `M42 ... portaal DVM` is left alone.
- After a retype, rod fit can still break from yaw: a 0.4 deg yaw error gave -1.7 mm rod clearance on M24 in r16 holes. Re-run `YawDifferenceDeg` and rotate about the group origin by -yaw (check sign, flip if worse).
- Placement of a new group: `NewFamilyInstance(pos, symbol, level, NonStructural)` at (mean hole X, mean hole Y, P.Z), rotate to plate yaw, workset 320, pin.

### Copying a linked column into the host
- `ElementTransformUtils.CopyElements(linkDoc, ids, hostDoc, Transform, CopyPasteOptions)` works but pulls in ~215 elements (nested families, 24k materials, graphics styles, DWG import types). A native "Paste similar symbols" dialog can appear (REVIT_BUSY): ask the user to close it. Nothing is purgeable while the copies exist (`GetUnusedElements` found none). Trimming the family means `EditFamily` on the copied family and reloading it; not done.
- Special column rule: where a column in a row is missing, place two copies at 3500 and 4500 mm from the first column along the line (3500 / 1000 / 3500), Z interpolated along the plan distance, rotation interpolated.

### Sloven (126_SF_LIB_Deksloof 1040x850, y/z offsets 0, Z justification Origin = top)
- Redraw rule (user, Dec 2026): sloof centreline follows the plate centres in plan but as straight lines; XY may deviate up to 150 mm per side (use 145 as limit) from each P; Z must pass through P exactly (60 mm below the plate centre, vital). Aim for pieces of at least 4000 mm; shorter only if that needs a deviation.
- Do NOT redraw sloven that sit on sheet piling (user rule: they keep their tolerance). Sloven are split by pile type; skip everything with sheet piles under it, the 1200x1200 sloven, strays with no P and duplicates.
- Algorithm used: chains of end-joined sloven; ordered P list (dedupe within 50 mm); greedy XY runs with PCA line and max lateral deviation <= 145 mm; joints at P (interior joints projected onto the run line, Z = P.Z); merge consecutive pieces when 3D collinear within 1 mm; end pieces extended along their own line by the original lead/tail; reuse existing elements for the pieces (modify `LocationCurve.Curve`), copy the first element for extra pieces, delete surplus; unpin/re-pin.
- Find the plates of a chain by plan distance to the pieces (<= 450 mm) and not by `UndersideZ`: a piece that ends exactly on P gives no vertical hit, so P at joints were missed and the next run skipped columns (height errors up to 17 mm).
- Revit raises "Beam or Brace is slightly off axis" for near-horizontal beams and rolls the transaction back. Define an `IFailuresPreprocessor` after the `return` that deletes warnings (`fa.DeleteWarning`) and set it with `SetFailureHandlingOptions`; `RvtMcp.Plugin.SafeFailuresPreprocessor` does NOT handle it.
- Result GS23/GS07: max |dz| of centreline vs P 0.88 mm, max lateral offset 110 mm, min cover 110 mm (below the 150 mm rule; accepted because of the 150 mm lateral tolerance), 43 pieces from 27 sloven.
- Verification of a sloof top: evaluate the largest upward planar face plane at P; lateral position from the face edges.

### Piles
- Vibro piles (31 here): move sideways only (perpendicular to the sloof) onto the sloof centreline, keep the along-sloof spacing; then round neighbour spacings to the nearest 1000 mm if within 10 mm (6000 / 5000 / 4000; exceptions like 5249 stay) by moving each pile along the run starting from the first pile (drift of a few mm at the far end). Vibro piles are not tied to footplate positions.
- Vibro pile height: top = underside of sloof at pile centre + 50 mm, via `SCHEDULE_TOP_LEVEL_OFFSET_PARAM`; one transaction per pile with a before/after check of the dependent dimensions/tags and of the dimension+tag count, rollback on difference. Result 50.0 mm for all 31.
- Sheet piles under sloven that are skipped (sheet piling) keep their tolerance; only the ones the user selects are set to 200 mm. 22 were set (embedment 200.0 mm); 4 outliers (948, 372, 1584, ...) are left for a visual check.
- Each pile height change makes Revit report about one deleted element per pile (ids unknown, not tags/dimensions: tag and spot elevation of a changed pile were still present). Do not claim what they are.
- The sloof must be redrawn before piles are measured: the embedment depends on the sloof underside at the pile centre.

### Workflow
- Accepted deviations (user, Dec 2026): sloven on sheet piling keep their tolerance and are not redrawn. In GS23/GS07 sloven 2024700 (cover 102-146 mm, plates 386-431 mm off centre, top 115-142 mm below P) and 2024696 (plate 3125883 cover -161 mm, top 185 mm below P) fail the 150 mm cover rule because the footplates in the link deviate from what was agreed. This cannot be fixed one-sidedly in the host: report it, leave it as is.
- `revit_get_operation_status` with `waitSeconds` after `REVIT_OPERATION_REQUIRES_USER` / native dialogs; `wait_for_user` if still busy.
- Selection: always re-read `uidoc.Selection.GetElementIds()` when the user says "the selected ones"; an empty selection means ask. Set selections for the user with `SetElementIds` when asked to select a group.
- One `revit_report_task_result` per job that changed the model (task_id, summary <= 120 chars).

## 7. Check checklist per column (read-only report)

For each footplate P:
1. Ankergroep present in workset 320? Type matches hole pattern? Position vs P (dXY, dZ), rotation vs plate Y axis (mod 180), rod clearance.
2. Poer present? Origin vs P.
3. Sloof within the footprint? Lateral offset of P from the centreline, top height vs P.
4. Piles: embedment per section 6.
5. Deviation that is constant in the plate-local frame across a whole family usually means the link (column family) was wrong, not the host. Compare plate offset from the column origin per family (e.g. ST-020 sat 659 mm higher in the family than ST-031 and was fixed in the link).

## 8. Environment notes

- Dutch culture: number strings use commas. Use `CultureInfo.InvariantCulture` when formatting.
- Several Revit instances may run; pin one with `revit_switch_target("pid:<n>", verify=true)`. After a restart the PID changes.
- Linked elements can be selected with `uidoc.Selection.SetReferences(new Reference(el).CreateLinkReference(linkInstance))`.
- Nested families appear as separate top-level instances in a collector. Filter on `SuperComponent == null`.
- `send_code_to_revit` variables: `doc`, `uidoc`, `app`. Wrap writes in your own `Transaction`. Heavy scripts time out; use `revit_get_operation_status` to read the result and never resend unchanged.
