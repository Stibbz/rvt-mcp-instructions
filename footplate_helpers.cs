// rvt-mcp code module: footplate_helpers
// Description: AD-ST footplate P point (bottom face centre, 60 mm down), hole pattern, rod clearance, yaw difference,
// sloof top at XY, beam underside at XY. Units feet unless named Mm. See footplate-ankergroep-rules.md
// Source of truth at runtime: rvt-mcp storage (revit_list_code_modules). Re-save with revit_save_code_module after edits.
// Exported Dec 2026, code_sha256 15d422e7e9f97cfa869cb1fa44b7faa85aeb46afa7829b59970ac86bf914ec2c
using System;
using System.Linq;
using Autodesk.Revit.DB;
public class FootplateInfo {
  public int ColumnId; public string FamilyName; public XYZ P; public Transform PlateFrame;
  public System.Collections.Generic.List<XYZ> HoleCentres = new System.Collections.Generic.List<XYZ>();
  public System.Collections.Generic.List<double> HoleRadiiMm = new System.Collections.Generic.List<double>();
  public double ThicknessMm; public double WidthMm; public double LengthMm;
}
public static class FootplateHelper {
  // Collect footplates of AD-ST-* columns in a link. P = bottom face centre, 60 mm straight down (feet). Pass Transform.Identity for a non-link document.
  public static System.Collections.Generic.List<FootplateInfo> GetFootplates(Document linkDoc, Transform lt, string familyPrefix) {
    var res = new System.Collections.Generic.List<FootplateInfo>();
    var opt = new Options(); opt.DetailLevel = ViewDetailLevel.Fine;
    foreach (FamilyInstance col in new FilteredElementCollector(linkDoc).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>().Where(f => f.SuperComponent == null && f.Symbol.FamilyName.StartsWith(familyPrefix))) {
      foreach (ElementId sid in col.GetSubComponentIds()) {
        FamilyInstance sub = linkDoc.GetElement(sid) as FamilyInstance;
        if (sub == null || sub.Symbol.FamilyName == "Invoegpunt") continue;
        Transform ts = lt.Multiply(sub.GetTransform());
        Solid plate = null;
        Action<GeometryElement> walk = null;
        walk = g => { foreach (GeometryObject o in g) {
          GeometryInstance gi = o as GeometryInstance; if (gi != null) { walk(gi.GetInstanceGeometry()); continue; }
          Solid so = o as Solid; if (so == null || so.Faces.Size == 0) continue;
          int cyl = 0; foreach (Face fc in so.Faces) if (fc is CylindricalFace) cyl++;
          BoundingBoxXYZ bb = so.GetBoundingBox(); double h = (bb.Transform.OfPoint(bb.Max).Z - bb.Transform.OfPoint(bb.Min).Z) * 304.8;
          if (cyl >= 4 && h < 120 && plate == null) plate = so; } };
        walk(sub.get_Geometry(opt));
        if (plate == null) continue;
        PlanarFace bottom = null, top = null;
        foreach (Face fc in plate.Faces) { PlanarFace pf = fc as PlanarFace; if (pf == null) continue;
          if (pf.FaceNormal.Z < -0.9 && (bottom == null || pf.Area > bottom.Area)) bottom = pf;
          if (pf.FaceNormal.Z > 0.9 && (top == null || pf.Area > top.Area)) top = pf; }
        if (bottom == null || top == null) continue;
        EdgeArray outer = null; double best = -1;
        foreach (EdgeArray ea in bottom.EdgeLoops) { double len = 0; foreach (Edge ed in ea) len += ed.AsCurve().Length; if (len > best) { best = len; outer = ea; } }
        XYZ sum = XYZ.Zero; int n = 0; foreach (Edge ed in outer) { sum += lt.OfPoint(ed.AsCurve().GetEndPoint(0)); n++; }
        XYZ c = sum / n;
        FootplateInfo fp = new FootplateInfo();
        fp.ColumnId = col.Id.IntegerValue; fp.FamilyName = col.Symbol.FamilyName; fp.PlateFrame = ts;
        fp.P = new XYZ(c.X, c.Y, c.Z - 60.0 / 304.8);
        fp.ThicknessMm = (top.Origin - bottom.Origin).DotProduct(top.FaceNormal) * 304.8;
        double minx = 1e9, maxx = -1e9, miny = 1e9, maxy = -1e9;
        foreach (Edge ed in outer) { XYZ p = lt.OfPoint(ed.AsCurve().GetEndPoint(0)) - c; double x = p.DotProduct(ts.BasisX), y = p.DotProduct(ts.BasisY);
          minx = Math.Min(minx, x); maxx = Math.Max(maxx, x); miny = Math.Min(miny, y); maxy = Math.Max(maxy, y); }
        fp.WidthMm = (maxx - minx) * 304.8; fp.LengthMm = (maxy - miny) * 304.8;
        foreach (Face fc in plate.Faces) { CylindricalFace cf = fc as CylindricalFace; if (cf == null) continue;
          XYZ o = lt.OfPoint(cf.Origin); bool found = false;
          foreach (XYZ h in fp.HoleCentres) if (Math.Abs(h.X - o.X) < 0.005 && Math.Abs(h.Y - o.Y) < 0.005) { found = true; break; }
          if (!found) { fp.HoleCentres.Add(o); fp.HoleRadiiMm.Add(cf.get_Radius(0).GetLength() * 304.8); } }
        res.Add(fp);
      } }
    return res;
  }
  // Minimum clearance (mm) of ankergroep rods (r=15) inside the plate holes. Negative = rod outside hole. Rods = solids with exactly 4 faces.
  public static double MinRodClearanceMm(FamilyInstance anker, FootplateInfo fp) {
    Options opt = new Options(); opt.DetailLevel = ViewDetailLevel.Fine;
    var rods = new System.Collections.Generic.List<XYZ>();
    Action<GeometryElement> w = null;
    w = ge => { foreach (GeometryObject o in ge) { GeometryInstance gi = o as GeometryInstance; if (gi != null) { w(gi.GetInstanceGeometry()); continue; }
      Solid so = o as Solid; if (so == null || so.Faces.Size != 4) continue; rods.Add(so.ComputeCentroid()); } };
    w(anker.get_Geometry(opt));
    double worst = 1e9;
    foreach (XYZ r in rods) { double md = 1e9; int hi = -1;
      for (int k = 0; k < fp.HoleCentres.Count; k++) { double d = Math.Sqrt((fp.HoleCentres[k].X - r.X) * (fp.HoleCentres[k].X - r.X) + (fp.HoleCentres[k].Y - r.Y) * (fp.HoleCentres[k].Y - r.Y)) * 304.8; if (d < md) { md = d; hi = k; } }
      double clr = (hi >= 0 ? fp.HoleRadiiMm[hi] : 0) - 15 - md; if (clr < worst) worst = clr; }
    return worst;
  }
  // Rotation (deg, -90..90) between plate Y axis and an element local X axis, modulo 180.
  public static double YawDifferenceDeg(FootplateInfo fp, Transform elementTransform) {
    double d = (Math.Atan2(fp.PlateFrame.BasisY.Y, fp.PlateFrame.BasisY.X) - Math.Atan2(elementTransform.BasisX.Y, elementTransform.BasisX.X)) * 180 / Math.PI;
    d = ((d % 180) + 180) % 180; if (d > 90) d -= 180; return d;
  }
  // Z (feet) of the largest upward planar face of a beam, evaluated as a plane at XY. Returns NaN if none.
  public static double TopZAt(Element beam, double x, double y) {
    Options opt = new Options(); opt.DetailLevel = ViewDetailLevel.Fine; PlanarFace tf = null;
    Action<GeometryElement> w = null;
    w = ge => { foreach (GeometryObject o in ge) { GeometryInstance gi = o as GeometryInstance; if (gi != null) { w(gi.GetInstanceGeometry()); continue; }
      Solid so = o as Solid; if (so == null) continue; foreach (Face fc in so.Faces) { PlanarFace pf = fc as PlanarFace; if (pf != null && pf.FaceNormal.Z > 0.7 && (tf == null || pf.Area > tf.Area)) tf = pf; } } };
    w(beam.get_Geometry(opt)); if (tf == null) return double.NaN;
    XYZ n = tf.FaceNormal; return tf.Origin.Z - (n.X * (x - tf.Origin.X) + n.Y * (y - tf.Origin.Y)) / n.Z;
  }
  // Lowest Z (feet) of an element solid along a vertical line at XY (underside at pile centre). Returns NaN if the line misses.
  public static double UndersideZ(Element e, double x, double y) {
    Options opt = new Options(); opt.DetailLevel = ViewDetailLevel.Fine; BoundingBoxXYZ bb = e.get_BoundingBox(null); if (bb == null) return double.NaN;
    Line line = Line.CreateBound(new XYZ(x, y, bb.Min.Z - 5), new XYZ(x, y, bb.Max.Z + 5)); double zmin = 1e9;
    Action<GeometryElement> w = null;
    w = ge => { foreach (GeometryObject o in ge) { GeometryInstance gi = o as GeometryInstance; if (gi != null) { w(gi.GetInstanceGeometry()); continue; }
      Solid so = o as Solid; if (so == null || so.Faces.Size == 0) continue; SolidCurveIntersection ic = so.IntersectWithCurve(line, new SolidCurveIntersectionOptions());
      for (int i = 0; i < ic.SegmentCount; i++) zmin = Math.Min(zmin, Math.Min(ic.GetCurveSegment(i).GetEndPoint(0).Z, ic.GetCurveSegment(i).GetEndPoint(1).Z)); } };
    w(e.get_Geometry(opt)); return zmin > 1e8 ? double.NaN : zmin;
  }
}
